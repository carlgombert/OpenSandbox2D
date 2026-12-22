using System.Text.Json;

namespace OpenSandbox2D.Achievements;

/// <summary><c>content/data/achievements.json</c>: every achievement in display order. Pure.</summary>
public sealed class AchievementCatalog
{
    public const string DefaultIcon = "ui_trophy";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly Dictionary<string, AchievementDef> _byId;

    public AchievementCatalog(IEnumerable<AchievementDef> defs)
    {
        All = defs.ToList();
        _byId = new Dictionary<string, AchievementDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in All)
        {
            if (string.IsNullOrWhiteSpace(d.Id))
                throw new InvalidDataException("Achievement id required.");
            if (string.IsNullOrWhiteSpace(d.Title) || string.IsNullOrWhiteSpace(d.Description))
                throw new InvalidDataException($"Achievement '{d.Id}' needs a title and a description.");
            if (string.IsNullOrWhiteSpace(d.Condition.Stat))
                throw new InvalidDataException($"Achievement '{d.Id}' needs a condition stat.");
            if (d.Condition.AtLeast < 1)
                throw new InvalidDataException($"Achievement '{d.Id}' needs atLeast of 1 or more.");
            if (!_byId.TryAdd(d.Id, d))
                throw new InvalidDataException($"Duplicate achievement id '{d.Id}'.");
        }
    }

    public static AchievementCatalog Empty { get; } = new(Array.Empty<AchievementDef>());

    public IReadOnlyList<AchievementDef> All { get; }

    public int Count => All.Count;

    public bool TryGet(string id, out AchievementDef def) => _byId.TryGetValue(id, out def!);

    /// <summary>Achievements whose condition reads <paramref name="stat"/>.</summary>
    public IEnumerable<AchievementDef> UsingStat(string stat) =>
        All.Where(d => string.Equals(d.Condition.Stat, stat, StringComparison.OrdinalIgnoreCase));

    public static AchievementCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Achievement data not found: {path}", path);
        return Parse(File.ReadAllText(path));
    }

    public static AchievementCatalog Parse(string json)
    {
        var raw = JsonSerializer.Deserialize<Dto>(json, Options) ?? throw new InvalidDataException("achievements.json null.");
        return new AchievementCatalog(raw.Achievements.Select(a => new AchievementDef
        {
            Id = a.Id?.Trim() ?? "",
            Title = a.Title?.Trim() ?? "",
            Description = a.Description?.Trim() ?? "",
            Icon = string.IsNullOrWhiteSpace(a.Icon) ? DefaultIcon : a.Icon.Trim(),
            Condition = new AchievementCondition
            {
                Stat = a.Condition?.Stat?.Trim() ?? "",
                AtLeast = a.Condition?.AtLeast ?? 1
            }
        }));
    }

    private sealed class Dto
    {
        public List<EntryDto> Achievements { get; init; } = new();
    }

    private sealed class EntryDto
    {
        public string? Id { get; init; }
        public string? Title { get; init; }
        public string? Description { get; init; }
        public string? Icon { get; init; }
        public ConditionDto? Condition { get; init; }
    }

    private sealed class ConditionDto
    {
        public string? Stat { get; init; }
        public long? AtLeast { get; init; }
    }
}
