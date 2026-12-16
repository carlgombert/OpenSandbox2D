using System.Text.Json;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Story;

/// <summary>
/// Props that change with the story (content/story/props.json): the vault door swings open, the day gate rises,
/// a steel gate is pulled across the Moscow turnstiles during the blockade. A rule matches an authored prop by
/// map, tile and id and swaps or removes it, or adds a new prop at a tile, while <see cref="When"/> holds.
/// <code>{ "map": "interior_moscow_bank", "x": 30, "y": 13, "prop": "vault_door_big", "swap": "vault_door_open", "when": {...} }
/// { "map": "interior_moscow_station", "x": 19.5, "y": 12, "add": "station_gate_shut", "solid": true, "when": {...} }</code>
/// Tiles are the generator's: a prop at tile (x, y) stands at pixel (x*16+8, y*16+15).
/// </summary>
public sealed record StoryPropRule(
    string Map,
    float X,
    float Y,
    string? Prop,
    string? Swap,
    bool Remove,
    string? Add,
    bool? Solid,
    StoryCondition When,
    bool FreePlay = false)
{
    /// <summary>Does the rule apply now? In a free-play save only <c>"freePlay": true</c> rules run.</summary>
    public bool Holds(IStoryState s, bool story) => (story || FreePlay) && When.Evaluate(s);

    public const int Tile = 16;

    public float PixelX => X * Tile + Tile / 2f;
    public float PixelY => Y * Tile + Tile - 1;

    public bool Matches(MapProp p) =>
        Prop is not null &&
        string.Equals(p.PropId, Prop, StringComparison.OrdinalIgnoreCase) &&
        Math.Abs(p.X - PixelX) <= Tile / 2f + 0.5f &&
        Math.Abs(p.Y - PixelY) <= Tile / 2f + 0.5f;
}

public sealed class StoryProps
{
    private readonly StoryPropRule[] _rules;

    public static readonly StoryProps Empty = new(Array.Empty<StoryPropRule>());

    public StoryProps(IEnumerable<StoryPropRule> rules) => _rules = rules.ToArray();

    public IReadOnlyList<StoryPropRule> Rules => _rules;

    /// <summary>Which rules for <paramref name="mapId"/> hold now, as a short key that changes when they change.</summary>
    public string Signature(string mapId, IStoryState s, bool story = true)
    {
        Span<char> buf = stackalloc char[Math.Min(256, Math.Max(1, _rules.Length))];
        var n = 0;
        for (var i = 0; i < _rules.Length && n < buf.Length; i++)
        {
            var r = _rules[i];
            if (!string.Equals(r.Map, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            buf[n++] = r.Holds(s, story) ? '1' : '0';
        }

        return new string(buf[..n]);
    }

    /// <summary>The props of <paramref name="mapId"/> as the story has them now.</summary>
    public IReadOnlyList<MapProp> Apply(string mapId, IReadOnlyList<MapProp> baseObjects, IStoryState s, bool story = true)
    {
        var active = _rules.Where(r => string.Equals(r.Map, mapId, StringComparison.OrdinalIgnoreCase) && r.Holds(s, story)).ToArray();
        if (active.Length == 0)
            return baseObjects;

        var result = new List<MapProp>(baseObjects.Count + 4);
        foreach (var p in baseObjects)
        {
            var rule = active.FirstOrDefault(r => r.Matches(p));
            if (rule is null)
            {
                result.Add(p);
                continue;
            }

            if (rule.Remove)
                continue;
            if (rule.Swap is { } swap)
                result.Add(new MapProp(swap, p.X, p.Y, rule.Solid ?? p.Solid, p.Rotation, p.Readable, p.TextRu, p.TextEn)
                    { Flat = p.Flat, FlipX = p.FlipX });
        }

        foreach (var r in active)
        {
            if (r.Add is { } add)
                result.Add(new MapProp(add, r.PixelX, r.PixelY, r.Solid ?? true));
        }

        return result;
    }

    public static StoryProps LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), Path.GetFileName(path)) : Empty;

    public static StoryProps Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty("props", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'props' array.");
        var list = new List<StoryPropRule>();
        var i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            var ctx = $"{source}[{i++}]";
            string? S(string k) => el.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            var map = S("map") ?? throw new InvalidDataException($"{ctx}: needs a map.");
            var prop = S("prop");
            var swap = S("swap");
            var add = S("add");
            var remove = el.TryGetProperty("remove", out var rm) && rm.ValueKind == JsonValueKind.True;
            if ((swap is not null || remove) && prop is null)
                throw new InvalidDataException($"{ctx}: swap/remove needs the prop it replaces.");
            if (swap is null && !remove && add is null)
                throw new InvalidDataException($"{ctx}: needs swap, remove or add.");
            bool? solid = el.TryGetProperty("solid", out var so) && so.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? so.GetBoolean()
                : null;
            var when = el.TryGetProperty("when", out var w) ? StoryCondition.Parse(w, ctx) : StoryCondition.Always;
            var freePlay = el.TryGetProperty("freePlay", out var fp) && fp.ValueKind == JsonValueKind.True;
            list.Add(new StoryPropRule(map, el.GetProperty("x").GetSingle(), el.GetProperty("y").GetSingle(),
                prop, swap, remove, add, solid, when, freePlay));
        }

        return new StoryProps(list);
    }
}
