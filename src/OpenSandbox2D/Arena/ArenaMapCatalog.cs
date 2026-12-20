using System.Text.Json;

namespace OpenSandbox2D.Arena;

public readonly record struct TileCoord(int X, int Y);

public sealed record ArenaMapDef(
    string Id,
    string NameEn,
    string DescriptionEn,
    string RecommendedPlayers,
    IReadOnlyList<TileCoord> AlphaSpawns,
    IReadOnlyList<TileCoord> BravoSpawns,
    IReadOnlyList<TileCoord> FfaSpawns,
    IReadOnlyList<TileCoord> Waypoints,
    RoyaleMapDef? Royale = null);

public sealed record BotDifficultyProfile(
    BotDifficulty Difficulty,
    float ReactionSeconds,
    float AimErrorDegrees,
    float FireCadenceScale,
    float MoveSpeedScale,
    float SightRange,
    float StrafeChance,
    bool UsesKillstreaks);

public sealed class ArenaBotCatalog
{
    public IReadOnlyList<string> Callsigns { get; }
    public IReadOnlyList<string> Outfits { get; }
    public IReadOnlyList<string> Headgear { get; }
    public IReadOnlyList<string> PrimaryWeapons { get; }
    public IReadOnlyList<string> SecondaryWeapons { get; }
    private readonly Dictionary<BotDifficulty, BotDifficultyProfile> _profiles;

    public ArenaBotCatalog(
        IReadOnlyList<string> callsigns,
        IReadOnlyList<string> outfits,
        IReadOnlyList<string> headgear,
        IReadOnlyList<string> primaryWeapons,
        IReadOnlyList<string> secondaryWeapons,
        IReadOnlyDictionary<BotDifficulty, BotDifficultyProfile> profiles)
    {
        Callsigns = callsigns;
        Outfits = outfits;
        Headgear = headgear;
        PrimaryWeapons = primaryWeapons;
        SecondaryWeapons = secondaryWeapons;
        _profiles = new Dictionary<BotDifficulty, BotDifficultyProfile>(profiles);
    }

    public BotDifficultyProfile Profile(BotDifficulty diff) =>
        _profiles.TryGetValue(diff, out var p) ? p : _profiles[BotDifficulty.Regular];

    public static ArenaBotCatalog LoadFromFile(string path) => Parse(File.ReadAllText(path));

    public static ArenaBotCatalog Parse(string json)
    {
        var dto = JsonSerializer.Deserialize<BotFileDto>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("arena_bots.json is empty.");
        var profiles = new Dictionary<BotDifficulty, BotDifficultyProfile>();
        foreach (var d in dto.Difficulties ?? new List<DifficultyDto>())
        {
            if (Enum.TryParse<BotDifficulty>(d.Id, ignoreCase: true, out var diff))
            {
                profiles[diff] = new BotDifficultyProfile(
                    diff,
                    Math.Clamp(d.ReactionSeconds, 0.05f, 1.5f),
                    Math.Clamp(d.AimErrorDegrees, 0.5f, 30f),
                    Math.Clamp(d.FireCadenceScale, 0.5f, 2.5f),
                    Math.Clamp(d.MoveSpeedScale, 0.6f, 1f),   // never faster than the player
                    Math.Clamp(d.SightRange, 120f, 450f),
                    Math.Clamp(d.StrafeChance, 0f, 1f),
                    d.UsesKillstreaks);
            }
        }
        return new ArenaBotCatalog(
            dto.Callsigns ?? new[] { "Volk", "Sokol" },
            dto.Outfits ?? new[] { "mil_woodland" },
            dto.Headgear ?? new[] { "helmet_steel" },
            dto.PrimaryWeapons ?? new[] { "rifle" },
            dto.SecondaryWeapons ?? new[] { "pistol" },
            profiles);
    }

    private sealed class BotFileDto
    {
        public string[]? Callsigns { get; set; }
        public string[]? Outfits { get; set; }
        public string[]? Headgear { get; set; }
        public string[]? PrimaryWeapons { get; set; }
        public string[]? SecondaryWeapons { get; set; }
        public List<DifficultyDto>? Difficulties { get; set; }
    }

    private sealed class DifficultyDto
    {
        public string Id { get; set; } = "";
        public float ReactionSeconds { get; set; } = 0.4f;
        public float AimErrorDegrees { get; set; } = 9f;
        public float FireCadenceScale { get; set; } = 1.15f;
        public float MoveSpeedScale { get; set; } = 0.95f;
        public float SightRange { get; set; } = 280f;
        public float StrafeChance { get; set; } = 0.5f;
        public bool UsesKillstreaks { get; set; }
    }
}

public sealed class ArenaCatalog
{
    public IReadOnlyList<ArenaMapDef> Maps { get; }
    public IReadOnlyList<string> GunGameLadder { get; }
    public ArenaBotCatalog Bots { get; }
    /// <summary>Battle Royale loot, heals and storm (null when <c>royale.json</c> is missing).</summary>
    public RoyaleCatalog? Royale { get; }

    private readonly Dictionary<string, ArenaMapDef> _mapsById;

    public ArenaCatalog(IReadOnlyList<ArenaMapDef> maps, IReadOnlyList<string> gunGameLadder, ArenaBotCatalog bots,
        RoyaleCatalog? royale = null)
    {
        Maps = maps;
        GunGameLadder = gunGameLadder;
        Bots = bots;
        Royale = royale;
        _mapsById = maps.ToDictionary(m => m.Id, StringComparer.OrdinalIgnoreCase);
    }

    public ArenaMapDef GetMap(string id) =>
        _mapsById.TryGetValue(id, out var m) ? m : Maps[0];

    public bool IsBattlegroundMap(string mapId) => _mapsById.ContainsKey(mapId);

    public string GunGameWeaponForTier(int tier)
    {
        if (GunGameLadder.Count == 0) return "pistol";
        return GunGameLadder[Math.Clamp(tier, 0, GunGameLadder.Count - 1)];
    }

    public static ArenaCatalog LoadFromDataDir(string dataDir)
    {
        var maps = LoadMaps(Path.Combine(dataDir, "arena_maps.json"));
        var ladder = LoadGunGameLadder(Path.Combine(dataDir, "arena_modes.json"));
        var bots = ArenaBotCatalog.LoadFromFile(Path.Combine(dataDir, "arena_bots.json"));
        var royalePath = Path.Combine(dataDir, "royale.json");
        var royale = File.Exists(royalePath) ? RoyaleCatalog.LoadFromFile(royalePath) : null;
        return new ArenaCatalog(maps, ladder, bots, royale);
    }

    public static IReadOnlyList<ArenaMapDef> LoadMaps(string path)
    {
        var dtos = JsonSerializer.Deserialize<List<MapDto>>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("arena_maps.json is empty.");
        return dtos.Select(d => new ArenaMapDef(
            d.Id ?? "",
            d.NameEn ?? d.Id ?? "",
            d.DescriptionEn ?? "",
            d.RecommendedPlayers ?? "2-10",
            ToCoords(d.AlphaSpawns),
            ToCoords(d.BravoSpawns),
            ToCoords(d.FfaSpawns),
            ToCoords(d.Waypoints),
            ToRoyale(d.Royale))).ToList();
    }

    public static IReadOnlyList<string> LoadGunGameLadder(string path)
    {
        var dto = JsonSerializer.Deserialize<ModesDto>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("arena_modes.json is empty.");
        return dto.GunGameLadder ?? Array.Empty<string>();
    }

    private static RoyaleMapDef? ToRoyale(RoyaleDto? r)
    {
        if (r is null) return null;
        var pois = (r.Pois ?? new()).Select(p => new RoyalePoi(p.NameEn ?? "", p.X, p.Y, Math.Max(2, p.Radius), Math.Max(1, p.LootWeight))).ToList();
        var chests = (r.ChestSpots ?? new()).Select(c => new RoyaleChestSpot(c.Kind ?? "footlocker", c.X, c.Y, Math.Clamp(c.Chance <= 0 ? 0.7f : c.Chance, 0f, 1f))).ToList();
        return new RoyaleMapDef(pois, chests, ToCoords(r.FloorSpots), ToCoords(r.LandingSpots));
    }

    private static IReadOnlyList<TileCoord> ToCoords(List<int[]>? raw)
    {
        if (raw is null) return Array.Empty<TileCoord>();
        var list = new List<TileCoord>(raw.Count);
        foreach (var pair in raw)
            if (pair is { Length: >= 2 })
                list.Add(new TileCoord(pair[0], pair[1]));
        return list;
    }

    private sealed class MapDto
    {
        public string? Id { get; set; }
        public string? NameEn { get; set; }
        public string? DescriptionEn { get; set; }
        public string? RecommendedPlayers { get; set; }
        public List<int[]>? AlphaSpawns { get; set; }
        public List<int[]>? BravoSpawns { get; set; }
        public List<int[]>? FfaSpawns { get; set; }
        public List<int[]>? Waypoints { get; set; }
        public RoyaleDto? Royale { get; set; }
    }

    private sealed class RoyaleDto
    {
        public List<PoiDto>? Pois { get; set; }
        public List<ChestSpotDto>? ChestSpots { get; set; }
        public List<int[]>? FloorSpots { get; set; }
        public List<int[]>? LandingSpots { get; set; }
    }

    private sealed class PoiDto
    {
        public string? NameEn { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Radius { get; set; } = 8;
        public int LootWeight { get; set; } = 1;
    }

    private sealed class ChestSpotDto
    {
        public string? Kind { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public float Chance { get; set; }
    }

    private sealed class ModesDto
    {
        public string[]? GunGameLadder { get; set; }
    }
}
