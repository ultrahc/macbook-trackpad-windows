using System.Diagnostics;
using System.Windows;
using System.Runtime.Versioning;

namespace TrackpadGUI;

[SupportedOSPlatform("windows")]
public class App : Application
{
    [STAThread]
    public static void Main()
    {
        var app = new App
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose
        };

        // ⚠️ 单实例：残留的旧窗口会被拍进毛玻璃/液态玻璃的背景快照里。
        //    毛玻璃重度模糊看不出来，液态玻璃透明度高 → 整屏都是自己的重影（实测踩坑）。
        KillOtherInstances();

        // ⚠️ 必须在窗口显示之前拍桌面快照，否则会把窗口自己拍进背景里
        Backdrop.Capture();

        app.Run(new MainWindow());
    }

    private static void KillOtherInstances()
    {
        try
        {
            var me = Process.GetCurrentProcess();
            foreach (var p in Process.GetProcessesByName(me.ProcessName))
            {
                if (p.Id == me.Id) continue;
                try { p.Kill(); p.WaitForExit(1500); } catch { /* 无权限就算了 */ }
            }
        }
        catch { /* 枚举失败不影响启动 */ }
    }
}
