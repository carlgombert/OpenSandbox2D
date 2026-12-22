using System.Text.Json;

namespace OpenSandbox2D.Throwing;

/// <summary>
/// Every throwable kind (content/data/throwables.json) and the world tuning. Looks a thing up by what it is:
/// a prop id, an item id, the critter, a body. Anything not listed here cannot be lifted. Pure.
/// </summary>
public sealed class ThrowableCatalog
{
    public static readonly ThrowableCatalog Empty = new(Array.Empty<ThrowableDef>(), new ThrowTuning());

    private readonly Dictionary<string, ThrowableDef> _byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ThrowableDef> _byProp = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ThrowableDef> _byItem = new(StringComparer.OrdinalIgnoreCase);

    public ThrowableCatalog(IReadOnlyList<ThrowableDef> defs, ThrowTuning tuning)
    {
        All = defs;
        Tuning = tuning;
        foreach (var d in defs)
        {
            _byId[d.Id] = d;
            foreach (var p in d.Props)
                _byProp[p] = d;
            foreach (var i in d.Items)
                _byItem[i] = d;
            if (d.Critter)
                Critter ??= d;
            if (d.Body)
                Body ??= d;
            if (d.ItemFallback)
                ItemFallback ??= d;
        }
    }

    public IReadOnlyList<ThrowableDef> All { get; }
    public ThrowTuning Tuning { get; }
    public ThrowableDef? Critter { get; }
    public ThrowableDef? Body { get; }
    public ThrowableDef? ItemFallback { get; }

    public ThrowableDef? ById(string id) => _byId.GetValueOrDefault(id);

    /// <summary>The kind a map prop is, or null when it stays put.</summary>
    public ThrowableDef? ForProp(string propId) => _byProp.GetValueOrDefault(propId);

    /// <summary>The kind an item is: its own entry, else the fallback for loose items.</summary>
    public ThrowableDef? ForItem(string itemId) => _byItem.GetValueOrDefault(itemId) ?? ItemFallback;

    /// <summary>An item id that has its own entry (not just the fallback).</summary>
    public bool NamesItem(string itemId) => _byItem.ContainsKey(itemId);

    public static ThrowableCatalog LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), Path.GetFileName(path)) : Empty;

    public static ThrowableCatalog Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip
        });
        var root = doc.RootElement;
        if (!root.TryGetProperty("kinds", out var kinds) || kinds.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'kinds' array.");

        var tuning = root.TryGetProperty("tuning", out var t) && t.ValueKind == JsonValueKind.Object
            ? ParseTuning(t)
            : new ThrowTuning();

        var list = new List<ThrowableDef>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var i = 0;
        foreach (var el in kinds.EnumerateArray())
        {
            var ctx = $"{source}[{i++}]";
            var id = S(el, "id");
            if (id.Length == 0)
                throw new InvalidDataException($"{ctx}: needs an 'id'.");
            if (!seen.Add(id))
                throw new InvalidDataException($"{ctx}: duplicate id '{id}'.");
            var weight = F(el, "weight", 1f);
            if (weight <= 0f)
                throw new InvalidDataException($"{ctx}: 'weight' must be > 0 kg.");

            var sfx = el.TryGetProperty("sfx", out var s) && s.ValueKind == JsonValueKind.Object ? s : default;
            string Sfx(string k) => sfx.ValueKind == JsonValueKind.Object ? S(sfx, k) : "";

            list.Add(new ThrowableDef
            {
                Id = id,
                Props = Strings(el, "props"),
                Items = Strings(el, "items"),
                Critter = B(el, "critter"),
                Body = B(el, "body"),
                ItemFallback = B(el, "itemFallback"),
                Weight = weight,
                Damage = Math.Max(0, I(el, "damage", 4)),
                Knockback = Math.Max(0f, F(el, "knockback", 60f)),
                Knockdown = Math.Max(0f, F(el, "knockdown", 0f)),
                Breaks = B(el, "breaks"),
                BreakSpeed = Math.Max(0f, F(el, "breakSpeed", 120f)),
                Bounce = Math.Clamp(F(el, "bounce", 0.3f), 0f, 0.9f),
                Debris = Strings(el, "debris"),
                DebrisCount = Math.Max(0, I(el, "debrisCount", 10)),
                Pieces = Math.Max(0, I(el, "pieces", 0)),
                Drops = Drops(el, ctx),
                Sprite = S(el, "sprite"),
                LiftSfx = Sfx("lift"),
                ThrowSfx = Sfx("throw"),
                HitSfx = Sfx("hit"),
                LandSfx = Sfx("land"),
                BreakSfx = Sfx("break")
            });
        }

        return new ThrowableCatalog(list, tuning);
    }

    private static ThrowTuning ParseTuning(JsonElement t)
    {
        var d = new ThrowTuning();
        return new ThrowTuning
        {
            Gravity = F(t, "gravity", d.Gravity),
            Reach = F(t, "reach", d.Reach),
            HoldHeight = F(t, "holdHeight", d.HoldHeight),
            MaxRange = F(t, "maxRange", d.MaxRange),
            MinRange = F(t, "minRange", d.MinRange),
            RangeFalloff = Math.Max(0.1f, F(t, "rangeFalloff", d.RangeFalloff)),
            ThrowSpeed = F(t, "throwSpeed", d.ThrowSpeed),
            SpeedFalloff = Math.Max(0.1f, F(t, "speedFalloff", d.SpeedFalloff)),
            MinSpeed = F(t, "minSpeed", d.MinSpeed),
            MinFlight = Math.Max(0.05f, F(t, "minFlight", d.MinFlight)),
            TargetHeight = F(t, "targetHeight", d.TargetHeight),
            DamageRefSpeed = Math.Max(1f, F(t, "damageRefSpeed", d.DamageRefSpeed)),
            GroundImpactScale = F(t, "groundImpactScale", d.GroundImpactScale),
            BounceMinSpeed = F(t, "bounceMinSpeed", d.BounceMinSpeed),
            Friction = F(t, "friction", d.Friction),
            SettleSpeed = F(t, "settleSpeed", d.SettleSpeed),
            HitDamping = Math.Clamp(F(t, "hitDamping", d.HitDamping), 0f, 1f)
        };
    }

    private static IReadOnlyList<ThrowDrop> Drops(JsonElement el, string ctx)
    {
        if (!el.TryGetProperty("drops", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return Array.Empty<ThrowDrop>();
        var list = new List<ThrowDrop>();
        foreach (var d in arr.EnumerateArray())
        {
            var item = S(d, "item");
            if (item.Length == 0)
                throw new InvalidDataException($"{ctx}.drops: each drop needs an 'item'.");
            list.Add(new ThrowDrop(item, Math.Clamp(F(d, "chance", 1f), 0f, 1f), Math.Max(1, I(d, "count", 1))));
        }

        return list;
    }

    private static IReadOnlyList<string> Strings(JsonElement e, string k) =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToArray()
            : Array.Empty<string>();

    private static string S(JsonElement e, string k, string fb = "") =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : fb;

    private static bool B(JsonElement e, string k) =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;

    private static int I(JsonElement e, string k, int fb) =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : fb;

    private static float F(JsonElement e, string k, float fb) =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fb;
}
