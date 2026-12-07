using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace IconGen;

/// <summary>
/// 图标生成器 —— Tactile Precision
///
/// 全部尺寸由「画布边长 S」推导，无硬编码绝对值，
/// 因此 16px 到 1024px 保持同一套几何语言。
/// 渲染时 4x 超采样后缩小，保证小尺寸边缘无锯齿。
/// </summary>
public static class Program
{
    // ---------- 设计常量（比例） ----------
    private const double SquircleRadius = 0.225;   // 底板圆角
    private const double PadWidth = 0.66;          // 触控板宽
    private const double PadHeight = 0.38;         // 触控板高
    private const double PadCenterY = 0.495;       // 触控板中心 Y（光学居中，略高于几何中心）
    private const double PadRadius = 0.085;        // 触控板圆角
    private const double PadStroke = 0.028;        // 触控板描边
    private const double DotRadius = 0.033;        // 触点半径
    private const double DotSpacing = 0.094;       // 触点间距
    private const double ArrowSize = 0.046;        // 箭头半高
    private const double ArrowStroke = 0.025;      // 箭头描边
    private const double ArrowInset = 0.062;       // 箭头距触控板内边缘

    // ---------- 配色 ----------
    private static readonly Color BlueTop = Color.FromRgb(0x3B, 0x82, 0xF6);
    private static readonly Color BlueMid = Color.FromRgb(0x2B, 0x6D, 0xE8);
    private static readonly Color VioletBot = Color.FromRgb(0x6D, 0x3B, 0xE0);

    [STAThread]
    public static void Main(string[] args)
    {
        var outDir = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(outDir);

        var sizes = new[] { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
        var pngs = new List<byte[]>();

        foreach (var s in sizes)
        {
            var bytes = RenderPng(s);
            pngs.Add(bytes);
            File.WriteAllBytes(Path.Combine(outDir, $"icon_{s}.png"), bytes);
            Console.WriteLine($"  ✓ icon_{s}.png");
        }

        // 大尺寸预览
        var big = RenderPng(512);
        File.WriteAllBytes(Path.Combine(outDir, "icon_512_preview.png"), big);
        Console.WriteLine("  ✓ icon_512_preview.png");

        var huge = RenderPng(1024);
        File.WriteAllBytes(Path.Combine(outDir, "icon_1024_preview.png"), huge);
        Console.WriteLine("  ✓ icon_1024_preview.png");

        // 打包 .ico
        var ico = BuildIco(sizes, pngs);
        File.WriteAllBytes(Path.Combine(outDir, "trackpad.ico"), ico);
        Console.WriteLine($"  ✓ trackpad.ico  ({ico.Length / 1024.0:F1} KB, {sizes.Length} 尺寸)");
    }

    // ============ 渲染 ============

    /// <summary>4x 超采样渲染后缩小，消除小尺寸锯齿</summary>
    private static byte[] RenderPng(int size)
    {
        const int SS = 4;
        var big = size * SS;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            DrawIcon(dc, big);
        }

        var rtb = new RenderTargetBitmap(big, big, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);

        // 缩小（SS 为编译期常量 4x 超采样，恒大于 1）
        BitmapSource final;
        var scaled = new TransformedBitmap(rtb, new ScaleTransform(1.0 / SS, 1.0 / SS));
        final = new FormatConvertedBitmap(scaled, PixelFormats.Pbgra32, null, 0);

        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(final));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    private static void DrawIcon(DrawingContext dc, double S)
    {
        // ---------- 1. 底板：squircle + 对角渐变 ----------
        var bgRect = new Rect(0, 0, S, S);
        var bgGeom = new RectangleGeometry(bgRect, S * SquircleRadius, S * SquircleRadius);

        var bgBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0.05, 0.0),
            EndPoint = new Point(0.95, 1.0),
            GradientStops = new GradientStopCollection
            {
                new GradientStop(BlueTop, 0.0),
                new GradientStop(BlueMid, 0.48),
                new GradientStop(VioletBot, 1.0)
            }
        };
        dc.DrawGeometry(bgBrush, null, bgGeom);

        // ---------- 2. 顶部高光（玻璃质感）----------
        var glossRect = new Rect(0, 0, S, S * 0.55);
        var glossGeom = new RectangleGeometry(glossRect, S * SquircleRadius, S * SquircleRadius);
        var glossBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops = new GradientStopCollection
            {
                new GradientStop(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF), 0.0),
                new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.0)
            }
        };
        // 裁剪到 squircle 内
        dc.PushClip(bgGeom);
        dc.DrawRectangle(glossBrush, null, glossRect);

        // 底部压暗，增加分量感
        var shadeRect = new Rect(0, S * 0.55, S, S * 0.45);
        var shadeBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops = new GradientStopCollection
            {
                new GradientStop(Color.FromArgb(0x00, 0x00, 0x00, 0x00), 0.0),
                new GradientStop(Color.FromArgb(0x2E, 0x00, 0x00, 0x10), 1.0)
            }
        };
        dc.DrawRectangle(shadeBrush, null, shadeRect);
        dc.Pop();

        // ---------- 3. 触控板 ----------
        var padW = S * PadWidth;
        var padH = S * PadHeight;
        var padCx = S * 0.5;
        var padCy = S * PadCenterY;
        var padRect = new Rect(padCx - padW / 2, padCy - padH / 2, padW, padH);
        var padGeom = new RectangleGeometry(padRect, S * PadRadius, S * PadRadius);

        // 投影：12 层等比扩散，每层 alpha 极低且衰减平滑，
        // 避免出现可见的「色带」（banding）
        const int SHADOW_LAYERS = 12;
        for (int i = 0; i < SHADOW_LAYERS; i++)
        {
            var t = (i + 1) / (double)SHADOW_LAYERS;
            var spread = S * 0.020 * t;
            var dy = S * 0.008 * t;
            var sr = new Rect(
                padRect.X - spread, padRect.Y - spread + dy,
                padRect.Width + spread * 2, padRect.Height + spread * 2);
            var sg = new RectangleGeometry(sr, S * PadRadius + spread, S * PadRadius + spread);
            // 指数衰减：外层几乎不可见，边缘自然消散
            var alpha = (byte)(0x1E * Math.Pow(1.0 - t, 1.6));
            if (alpha <= 0) continue;
            dc.DrawGeometry(
                new SolidColorBrush(Color.FromArgb(alpha, 0x0A, 0x10, 0x40)), null, sg);
        }

        // 半透明填充（通透感）
        var padFill = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops = new GradientStopCollection
            {
                new GradientStop(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF), 0.0),
                new GradientStop(Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF), 1.0)
            }
        };
        dc.DrawGeometry(padFill, null, padGeom);

        // 描边
        var padPen = new Pen(
            new SolidColorBrush(Color.FromArgb(0xF2, 0xFF, 0xFF, 0xFF)),
            S * PadStroke);
        padPen.LineJoin = PenLineJoin.Round;
        dc.DrawGeometry(null, padPen, padGeom);

        // ---------- 4. 四指触点 ----------
        var dotR = S * DotRadius;
        var spacing = S * DotSpacing;
        for (int i = 0; i < 4; i++)
        {
            var cx = padCx + (i - 1.5) * spacing;
            var cy = padCy;

            // 触点外发光：24 层极细扩散 + 指数衰减，逼近真正的高斯模糊，
            // 不会出现可见同心环
            const int GLOW_LAYERS = 24;
            for (int g = 0; g < GLOW_LAYERS; g++)
            {
                var t = (g + 1) / (double)GLOW_LAYERS;
                var gr = dotR * (1.0 + 0.55 * t);
                var ga = (byte)(0x34 * Math.Pow(1.0 - t, 2.2) / GLOW_LAYERS * 6);
                if (ga <= 0) continue;
                dc.DrawEllipse(
                    new SolidColorBrush(Color.FromArgb(ga, 0xFF, 0xFF, 0xFF)),
                    null, new Point(cx, cy), gr, gr);
            }

            // 触点主体（带极轻微上亮下暗）
            var dotBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Colors.White, 0.0),
                    new GradientStop(Color.FromRgb(0xF2, 0xF7, 0xFF), 1.0)
                }
            };
            dc.DrawEllipse(dotBrush, null, new Point(cx, cy), dotR, dotR);
        }

        // ---------- 5. 双向箭头 ----------
        var arrowHalf = S * ArrowSize;
        var arrowInset = S * ArrowInset;   // 距触控板内边缘
        var arrowPen = new Pen(
            new SolidColorBrush(Color.FromArgb(0xD0, 0xFF, 0xFF, 0xFF)),
            S * ArrowStroke);
        arrowPen.StartLineCap = PenLineCap.Round;
        arrowPen.EndLineCap = PenLineCap.Round;
        arrowPen.LineJoin = PenLineJoin.Round;

        // 左箭头 ‹
        var leftTip = new Point(padRect.Left + arrowInset, padCy);
        var l1 = new Point(leftTip.X + arrowHalf * 0.75, padCy - arrowHalf);
        var l2 = new Point(leftTip.X + arrowHalf * 0.75, padCy + arrowHalf);
        var leftGeom = new StreamGeometry();
        using (var ctx = leftGeom.Open())
        {
            ctx.BeginFigure(l1, false, false);
            ctx.LineTo(leftTip, true, true);
            ctx.LineTo(l2, true, true);
        }
        dc.DrawGeometry(null, arrowPen, leftGeom);

        // 右箭头 ›
        var rightTip = new Point(padRect.Right - arrowInset, padCy);
        var r1 = new Point(rightTip.X - arrowHalf * 0.75, padCy - arrowHalf);
        var r2 = new Point(rightTip.X - arrowHalf * 0.75, padCy + arrowHalf);
        var rightGeom = new StreamGeometry();
        using (var ctx = rightGeom.Open())
        {
            ctx.BeginFigure(r1, false, false);
            ctx.LineTo(rightTip, true, true);
            ctx.LineTo(r2, true, true);
        }
        dc.DrawGeometry(null, arrowPen, rightGeom);
    }

    // ============ ICO 打包 ============

    /// <summary>
    /// 标准 ICO 格式：6 字节头 + 每项 16 字节目录 + PNG 数据
    /// Windows Vista+ 支持 PNG 压缩图标
    /// </summary>
    private static byte[] BuildIco(int[] sizes, List<byte[]> pngs)
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);

        // ICONDIR
        bw.Write((ushort)0);                  // reserved
        bw.Write((ushort)1);                  // type = 1 (icon)
        bw.Write((ushort)sizes.Length);       // count

        // 目录项
        var offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            var s = sizes[i];
            bw.Write((byte)(s >= 256 ? 0 : s));   // width  (0 = 256)
            bw.Write((byte)(s >= 256 ? 0 : s));   // height (0 = 256)
            bw.Write((byte)0);                    // colorCount
            bw.Write((byte)0);                    // reserved
            bw.Write((ushort)1);                  // planes
            bw.Write((ushort)32);                 // bitCount
            bw.Write(pngs[i].Length);             // bytesInRes
            bw.Write(offset);                     // imageOffset
            offset += pngs[i].Length;
        }

        // 图像数据
        foreach (var png in pngs)
            bw.Write(png);

        bw.Flush();
        return ms.ToArray();
    }
}
