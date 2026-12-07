using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace TrackpadGUI;

/// <summary>
/// 玻璃背景引擎：毛玻璃（重度模糊）+ 液态玻璃（真实折射）。
///
/// 为什么不用系统 Acrylic / Mica：
///   本机是 Windows 10 19045，DWMWA_SYSTEMBACKDROP_TYPE 是 Win11 22H2 才有的 API。
///   所以启动时拍一张全屏桌面快照，按需烘焙后铺到窗口上。
///
/// 液态玻璃为什么不用 WPF ShaderEffect（实测踩坑）：
///   在 AllowsTransparency=true 的分层窗口里，ShaderEffect 的输入纹理会把【整窗内容】
///   都卷进去，再用 wrap 寻址采样 → 整屏出现自己界面的多重影（实测复现）。
///   所以折射改成 CPU 逐像素烘焙：距离场 + 解析法线 + 双线性采样，结果完全可控。
///
/// ⚠️ 快照必须在窗口显示之前拍（App.Main 里调用），否则会把窗口自己拍进去。
/// </summary>
public static class Backdrop
{
    private static BitmapSource? _frosted;   // 毛玻璃：1/4 降采样 + 重度模糊
    private static byte[]? _liqPixels;       // 液态玻璃源：1/2 降采样 + 轻度模糊（像素数组）
    private static int _liqW, _liqH, _liqStride;
    private static int _vx, _vy, _vw, _vh;

    private const int SM_XVIRTUALSCREEN = 76;
    private const int SM_YVIRTUALSCREEN = 77;
    private const int SM_CXVIRTUALSCREEN = 78;
    private const int SM_CYVIRTUALSCREEN = 79;

    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    /// <summary>启动时拍一次全屏并烘焙（幂等）</summary>
    public static void Capture()
    {
        if (_frosted != null) return;
        try
        {
            _vx = GetSystemMetrics(SM_XVIRTUALSCREEN);
            _vy = GetSystemMetrics(SM_YVIRTUALSCREEN);
            _vw = GetSystemMetrics(SM_CXVIRTUALSCREEN);
            _vh = GetSystemMetrics(SM_CYVIRTUALSCREEN);
            if (_vw <= 0 || _vh <= 0) return;

            using var bmp = new Bitmap(_vw, _vh, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
                g.CopyFromScreen(_vx, _vy, 0, 0, new System.Drawing.Size(_vw, _vh));

            var src = Imaging.CreateBitmapSourceFromHBitmap(
                bmp.GetHbitmap(), IntPtr.Zero, Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();

            _frosted = Bake(src, _vw / 4, _vh / 4, 22);

            // 液态玻璃要「看得见背景细节」，但不能锐到跟界面文字抢注意力
            var liq = Bake(src, _vw / 2, _vh / 2, 4);
            _liqW = liq.PixelWidth;
            _liqH = liq.PixelHeight;
            _liqStride = _liqW * 4;
            _liqPixels = new byte[_liqStride * _liqH];
            liq.CopyPixels(_liqPixels, _liqStride, 0);
        }
        catch
        {
            _frosted = null;
            _liqPixels = null;   // 失败就退回纯色半透明底，界面照常可用
        }
    }

    private static BitmapSource Bake(BitmapSource src, int sw, int sh, double blurRadius)
    {
        sw = Math.Max(1, sw);
        sh = Math.Max(1, sh);
        var rtb = new RenderTargetBitmap(sw, sh, 96, 96, PixelFormats.Pbgra32);
        var img = new System.Windows.Controls.Image
        {
            Source = src,
            Stretch = Stretch.Fill,
            Effect = new BlurEffect
            {
                Radius = blurRadius,
                KernelType = KernelType.Gaussian,
                RenderingBias = RenderingBias.Quality
            }
        };
        img.Measure(new System.Windows.Size(sw, sh));
        img.Arrange(new Rect(0, 0, sw, sh));
        rtb.Render(img);
        rtb.Freeze();
        return rtb;
    }

    public static bool Available => _frosted != null;

    /// <summary>毛玻璃：按窗口屏幕矩形裁剪重度模糊图</summary>
    public static ImageSource? CropFrosted(IntPtr hwnd, double inset, double dpiScale)
    {
        if (_frosted == null || hwnd == IntPtr.Zero) return null;
        if (!GetWindowRect(hwnd, out var r)) return null;

        int pad = (int)Math.Round(inset * dpiScale);
        int left = r.Left + pad;
        int top = r.Top + pad;
        int w = Math.Max(1, (r.Right - r.Left) - pad * 2);
        int h = Math.Max(1, (r.Bottom - r.Top) - pad * 2);

        double sx = _frosted.PixelWidth / (double)_vw;
        double sy = _frosted.PixelHeight / (double)_vh;

        int x = (int)Math.Floor((left - _vx) * sx);
        int y = (int)Math.Floor((top - _vy) * sy);
        int cw = (int)Math.Ceiling(w * sx);
        int ch = (int)Math.Ceiling(h * sy);

        x = Math.Clamp(x, 0, Math.Max(0, _frosted.PixelWidth - 1));
        y = Math.Clamp(y, 0, Math.Max(0, _frosted.PixelHeight - 1));
        cw = Math.Clamp(cw, 1, _frosted.PixelWidth - x);
        ch = Math.Clamp(ch, 1, _frosted.PixelHeight - y);

        try
        {
            var crop = new CroppedBitmap(_frosted, new Int32Rect(x, y, cw, ch));
            crop.Freeze();
            return crop;
        }
        catch { return null; }
    }

    /// <summary>
    /// 液态玻璃：按窗口矩形生成带边缘折射的位图。
    ///
    /// 光学模型（对应 Apple WWDC25 的 Lensing）：
    ///   1. 圆角矩形有符号距离场 → 到边缘的距离 + 外法线方向
    ///   2. 沿法线把采样点往外推 → 边缘一圈像凸透镜一样把外面的内容「拉」进来
    ///   3. smoothstep 衰减，越靠边弯折越强，向内平滑归零
    ///   4. 提饱和度（液态玻璃透过面板能看见更饱和的背景）
    /// 镜面高光 / 内发光 / 斜向光泽由 WPF 渐变叠层负责（要 1px 锐利，位图烘焙会糊）。
    /// </summary>
    public static ImageSource? BuildLiquid(IntPtr hwnd, double inset, double dpiScale,
        double radiusLogical, double rimLogical, double strengthLogical)
    {
        var src = _liqPixels;
        if (src == null || hwnd == IntPtr.Zero) return null;
        if (!GetWindowRect(hwnd, out var r)) return null;

        int pad = (int)Math.Round(inset * dpiScale);
        int left = r.Left + pad;
        int top = r.Top + pad;
        int w = Math.Max(1, (r.Right - r.Left) - pad * 2);
        int h = Math.Max(1, (r.Bottom - r.Top) - pad * 2);

        double sx = _liqW / (double)_vw;      // 源像素 / 物理像素
        double sy = _liqH / (double)_vh;

        int cw = Math.Max(2, (int)Math.Round(w * sx));
        int ch = Math.Max(2, (int)Math.Round(h * sy));
        int x0 = (int)Math.Floor((left - _vx) * sx);
        int y0 = (int)Math.Floor((top - _vy) * sy);

        double radius = radiusLogical * dpiScale * sx;
        double rimW = Math.Max(2, rimLogical * dpiScale * sx);
        double strength = strengthLogical * dpiScale * sx;

        double cx = cw / 2.0, cy = ch / 2.0;
        double bx = Math.Max(cx - 1, 1), by = Math.Max(cy - 1, 1);
        double rr = Math.Min(radius, Math.Min(bx, by));

        var outBuf = new byte[cw * ch * 4];

        for (int y = 0; y < ch; y++)
        {
            double py = y + 0.5;
            double dy = py - cy;
            double ady = Math.Abs(dy);
            double sgy = dy < 0 ? -1.0 : 1.0;

            for (int x = 0; x < cw; x++)
            {
                double px = x + 0.5;
                double dx = px - cx;
                double adx = Math.Abs(dx);
                double sgx = dx < 0 ? -1.0 : 1.0;

                double qx = adx - bx + rr;
                double qy = ady - by + rr;

                double d, nx, ny;
                if (qx > 0 && qy > 0)
                {
                    double len = Math.Sqrt(qx * qx + qy * qy);
                    d = len - rr;
                    nx = sgx * qx / len;
                    ny = sgy * qy / len;
                }
                else if (qx > qy)
                {
                    d = qx - rr;
                    nx = sgx;
                    ny = 0;
                }
                else
                {
                    d = qy - rr;
                    nx = 0;
                    ny = sgy;
                }

                double inside = -d;
                if (inside < 0) inside = 0;
                double t = 1.0 - inside / rimW;
                if (t < 0) t = 0; else if (t > 1) t = 1;
                double k = t * t * (3.0 - 2.0 * t);

                double fx = x0 + px + nx * k * strength - 0.5;
                double fy = y0 + py + ny * k * strength - 0.5;

                SampleBilinear(src, fx, fy, out double cr, out double cg, out double cb);

                // 提饱和度 + 轻微提亮
                double l = 0.299 * cr + 0.587 * cg + 0.114 * cb;
                cr = (l + (cr - l) * 1.32) * 1.04;
                cg = (l + (cg - l) * 1.32) * 1.04;
                cb = (l + (cb - l) * 1.32) * 1.04;

                int o = (y * cw + x) * 4;
                outBuf[o] = (byte)(cb < 0 ? 0 : cb > 255 ? 255 : cb);
                outBuf[o + 1] = (byte)(cg < 0 ? 0 : cg > 255 ? 255 : cg);
                outBuf[o + 2] = (byte)(cr < 0 ? 0 : cr > 255 ? 255 : cr);
                outBuf[o + 3] = 255;
            }
        }

        try
        {
            var bmp = BitmapSource.Create(cw, ch, 96, 96, PixelFormats.Pbgra32, null, outBuf, cw * 4);
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    private static void SampleBilinear(byte[] src, double fx, double fy,
        out double r, out double g, out double b)
    {
        if (fx < 0) fx = 0; else if (fx > _liqW - 1) fx = _liqW - 1;
        if (fy < 0) fy = 0; else if (fy > _liqH - 1) fy = _liqH - 1;

        int x0 = (int)fx, y0 = (int)fy;
        int x1 = x0 + 1 > _liqW - 1 ? x0 : x0 + 1;
        int y1 = y0 + 1 > _liqH - 1 ? y0 : y0 + 1;
        double wx = fx - x0, wy = fy - y0;

        int i00 = y0 * _liqStride + x0 * 4;
        int i10 = y0 * _liqStride + x1 * 4;
        int i01 = y1 * _liqStride + x0 * 4;
        int i11 = y1 * _liqStride + x1 * 4;

        double w00 = (1 - wx) * (1 - wy), w10 = wx * (1 - wy);
        double w01 = (1 - wx) * wy, w11 = wx * wy;

        // Pbgra32 内存序：B G R A
        b = src[i00] * w00 + src[i10] * w10 + src[i01] * w01 + src[i11] * w11;
        g = src[i00 + 1] * w00 + src[i10 + 1] * w10 + src[i01 + 1] * w01 + src[i11 + 1] * w11;
        r = src[i00 + 2] * w00 + src[i10 + 2] * w10 + src[i01 + 2] * w01 + src[i11 + 2] * w11;
    }
}
