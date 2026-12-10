using System.Windows;

namespace StratComm.App;

public partial class App : Application
{
    private Mutex? _single;

    /// <summary>Usage: StratComm.exe [profile.json]</summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _single = new Mutex(true, @"Local\OpenStrategicCommander", out bool first);
        if (!first)
        {
            MessageBox.Show("Strategic Commander is already running.", "Strategic Commander");
            Shutdown();
            return;
        }
        new MainWindow(e.Args.FirstOrDefault()).Show();
    }
}
