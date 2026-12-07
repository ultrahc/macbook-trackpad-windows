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
        app.Run(new MainWindow());
    }
}
