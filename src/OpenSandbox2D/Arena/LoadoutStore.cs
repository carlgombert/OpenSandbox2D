using System.Text.Json;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Looks;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Persists each player's 5 custom Arena loadouts in <c>saves/loadouts.json</c>, keyed by
/// player id so Solo and LAN guest sessions share one consistent file format.
/// </summary>
public static class LoadoutStore
{
    public static string PathFor(string savesDir) => Path.Combine(savesDir, "loadouts.json");

    public static LoadoutProfile LoadOrDefault(
        string path,
        int playerId,
        IReadOnlyDictionary<string, Weapon> weapons,
        LookCatalog? looks = null)
    {
        var all = ReadAll(path);
        if (!all.TryGetValue(playerId.ToString(), out var dto) || dto is null)
            return LoadoutCatalog.CreateDefault(weapons, looks);

        var profile = new LoadoutProfile
        {
            ActiveIndex = dto.ActiveIndex,
            Slots = (dto.Slots ?? new List<LoadoutDto>())
                .Select(s => new LoadoutDef(
                    s.Id ?? "",
                    s.Name ?? "",
                    s.Primary ?? "",
                    s.Secondary ?? "",
                    s.Perk ?? "",
                    string.IsNullOrWhiteSpace(s.Outfit) ? null : s.Outfit,
                    string.IsNullOrWhiteSpace(s.Headgear) ? null : s.Headgear))
                .ToList()
        };
        return LoadoutCatalog.SanitizeProfile(profile, weapons, looks);
    }

    public static void Save(string path, int playerId, LoadoutProfile profile)
    {
        var all = ReadAll(path);
        all[playerId.ToString()] = new ProfileDto
        {
            ActiveIndex = profile.ActiveIndex,
            Slots = profile.Slots.Select(s => new LoadoutDto
            {
                Id = s.Id,
                Name = s.Name,
                Primary = s.PrimaryWeaponId,
                Secondary = s.SecondaryWeaponId,
                Perk = s.PerkId,
                Outfit = s.OutfitId,
                Headgear = s.HeadgearId
            }).ToList()
        };

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(new FileDto { Players = all }, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }

    private static Dictionary<string, ProfileDto?> ReadAll(string path)
    {
        if (!File.Exists(path))
            return new Dictionary<string, ProfileDto?>();
        try
        {
            var dto = JsonSerializer.Deserialize<FileDto>(File.ReadAllText(path), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            return dto?.Players ?? new Dictionary<string, ProfileDto?>();
        }
        catch (JsonException)
        {
            return new Dictionary<string, ProfileDto?>();
        }
    }

    private sealed class FileDto
    {
        public Dictionary<string, ProfileDto?>? Players { get; set; }
    }

    private sealed class ProfileDto
    {
        public int ActiveIndex { get; set; }
        public List<LoadoutDto>? Slots { get; set; }
    }

    private sealed class LoadoutDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Primary { get; set; }
        public string? Secondary { get; set; }
        public string? Perk { get; set; }
        public string? Outfit { get; set; }
        public string? Headgear { get; set; }
    }
}
