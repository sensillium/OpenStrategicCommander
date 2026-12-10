namespace StratComm.App;

internal static class Program
{
    /// <summary>Usage: StratComm.exe [profile.json]</summary>
    [STAThread]
    private static void Main(string[] args)
    {
        using var single = new Mutex(true, @"Local\OpenStrategicCommander", out bool first);
        ApplicationConfiguration.Initialize();
        if (!first)
        {
            MessageBox.Show("Strategic Commander is already running.", "Strategic Commander");
            return;
        }
        Application.SetColorMode(SystemColorMode.System);
        Application.Run(new MainForm(args.FirstOrDefault()));
    }
}
