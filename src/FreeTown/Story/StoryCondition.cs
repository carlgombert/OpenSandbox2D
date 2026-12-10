using System.Text.Json;

namespace FreeTown.Story;

/// <summary>
/// A predicate over <see cref="IStoryState"/>, written in JSON as an object whose keys must all hold:
/// <c>flag</c>, <c>notFlag</c> (string or array), <c>item</c> + <c>min</c>, <c>map</c>, <c>notMap</c>,
/// <c>dayMin</c>, <c>dayMax</c>, <c>hourFrom</c> + <c>hourTo</c> (wraps past midnight), <c>npcDead</c>,
/// <c>npcAlive</c>, <c>any</c>, <c>all</c> (arrays of conditions) and <c>not</c> (a condition).
/// An empty object is always true.
/// </summary>
public sealed class StoryCondition
{
    public static readonly StoryCondition Always = new();

    public IReadOnlyList<string> Flags { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> NotFlags { get; init; } = Array.Empty<string>();
    public string? Item { get; init; }
    public int ItemMin { get; init; } = 1;
    public string? Map { get; init; }
    public string? NotMap { get; init; }
    public int? DayMin { get; init; }
    public int? DayMax { get; init; }
    public float? HourFrom { get; init; }
    public float? HourTo { get; init; }
    public string? NpcDead { get; init; }
    public string? NpcAlive { get; init; }
    public IReadOnlyList<StoryCondition> Any { get; init; } = Array.Empty<StoryCondition>();
    public IReadOnlyList<StoryCondition> All { get; init; } = Array.Empty<StoryCondition>();
    public StoryCondition? Not { get; init; }

    public bool Evaluate(IStoryState s)
    {
        foreach (var f in Flags)
        {
            if (!s.HasFlag(f))
                return false;
        }

        foreach (var f in NotFlags)
        {
            if (s.HasFlag(f))
                return false;
        }

        if (Item is not null && !s.HasItem(Item, ItemMin))
            return false;
        if (Map is not null && !string.Equals(s.MapId, Map, StringComparison.OrdinalIgnoreCase))
            return false;
        if (NotMap is not null && string.Equals(s.MapId, NotMap, StringComparison.OrdinalIgnoreCase))
            return false;
        if (DayMin is { } dmin && s.Day < dmin)
            return false;
        if (DayMax is { } dmax && s.Day > dmax)
            return false;
        if (HourFrom is { } from && HourTo is { } to && !InHours(s.Hour, from, to))
            return false;
        if (NpcDead is not null && !s.IsNpcDead(NpcDead))
            return false;
        if (NpcAlive is not null && s.IsNpcDead(NpcAlive))
            return false;
        if (Any.Count > 0 && !Any.Any(c => c.Evaluate(s)))
            return false;
        if (All.Any(c => !c.Evaluate(s)))
            return false;
        if (Not is not null && Not.Evaluate(s))
            return false;
        return true;
    }

    /// <summary>Half-open hour window [from, to); wraps past midnight when from &gt; to.</summary>
    public static bool InHours(float hour, float from, float to) =>
        from <= to ? hour >= from && hour < to : hour >= from || hour < to;

    public static StoryCondition Parse(JsonElement el, string context)
    {
        if (el.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return Always;
        if (el.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"{context}: condition must be an object.");

        foreach (var p in el.EnumerateObject())
        {
            if (!KnownKeys.Contains(p.Name))
                throw new InvalidDataException($"{context}: unknown condition key '{p.Name}'.");
        }

        return new StoryCondition
        {
            Flags = Strings(el, "flag", context),
            NotFlags = Strings(el, "notFlag", context),
            Item = Str(el, "item"),
            ItemMin = el.TryGetProperty("min", out var min) && min.ValueKind == JsonValueKind.Number ? min.GetInt32() : 1,
            Map = Str(el, "map"),
            NotMap = Str(el, "notMap"),
            DayMin = Int(el, "dayMin"),
            DayMax = Int(el, "dayMax"),
            HourFrom = Float(el, "hourFrom"),
            HourTo = Float(el, "hourTo"),
            NpcDead = Str(el, "npcDead"),
            NpcAlive = Str(el, "npcAlive"),
            Any = List(el, "any", context),
            All = List(el, "all", context),
            Not = el.TryGetProperty("not", out var not) ? Parse(not, $"{context}.not") : null
        };
    }

    private static readonly HashSet<string> KnownKeys = new(StringComparer.Ordinal)
    {
        "flag", "notFlag", "item", "min", "map", "notMap", "dayMin", "dayMax", "hourFrom", "hourTo",
        "npcDead", "npcAlive", "any", "all", "not"
    };

    private static IReadOnlyList<string> Strings(JsonElement el, string name, string context)
    {
        if (!el.TryGetProperty(name, out var p))
            return Array.Empty<string>();
        return p.ValueKind switch
        {
            JsonValueKind.String => new[] { p.GetString()! },
            JsonValueKind.Array => p.EnumerateArray().Select(x => x.GetString()
                ?? throw new InvalidDataException($"{context}: '{name}' entries must be strings.")).ToArray(),
            _ => throw new InvalidDataException($"{context}: '{name}' must be a string or an array.")
        };
    }

    private static IReadOnlyList<StoryCondition> List(JsonElement el, string name, string context)
    {
        if (!el.TryGetProperty(name, out var p))
            return Array.Empty<StoryCondition>();
        if (p.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{context}: '{name}' must be an array.");
        return p.EnumerateArray().Select((c, i) => Parse(c, $"{context}.{name}[{i}]")).ToArray();
    }

    private static string? Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static int? Int(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetInt32() : null;

    private static float? Float(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetSingle() : null;
}
