using System.Text.Json;

namespace OpenSandbox2D.Save;

/// <summary>One player's achievements and the numbers behind them, as saved on disk.</summary>
public sealed class SavedAchievements
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;
    public List<SavedUnlock> Unlocked { get; set; } = new();
    public Dictionary<string, long> Stats { get; set; } = new();
    public Dictionary<string, List<string>> Distinct { get; set; } = new();
}

public sealed class SavedUnlock
{
    public string Id { get; set; } = "";
    public DateTime AtUtc { get; set; }
}

/// <summary>
/// Achievements belong to the profile, not a save slot: <c>saves/achievements.json</c> next to settings,
/// so they carry across slots and new games. Pure C# with no MonoGame types.
/// </summary>
public sealed class AchievementStore
{
    public const string FileName = "achievements.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public AchievementStore(string root)
    {
        Path = System.IO.Path.Combine(root, FileName);
    }

    public string Path { get; }

    /// <summary>The saved record, or an empty one when the file is missing or unreadable.</summary>
    public SavedAchievements Load()
    {
        if (!File.Exists(Path))
            return new SavedAchievements();
        try
        {
            var data = JsonSerializer.Deserialize<SavedAchievements>(File.ReadAllText(Path), Json);
            if (data is null || data.Version < 1 || data.Version > SavedAchievements.CurrentVersion)
                return new SavedAchievements();
            data.Unlocked ??= new List<SavedUnlock>();
            data.Stats ??= new Dictionary<string, long>();
            data.Distinct ??= new Dictionary<string, List<string>>();
            return data;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new SavedAchievements();
        }
    }

    /// <summary>Writes through a temp file so a crash mid-write never leaves half a file.</summary>
    public void Save(SavedAchievements data)
    {
        var dir = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        var tmp = Path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(data, Json));
        File.Move(tmp, Path, overwrite: true);
    }
}
