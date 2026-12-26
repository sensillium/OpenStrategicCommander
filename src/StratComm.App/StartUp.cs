using System.IO;
using System.Security;
using Microsoft.Win32;

namespace StratComm.App;

/// <summary>Starting with Windows, through the current user's list of start-up programs.</summary>
internal static class StartUp
{
    public const string TrayArgument = "--tray";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "OpenStrategicCommander";

    /// <summary>Adds or removes the app. Adding again corrects the path if the app has moved.</summary>
    public static bool Set(bool on)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" {TrayArgument}");
            else key.DeleteValue(ValueName, throwOnMissingValue: false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }
}
