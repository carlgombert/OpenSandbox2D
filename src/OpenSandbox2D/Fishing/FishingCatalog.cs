using System.Text.Json;
using System.Text.Json.Serialization;
using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Fishing;

/// <summary>Tile rectangle where the player can fish, casting toward <see cref="Cast"/>. Pure.</summary>
public sealed class FishingSpot
{
    public string Map { get; init; } = "";
    public int X { get; init; }
    public int Y { get; init; }
    public int W { get; init; } = 1;
    public int H { get; init; } = 1;
    /// <summary>Cast direction: "south", "north", "east" or "west".</summary>
    public string Cast { get; init; } = "south";

    public bool Contains(string map, int tx, int ty) =>
        string.Equals(map, Map, StringComparison.OrdinalIgnoreCase) &&
        tx >= X && tx < X + W && ty >= Y && ty < Y + H;
}

/// <summary><c>content/data/fishing.json</c>: spots, tuning and the fish table. Pure.</summary>
public sealed class FishingCatalog
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public List<FishingSpot> Spots { get; init; } = new();
    public FishingTuning Tuning { get; init; } = new();
    public List<FishDef> Fish { get; init; } = new();

    public FishingSpot? SpotAt(string map, int tx, int ty) => Spots.FirstOrDefault(s => s.Contains(map, tx, ty));

    public static FishingCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Fishing data not found: {path}", path);
        return Parse(File.ReadAllText(path));
    }

    public static FishingCatalog Parse(string json)
    {
        var raw = JsonSerializer.Deserialize<FishingCatalog>(json, Options)
                  ?? throw new InvalidDataException("fishing.json null.");
        foreach (var f in raw.Fish)
        {
            if (string.IsNullOrWhiteSpace(f.Id))
                throw new InvalidDataException("Fish id required.");
        }

        return new FishingCatalog
        {
            Spots = raw.Spots,
            Tuning = raw.Tuning ?? new FishingTuning(),
            Fish = raw.Fish.Select(Sanitize).ToList()
        };
    }

    private static FishDef Sanitize(FishDef f) => new()
    {
        Id = f.Id,
        Difficulty = Math.Clamp(f.Difficulty, 0f, 100f),
        Behavior = f.Behavior,
        Weight = Math.Max(0f, f.Weight),
        FromHour = Math.Clamp(f.FromHour, 0f, 24f),
        ToHour = Math.Clamp(f.ToHour, 0f, 24f),
        MinCm = Math.Max(1, f.MinCm),
        MaxCm = Math.Max(Math.Max(1, f.MinCm), f.MaxCm),
        Junk = f.Junk,
        Seasons = f.Seasons is { Count: > 0 } ? f.Seasons.Distinct().ToArray() : null,
        SeasonWeights = f.SeasonWeights is { Count: > 0 }
            ? f.SeasonWeights.ToDictionary(kv => kv.Key, kv => Math.Max(0f, kv.Value))
            : null
    };
}
