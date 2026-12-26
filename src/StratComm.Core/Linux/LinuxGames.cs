using System.Text;

namespace StratComm.Core;

/// <summary>
/// Finds which program a process is. A Windows game under Wine or Proton is reported as its own .exe file,
/// not as Wine. Only the process's command line and environment are read, never its memory.
/// </summary>
public static class LinuxGames
{
    public static string? PathOf(int process)
    {
        try
        {
            var folder = $"/proc/{process}";
            var arguments = Split(File.ReadAllBytes(folder + "/cmdline"));
            if (arguments.FirstOrDefault(IsWindowsProgram) is { } program)
                return ToLinuxPath(program, name => Split(File.ReadAllBytes(folder + "/environ")).FirstOrDefault(v => v.StartsWith(name + "="))?[(name.Length + 1)..]);
            return File.ResolveLinkTarget(folder + "/exe", false)?.FullName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null; // ended in the meantime, or belongs to someone else
        }
    }

    /// <summary>
    /// Turns a path that Wine uses into the real one, so the same game is known by the same path every time.
    /// Returns it unchanged if the drive cannot be found.
    /// </summary>
    public static string ToLinuxPath(string windowsPath, Func<string, string?> environment)
    {
        if (windowsPath.Length < 3 || windowsPath[1] != ':') return windowsPath;
        var rest = windowsPath[3..].Replace('\\', '/');
        if (char.ToUpperInvariant(windowsPath[0]) == 'Z') return Libc.RealPath("/" + rest); // Wine's drive for the whole system
        try
        {
            var prefix = environment("WINEPREFIX") ?? Path.Combine(environment("HOME") ?? "", ".wine");
            var drive = Path.Combine(prefix, "dosdevices", $"{char.ToLowerInvariant(windowsPath[0])}:");
            if (Directory.ResolveLinkTarget(drive, true) is { } target) return Libc.RealPath(Path.Combine(target.FullName, rest));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Fall back to the Windows path.
        }
        return windowsPath;
    }

    /// <summary>Follows links in a path, so that a file chosen by hand matches the same file when it runs.</summary>
    public static string RealPath(string path) => Libc.RealPath(path);

    private static bool IsWindowsProgram(string argument) =>
        argument.Length > 3 && char.IsAsciiLetter(argument[0]) && argument[1] == ':' && argument[2] is '\\' or '/'
        && argument.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

    private static string[] Split(byte[] text) => Encoding.UTF8.GetString(text).Split('\0', StringSplitOptions.RemoveEmptyEntries);
}
