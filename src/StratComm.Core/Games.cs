using System.Text.Json;

namespace StratComm.Core;

/// <summary>Finds the program in front and the profile that belongs to it.</summary>
public static class Games
{
    /// <summary>Full path of the program whose window is in front, or null if Windows will not say.</summary>
    public static string? InFront()
    {
        var window = Native.GetForegroundWindow();
        return window == IntPtr.Zero ? null : PathOf(window);
    }

    /// <summary>Full path of the program that owns a window. This reads nothing from the program itself.</summary>
    public static string? PathOf(IntPtr window)
    {
        Native.GetWindowThreadProcessId(window, out int id);
        // The limited right is also granted for programs running as administrator.
        using var process = Native.OpenProcess(Native.ProcessQueryLimitedInformation, false, id);
        if (process.IsInvalid) return null;
        var buffer = new char[1024];
        int length = buffer.Length;
        return Native.QueryFullProcessImageName(process, 0, buffer, ref length) ? new string(buffer, 0, length) : null;
    }

    /// <summary>
    /// The profile for a game. The current one wins if several match, so a chosen variant is kept.
    /// Files that cannot be read are skipped.
    /// </summary>
    public static string? FindProfile(IEnumerable<string> profilePaths, string game, string currentPath) =>
        profilePaths
            .OrderByDescending(p => p.Equals(currentPath, StringComparison.OrdinalIgnoreCase))
            .ThenBy(p => p, StringComparer.CurrentCultureIgnoreCase)
            .FirstOrDefault(p => game.Equals(GameOf(p), StringComparison.OrdinalIgnoreCase));

    private static string? GameOf(string profilePath)
    {
        try
        {
            return Profile.Load(profilePath).Game;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
