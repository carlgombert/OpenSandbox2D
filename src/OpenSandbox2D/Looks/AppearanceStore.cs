using System.Text.Json;

namespace OpenSandbox2D.Looks;

/// <summary>
/// saves/appearance.json: each player's look, keyed by player id, so solo and LAN share one file shape.
/// Stand-in until looks are part of the main save game.
/// </summary>
public static class AppearanceStore
{
    public static string PathFor(string savesDir) => Path.Combine(savesDir, "appearance.json");

    public static bool TryLoad(string path, int playerId, out PlayerAppearance look)
    {
        look = null!;
        var all = ReadAll(path);
        if (!all.TryGetValue(playerId.ToString(), out var dto) || dto is null)
            return false;
        look = new PlayerAppearance(dto.Haircut ?? "", dto.HairColor ?? "", dto.Outfit ?? "", dto.Skin ?? "",
            string.IsNullOrWhiteSpace(dto.Headgear) ? "none" : dto.Headgear!);
        return true;
    }

    /// <summary>Write one player's look, keeping the other players' entries.</summary>
    public static void Save(string path, int playerId, PlayerAppearance look)
    {
        var all = ReadAll(path);
        all[playerId.ToString()] = new LookDto
        {
            Haircut = look.Haircut,
            HairColor = look.HairColor,
            Outfit = look.Outfit,
            Skin = look.Skin,
            Headgear = look.Headgear
        };
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        var json = JsonSerializer.Serialize(new FileDto { Players = all }, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }

    private static Dictionary<string, LookDto?> ReadAll(string path)
    {
        if (!File.Exists(path))
            return new Dictionary<string, LookDto?>();
        try
        {
            var dto = JsonSerializer.Deserialize<FileDto>(File.ReadAllText(path), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            return dto?.Players ?? new Dictionary<string, LookDto?>();
        }
        catch (JsonException)
        {
            return new Dictionary<string, LookDto?>();
        }
    }

    private sealed class FileDto
    {
        public Dictionary<string, LookDto?>? Players { get; set; }
    }

    private sealed class LookDto
    {
        public string? Haircut { get; set; }
        public string? HairColor { get; set; }
        public string? Outfit { get; set; }
        public string? Skin { get; set; }
        public string? Headgear { get; set; }
    }
}
