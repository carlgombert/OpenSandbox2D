using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSandbox2D.Stats;

/// <summary>Stat definitions and their categories, in screen order (content/data/stats.json). Pure C#.</summary>
public sealed class StatCatalog
{
    private readonly Dictionary<string, StatDef> _byId = new(StringComparer.OrdinalIgnoreCase);

    public StatCatalog(IEnumerable<StatCategory> categories, IEnumerable<StatDef> stats)
    {
        Categories = categories.ToList();
        Stats = stats.ToList();
        foreach (var s in Stats)
        {
            if (!_byId.TryAdd(s.Id, s))
                throw new InvalidDataException($"stats.json: duplicate stat id '{s.Id}'.");
        }

        foreach (var s in Stats)
        {
            if (!Categories.Any(c => string.Equals(c.Id, s.Category, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"stats.json: stat '{s.Id}' names unknown category '{s.Category}'.");
            if (s.Kind != StatKind.Derived)
                continue;
            if (s.Op == StatOp.None || s.A is null || s.B is null || !_byId.ContainsKey(s.A) || !_byId.ContainsKey(s.B))
                throw new InvalidDataException($"stats.json: derived stat '{s.Id}' needs an op and two known stats.");
            if (_byId[s.A].Kind == StatKind.Derived || _byId[s.B].Kind == StatKind.Derived)
                throw new InvalidDataException($"stats.json: derived stat '{s.Id}' must be built from stored stats.");
        }
    }

    public static StatCatalog Empty { get; } = new(Array.Empty<StatCategory>(), Array.Empty<StatDef>());

    public IReadOnlyList<StatCategory> Categories { get; }
    public IReadOnlyList<StatDef> Stats { get; }

    public StatDef? Find(string id) => _byId.TryGetValue(id, out var d) ? d : null;

    public IEnumerable<StatDef> In(string categoryId) =>
        Stats.Where(s => string.Equals(s.Category, categoryId, StringComparison.OrdinalIgnoreCase));

    // ------------------------------------------------------------------ JSON
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private sealed class FileDto
    {
        public List<CategoryDto> Categories { get; set; } = new();
        public List<StatDto> Stats { get; set; } = new();
    }

    private sealed class CategoryDto
    {
        public string Id { get; set; } = "";
        public string En { get; set; } = "";
    }

    private sealed class StatDto
    {
        public string Id { get; set; } = "";
        public string En { get; set; } = "";
        public string Category { get; set; } = "";
        public StatKind Kind { get; set; } = StatKind.Total;
        public StatFormat Format { get; set; } = StatFormat.Count;
        public StatOp Op { get; set; } = StatOp.None;
        public string? A { get; set; }
        public string? B { get; set; }
    }

    public static StatCatalog Parse(string json)
    {
        var dto = JsonSerializer.Deserialize<FileDto>(json, Json) ?? new FileDto();
        return new StatCatalog(
            dto.Categories.Select(c => new StatCategory(c.Id, c.En)),
            dto.Stats.Select(s => new StatDef(s.Id, s.En, s.Category, s.Kind, s.Format, s.Op, s.A, s.B)));
    }

    public static StatCatalog LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path)) : Empty;
}
