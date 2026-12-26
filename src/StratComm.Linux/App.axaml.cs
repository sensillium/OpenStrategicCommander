using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;

namespace StratComm.App;

public sealed class App : Application
{
    private readonly List<PosixSignalRegistration> _signals = [];

    internal static SingleInstance? Single { get; set; }

    internal static WindowIcon Icon() => new(AssetLoader.Open(new Uri("avares://strategic-commander/strategic-commander.png")));

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;

        var args = desktop.Args ?? [];
        var window = new MainWindow(args.FirstOrDefault(a => a != StartUp.TrayArgument));
        AddTrayIcon(window);
        window.Exited += () => desktop.Shutdown();
        desktop.ShutdownRequested += (_, _) => window.Exit();
        // Closing down properly turns off the lights on the device.
        foreach (var signal in (PosixSignal[])[PosixSignal.SIGTERM, PosixSignal.SIGINT, PosixSignal.SIGHUP])
        {
            _signals.Add(PosixSignalRegistration.Create(signal, context =>
            {
                context.Cancel = true;
                Dispatcher.UIThread.Post(window.Exit);
            }));
        }
        if (Single is not null) Single.Asked += () => Dispatcher.UIThread.Post(window.BringForward);

        window.Start();
        if (!args.Contains(StartUp.TrayArgument)) window.Show();
    }

    /// <summary>The icon shows the profile in use and opens or exits the app.</summary>
    private void AddTrayIcon(MainWindow window)
    {
        var open = new NativeMenuItem("Open");
        open.Click += (_, _) => window.BringForward();
        var exit = new NativeMenuItem("Exit");
        exit.Click += (_, _) => window.Exit();
        var icon = new TrayIcon { Icon = Icon(), Menu = [open, exit] };
        icon.Clicked += (_, _) => window.BringForward();
        ShowProfile(window.ProfileName);
        window.ProfileChanged += ShowProfile;
        window.HiddenFirstTime += () =>
            Notify("Strategic Commander is still running", "Click its icon in the system tray to open it, or start it again if your desktop has no tray.");
        TrayIcon.SetIcons(this, [icon]);

        void ShowProfile(string name) => icon.ToolTipText = $"Strategic Commander: {name}";
    }

    private static void Notify(string title, string text)
    {
        try
        {
            using var _ = Process.Start("notify-send", ["--app-name=Strategic Commander", "--icon=strategic-commander", title, text]);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // notify-send is not installed. The message is only a hint.
        }
    }
}
