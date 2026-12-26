using System.IO;
using System.Text.Json;

namespace StratComm.App;

/// <summary>Choices that belong to the app and not to a game.</summary>
internal sealed record Settings(string? LastProfile = null, bool Controller = false, bool FollowGame = true, bool StartWithWindows = true, bool TrayHintShown = false)
{
    public static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "OpenStrategicCommander");
    public static readonly string ProfileFolder = Path.Combine(Folder, "Profiles");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");

    public static Settings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Settings();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Only the choice for next time is lost.
        }
    }
}
