namespace StratComm.App;

/// <summary>Starting at login, through the autostart folder that every major Linux desktop reads.</summary>
internal static class StartUp
{
    public const string TrayArgument = "--tray";

    private static readonly string FilePath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "autostart", "strategic-commander.desktop");

    /// <summary>Adds or removes the app. Adding again corrects the path if the app has moved.</summary>
    public static bool Set(bool on)
    {
        try
        {
            if (!on)
            {
                File.Delete(FilePath);
                return true;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, $"""
                [Desktop Entry]
                Type=Application
                Name=Strategic Commander
                Exec={Quote(Environment.ProcessPath!)} {TrayArgument}
                Icon=strategic-commander
                Terminal=false

                """);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Without the folder there is no entry to remove.
            return !on && ex is DirectoryNotFoundException;
        }
    }

    /// <summary>Quotes a path by the rules for Exec lines, which are unescaped twice when read.</summary>
    private static string Quote(string path)
    {
        foreach (var special in (string[])["\\", "\"", "`", "$"]) path = path.Replace(special, "\\" + special);
        return $"\"{path.Replace("\\", "\\\\").Replace("%", "%%")}\"";
    }
}
