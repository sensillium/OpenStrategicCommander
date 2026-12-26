using System.Runtime.InteropServices;
using System.Windows;

namespace StratComm.App;

public partial class App : Application
{
    private const string Name = @"Local\OpenStrategicCommander";

    private Mutex? _single;
    private EventWaitHandle? _show;

    [LibraryImport("user32.dll")]
    private static partial int AllowSetForegroundWindow(int processId);

    /// <summary>Usage: StratComm.exe [profile.json] [--tray]. With --tray it starts in the notification area.</summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _single = new Mutex(true, Name, out bool first);
        _show = new EventWaitHandle(false, EventResetMode.AutoReset, Name + ".Show");
        if (!first)
        {
            AllowSetForegroundWindow(-1); // any process: Windows otherwise only flashes the other copy in the taskbar
            _show.Set(); // the copy already running opens its window
            Shutdown();
            return;
        }

        // The window is often hidden, so closing down is always asked for.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        bool hidden = e.Args.Contains(StartUp.TrayArgument);
        var window = new MainWindow(e.Args.FirstOrDefault(a => a != StartUp.TrayArgument));
        var tray = new TrayIcon(window);
        window.Closed += (_, _) =>
        {
            tray.Dispose();
            Shutdown();
        };
        SessionEnding += (_, _) => window.Exit();
        ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => Dispatcher.BeginInvoke(window.BringForward), null, Timeout.Infinite, false);

        window.Start();
        if (!hidden) window.Show();
    }
}
