using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

const IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4;

// 用法: Shot <输出png路径> [窗口标题关键字]

// ⚠️ 必须先声明 DPI 感知，否则 GetWindowRect 返回逻辑坐标、
// 而 CopyFromScreen 截的是物理像素 → 只能拍到窗口左上角一小块。
// 本机 150% 缩放，不声明的话 900x760 逻辑会截成 1350x1140 物理中的前 900x760。
SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

var path = args.Length > 0 ? args[0] : "shot.png";
var key = args.Length > 1 ? args[1] : null;

// 允许直接传窗口句柄（十进制），绕开中文标题在某些 shell 下的编码问题
IntPtr forced = IntPtr.Zero;
if (key != null && int.TryParse(key, out var hid))
{
    forced = new IntPtr(hid);
    key = null;
}

if (key == null && forced == IntPtr.Zero)
{
    var b = Screen.PrimaryScreen.Bounds;
    using var bmp = new Bitmap(b.Width, b.Height);
    using var g = Graphics.FromImage(bmp);
    g.CopyFromScreen(b.Location, Point.Empty, b.Size);
    bmp.Save(path, ImageFormat.Png);
    Console.WriteLine($"full {b.Width}x{b.Height} -> {path}");
    return;
}

// 用 EnumWindows 枚举顶层窗口（Process.MainWindowHandle 在此会话下拿不到）
var found = new List<(IntPtr H, string T)>();
EnumWindows((h, _) =>
{
    if (!IsWindowVisible(h)) return true;
    var sb = new StringBuilder(512);
    GetWindowTextW(h, sb, sb.Capacity);
    var t = sb.ToString();
    if (t.Length > 0) found.Add((h, t));
    return true;
}, IntPtr.Zero);

Console.WriteLine("--- visible windows ---");
foreach (var (h, t) in found) Console.WriteLine($"  {h} '{t}'");

var target = forced != IntPtr.Zero
    ? (H: forced, T: "(forced)")
    : found.FirstOrDefault(w => w.T.Contains(key!, StringComparison.OrdinalIgnoreCase));
if (target.H == IntPtr.Zero) { Console.WriteLine($"NOT FOUND: {key}"); return; }

SetForegroundWindow(target.H);
ShowWindow(target.H, 9);
Thread.Sleep(1200);

if (!GetWindowRect(target.H, out var r)) { Console.WriteLine("GetWindowRect failed"); return; }
int w = r.Right - r.Left, h2 = r.Bottom - r.Top;
Console.WriteLine($"target '{target.T}' rect {r.Left},{r.Top} {w}x{h2}");

using var wb = new Bitmap(w, h2);
using var wg = Graphics.FromImage(wb);
wg.CopyFromScreen(new Point(r.Left, r.Top), Point.Empty, new Size(w, h2));
wb.Save(path, ImageFormat.Png);
Console.WriteLine($"window {w}x{h2} -> {path}");

[DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
[DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
[DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
[DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);

delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

[StructLayout(LayoutKind.Sequential)]
struct RECT { public int Left, Top, Right, Bottom; }
