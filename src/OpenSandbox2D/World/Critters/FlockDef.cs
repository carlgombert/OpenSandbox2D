using System.Text.Json;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.World.Critters;

/// <summary>
/// A flock of small animals (content/data/critters.json) living on <see cref="Map"/> while <see cref="When"/> holds:
/// <see cref="Count"/> of them, spawned in the area (<see cref="AreaX"/>, <see cref="AreaY"/>, <see cref="AreaW"/>,
/// <see cref="AreaH"/>, tiles) and drifting back toward it. They peck and wander, scatter from a player who comes
/// within <see cref="Scare"/> tiles (<see cref="ScareSprint"/> if sprinting), run out of breath after
/// <see cref="StaminaSeconds"/> of running and flap sideways when cornered. E within <see cref="Reach"/> tiles grabs
/// one (<see cref="ItemId"/> into the bag); a bullet drops one where it stood.
/// </summary>
public sealed record FlockDef(
    string Id,
    string Map,
    string Sprite,
    IReadOnlyList<string> Variants,
    int Count,
    float AreaX,
    float AreaY,
    float AreaW,
    float AreaH,
    string ItemId,
    StoryCondition When,
    bool FreePlay,
    float WalkSpeed,
    float RunSpeed,
    float Scare,
    float ScareSprint,
    float StaminaSeconds,
    float Reach,
    int Goal,
    string CounterEn,
    string PromptEn,
    string CaughtEn,
    string EscapedEn)
{
    public float CenterX => AreaX + AreaW / 2f;
    public float CenterY => AreaY + AreaH / 2f;

    public bool InArea(float x, float y) => x >= AreaX && x < AreaX + AreaW && y >= AreaY && y < AreaY + AreaH;
}

public sealed class CritterCatalog
{
    private readonly FlockDef[] _defs;
    public static readonly CritterCatalog Empty = new(Array.Empty<FlockDef>());
    public CritterCatalog(IEnumerable<FlockDef> defs) => _defs = defs.ToArray();
    public IReadOnlyList<FlockDef> All => _defs;

    /// <summary>The flock living on <paramref name="mapId"/> now; outside story mode only <see cref="FlockDef.FreePlay"/> ones.</summary>
    public FlockDef? ActiveFor(string mapId, IStoryState s, bool storyMode = true) =>
        _defs.FirstOrDefault(d => string.Equals(d.Map, mapId, StringComparison.OrdinalIgnoreCase) &&
                                  (storyMode || d.FreePlay) && d.When.Evaluate(s));

    public static CritterCatalog LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), Path.GetFileName(path)) : Empty;

    public static CritterCatalog Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty("flocks", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'flocks' array.");
        var list = new List<FlockDef>();
        var i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            var ctx = $"{source}[{i++}]";
            var id = S(el, "id");
            var map = S(el, "map");
            var item = S(el, "item");
            if (id.Length == 0 || map.Length == 0 || item.Length == 0)
                throw new InvalidDataException($"{ctx}: needs 'id', 'map' and 'item'.");
            var area = el.TryGetProperty("area", out var a) && a.ValueKind == JsonValueKind.Array
                ? a.EnumerateArray().Select(v => v.GetSingle()).ToArray()
                : Array.Empty<float>();
            if (area.Length != 4 || area[2] <= 0f || area[3] <= 0f)
                throw new InvalidDataException($"{ctx}: 'area' is [x, y, w, h] in tiles.");
            var variants = el.TryGetProperty("variants", out var vs) && vs.ValueKind == JsonValueKind.Array
                ? vs.EnumerateArray().Select(v => v.GetString() ?? "").Where(v => v.Length > 0).ToArray()
                : Array.Empty<string>();
            var text = el.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.Object ? t : default;
            string Tx(string k, string fb) => text.ValueKind == JsonValueKind.Object ? S(text, k, fb) : fb;
            var walk = Math.Max(0.1f, F(el, "walkSpeed", 0.9f));
            var scare = Math.Max(0.5f, F(el, "scare", 2.6f));
            list.Add(new FlockDef(id, map, S(el, "sprite", "critter_" + id), variants.Length > 0 ? variants : new[] { "" },
                Math.Max(1, I(el, "count", 6)), area[0], area[1], area[2], area[3], item,
                el.TryGetProperty("when", out var w) ? StoryCondition.Parse(w, $"{ctx}.when") : StoryCondition.Always,
                el.TryGetProperty("freePlay", out var fp) && fp.ValueKind == JsonValueKind.True,
                walk, Math.Max(walk, F(el, "runSpeed", 6f)), scare, Math.Max(scare, F(el, "scareSprint", 4.4f)),
                Math.Max(0.2f, F(el, "stamina", 2.8f)), Math.Max(0.3f, F(el, "reach", 0.9f)), Math.Max(0, I(el, "goal", 0)),
                Tx("counter", "Caught"), Tx("prompt", "Grab it"), Tx("caught", "Got one."), Tx("escaped", "Your bag's full. It gets away.")));
        }

        return new CritterCatalog(list);
    }

    private static string S(JsonElement e, string k, string fb = "") =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : fb;

    private static int I(JsonElement e, string k, int fb) =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : fb;

    private static float F(JsonElement e, string k, float fb) =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fb;
}
