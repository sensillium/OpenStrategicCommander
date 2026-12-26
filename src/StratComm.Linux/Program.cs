using Avalonia;
using Avalonia.Controls;

namespace StratComm.App;

internal static class Program
{
    /// <summary>Usage: strategic-commander [profile.json] [--tray]. With --tray it starts without a window.</summary>
    [STAThread]
    public static int Main(string[] args)
    {
        using var single = SingleInstance.TryStart();
        if (single is null) return 0; // the copy already running has been asked to open its window
        App.Single = single;
        return AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont()
            .StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }
}
