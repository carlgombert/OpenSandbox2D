using System.Text.Json;

namespace FreeTown.Combat;

public static class WeaponCatalog
{
    public static IReadOnlyDictionary<string, Weapon> LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Weapons not found: {path}", path);

        var json = File.ReadAllText(path);
        var dtos = JsonSerializer.Deserialize<List<WeaponDto>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("weapons.json null.");

        var map = new Dictionary<string, Weapon>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in dtos)
        {
            if (string.IsNullOrWhiteSpace(d.Id))
                throw new InvalidDataException("Weapon id required.");
            map[d.Id] = new Weapon(
                d.Id,
                d.Damage,
                d.FireInterval <= 0 ? 0.25f : d.FireInterval,
                d.ProjectileSpeed <= 0 ? 220f : d.ProjectileSpeed,
                d.Spread,
                d.PelletCount <= 0 ? 1 : d.PelletCount);
        }

        return map;
    }

    private sealed class WeaponDto
    {
        public string Id { get; set; } = "";
        public int Damage { get; set; }
        public float FireInterval { get; set; }
        public float ProjectileSpeed { get; set; }
        public float Spread { get; set; }
        public int PelletCount { get; set; }
    }
}
