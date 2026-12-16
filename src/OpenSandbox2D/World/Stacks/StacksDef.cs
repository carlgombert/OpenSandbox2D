using System.Text.Json;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.World.Stacks;

/// <summary>
/// Someone at the master panel who opens an aisle every so often (<see cref="EveryMin"/>..<see cref="EveryMax"/>
/// seconds), after <see cref="Warn"/> seconds of buzzer. Works only while <see cref="When"/> holds and
/// <see cref="Npc"/> (if any) is alive.
/// </summary>
public sealed record StacksOperatorDef(string? Npc, float EveryMin, float EveryMax, float Warn, StoryCondition When);

/// <summary>
/// A bank of compact mobile shelving (content/data/stacks.json): <see cref="Carriages"/> carriages, each
/// <see cref="Width"/> tiles wide and <see cref="Depth"/> deep, on rails running east-west from tile
/// (<see cref="X"/>, <see cref="Y"/>), with room for one open aisle. Slot s is the gap at x = X + s * Width.
/// Carriage i draws as prop <c>{SpritePrefix}{i}</c>.
/// </summary>
public sealed record StacksDef(
    string Id,
    string Map,
    int X,
    int Y,
    int Carriages,
    int Width,
    int Depth,
    int StartGap,
    float Speed,
    string SpritePrefix,
    int SqueezeDamage,
    float NoiseRadius,
    StacksOperatorDef? Operator)
{
    public int Slots => Carriages + 1;
    public float Right => X + Slots * Width;
    public float Bottom => Y + Depth;
}

public sealed class StacksCatalog
{
    private readonly StacksDef[] _defs;
    public static readonly StacksCatalog Empty = new(Array.Empty<StacksDef>());
    public StacksCatalog(IEnumerable<StacksDef> defs) => _defs = defs.ToArray();
    public IReadOnlyList<StacksDef> All => _defs;

    public StacksDef? ForMap(string mapId) =>
        _defs.FirstOrDefault(d => string.Equals(d.Map, mapId, StringComparison.OrdinalIgnoreCase));

    public static StacksCatalog LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), Path.GetFileName(path)) : Empty;

    public static StacksCatalog Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty("stacks", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'stacks' array.");
        var list = new List<StacksDef>();
        var i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            var ctx = $"{source}[{i++}]";
            var id = S(el, "id");
            var map = S(el, "map");
            if (id.Length == 0 || map.Length == 0)
                throw new InvalidDataException($"{ctx}: needs 'id' and 'map'.");
            var carriages = I(el, "carriages", 0);
            if (carriages < 1)
                throw new InvalidDataException($"{ctx}: needs at least one carriage.");
            StacksOperatorDef? op = null;
            if (el.TryGetProperty("operator", out var o) && o.ValueKind == JsonValueKind.Object)
            {
                var every = o.TryGetProperty("every", out var e) && e.ValueKind == JsonValueKind.Array
                    ? e.EnumerateArray().Select(v => v.GetSingle()).ToArray()
                    : new[] { 20f, 30f };
                op = new StacksOperatorDef(o.TryGetProperty("npc", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null,
                    every[0], every.Length > 1 ? every[1] : every[0], F(o, "warn", 3f),
                    o.TryGetProperty("when", out var w) ? StoryCondition.Parse(w, $"{ctx}.operator.when") : StoryCondition.Always);
            }

            list.Add(new StacksDef(id, map, I(el, "x", 0), I(el, "y", 0), carriages, Math.Max(1, I(el, "width", 2)),
                Math.Max(1, I(el, "depth", 6)), Math.Clamp(I(el, "gap", carriages), 0, carriages), Math.Max(0.1f, F(el, "speed", 3f)),
                S(el, "sprite", "stacks_carriage_"), I(el, "squeezeDamage", 15), F(el, "noise", 9f), op));
        }

        return new StacksCatalog(list);
    }

    private static string S(JsonElement e, string k, string fb = "") =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : fb;

    private static int I(JsonElement e, string k, int fb) =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : fb;

    private static float F(JsonElement e, string k, float fb) =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fb;
}
