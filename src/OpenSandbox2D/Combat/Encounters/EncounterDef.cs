using System.Text.Json;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.Combat.Encounters;

/// <summary>When a group of an encounter joins the fight.</summary>
public enum GroupStartKind
{
    /// <summary>As soon as the encounter starts.</summary>
    Begin,
    /// <summary>When another group is cleared (all dead).</summary>
    After,
    /// <summary>When the player comes within a radius of a tile.</summary>
    Near,
    /// <summary>When a story condition holds (a flag set by a spot or device).</summary>
    When
}

/// <summary>One fighter. <c>hold</c> fighters keep their post and shoot from it until the player is close or they
/// are hit; the rest advance and strafe. Positions are tiles. <c>facing</c> is how they stand when they spawn.
/// <c>id</c> (optional) makes the fighter's NPC id exactly that, so cutscenes can stage them (Vivian at the bar).</summary>
public sealed record EncounterMember(
    float X,
    float Y,
    string Sprite,
    string NameEn,
    string Weapon,
    int Hp,
    float Speed,
    float FireInterval,
    bool Hold,
    float AggroTiles,
    float Range,
    string? Facing = null,
    string? Id = null);

/// <summary>
/// One wave of an encounter. With <see cref="CalmUntil"/> its fighters stand quietly at their posts (no aiming, no
/// shooting, and allies leave them alone) until that condition holds or the player hits one of them: the gym
/// regulars on their machines before anyone starts anything.
/// </summary>
public sealed record EncounterGroup(
    string Id,
    GroupStartKind Start,
    string? AfterGroup,
    (float X, float Y, float R)? Near,
    StoryCondition When,
    float Delay,
    float Stagger,
    (float X, float Y)? Checkpoint,
    string? ToastEn,
    string? BarkEn,
    IReadOnlyList<EncounterMember> Members,
    StoryCondition? CalmUntil = null,
    string? BarkBy = null);

/// <summary>
/// A friend who fights beside the player (Zhenya). Never dies: at low health they duck and recover.
/// <paramref name="JoinWhen"/>: joins only once this holds (default: when the fight starts). <paramref name="StandsIn"/>:
/// the real NPC this friend replaces. The friend appears where that person stands (unless <c>at</c> is given), the
/// person is hidden while the friend fights, and after a win the person is put back where the friend ended up.
/// </summary>
public sealed record EncounterAlly(
    string Id,
    string Sprite,
    string NameEn,
    string Weapon,
    float FireInterval,
    float X,
    float Y,
    IReadOnlyList<string> Barks,
    StoryCondition? JoinWhen = null,
    string? StandsIn = null,
    bool HasAt = true);

/// <summary>
/// The heist drill: mounted at a tile once <see cref="Start"/> holds, it bores for <see cref="Seconds"/> while it
/// heats; the player wets the bit (action key) to cool it. Too hot and the bit snaps, and the player taps the
/// action key a few times to thread a new one. <see cref="OnDone"/> runs when it is through.
/// </summary>
public sealed record EncounterDrill(
    float X,
    float Y,
    StoryCondition Start,
    float Seconds,
    float HeatPerSecond,
    float WetCool,
    float RefitTaps,
    IReadOnlyList<StoryEffect> OnDone);

/// <summary>A story fight. <paramref name="FreePlay"/>: also runs in a free-play save (<c>"freePlay": true</c>).</summary>
public sealed record EncounterDef(
    string Id,
    string Map,
    string TitleEn,
    StoryCondition When,
    StoryCondition? EndWhen,
    (float X, float Y) Respawn,
    IReadOnlyList<string> HideNpcs,
    IReadOnlyList<EncounterAlly> Allies,
    IReadOnlyList<EncounterGroup> Groups,
    EncounterDrill? Drill,
    IReadOnlyList<StoryEffect> OnClear,
    bool FreePlay = false)
{
    /// <summary>Set when the encounter is won (all groups down, or <see cref="EndWhen"/>).</summary>
    public string DoneFlag => $"encounter_{Id}_done";

    /// <summary>Set when one group is down (all its members dead): gates spots like the day-gate keypad.</summary>
    public string GroupClearFlag(string groupId) => $"encounter_{Id}_{groupId}_clear";

    /// <summary>Set when a calm group wakes up (see <see cref="EncounterGroup.CalmUntil"/>): hides "ask nicely" spots.</summary>
    public string GroupRousedFlag(string groupId) => $"encounter_{Id}_{groupId}_roused";

    public bool Hides(string npcId)
    {
        foreach (var h in HideNpcs)
        {
            if (h.EndsWith('*') ? npcId.StartsWith(h[..^1], StringComparison.OrdinalIgnoreCase)
                                : string.Equals(npcId, h, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}

public sealed class EncounterCatalog
{
    public static readonly EncounterCatalog Empty = new(Array.Empty<EncounterDef>());

    public EncounterCatalog(IEnumerable<EncounterDef> defs) => All = defs.ToArray();

    public IReadOnlyList<EncounterDef> All { get; }

    public EncounterDef? Find(string id) => All.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

    public static EncounterCatalog LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), Path.GetFileName(path)) : Empty;

    public static EncounterCatalog Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty("encounters", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs an 'encounters' array.");
        var list = new List<EncounterDef>();
        foreach (var el in arr.EnumerateArray())
            list.Add(ParseEncounter(el, source));
        var dup = list.GroupBy(e => e.Id, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (dup is not null)
            throw new InvalidDataException($"{source}: encounter '{dup.Key}' twice.");
        return new EncounterCatalog(list);
    }

    private static EncounterDef ParseEncounter(JsonElement el, string source)
    {
        var id = Str(el, "id") ?? throw new InvalidDataException($"{source}: encounter without id.");
        var ctx = $"{source}:{id}";
        var map = Str(el, "map") ?? throw new InvalidDataException($"{ctx}: needs a map.");
        var groups = new List<EncounterGroup>();
        if (el.TryGetProperty("groups", out var ga))
        {
            var gi = 0;
            foreach (var g in ga.EnumerateArray())
                groups.Add(ParseGroup(g, $"{ctx}.groups[{gi++}]"));
        }

        foreach (var g in groups)
        {
            if (g.Start == GroupStartKind.After && groups.All(o => o.Id != g.AfterGroup))
                throw new InvalidDataException($"{ctx}: group '{g.Id}' waits for unknown group '{g.AfterGroup}'.");
        }

        var dupMember = groups.SelectMany(g => g.Members).Where(m => m.Id is not null)
            .GroupBy(m => m.Id!, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (dupMember is not null)
            throw new InvalidDataException($"{ctx}: two fighters with id '{dupMember.Key}'.");

        var allies = new List<EncounterAlly>();
        if (el.TryGetProperty("allies", out var aa))
        {
            foreach (var a in aa.EnumerateArray())
            {
                var hasAt = a.TryGetProperty("at", out _);
                var at = Pair(a, "at", ctx) ?? (0f, 0f);
                allies.Add(new EncounterAlly(
                    Str(a, "id") ?? throw new InvalidDataException($"{ctx}: ally without id."),
                    Str(a, "sprite") ?? "npc_zhenya",
                    Str(a, "name") ?? "",
                    Str(a, "weapon") ?? "npc_pistol",
                    Float(a, "fire", 1.4f),
                    at.X, at.Y,
                    a.TryGetProperty("barks", out var b) ? b.EnumerateArray().Select(x => x.GetString() ?? "").ToArray() : Array.Empty<string>(),
                    a.TryGetProperty("joinWhen", out var jw) ? StoryCondition.Parse(jw, ctx + ".joinWhen") : null,
                    Str(a, "npc"),
                    hasAt));
            }
        }

        EncounterDrill? drill = null;
        if (el.TryGetProperty("drill", out var d))
        {
            var at = Pair(d, "at", ctx) ?? throw new InvalidDataException($"{ctx}: drill needs 'at'.");
            drill = new EncounterDrill(at.X, at.Y,
                d.TryGetProperty("start", out var ds) ? StoryCondition.Parse(ds, ctx + ".drill") : StoryCondition.Always,
                Float(d, "seconds", 60f), Float(d, "heatPerSecond", 0.09f), Float(d, "wetCool", 0.55f),
                Float(d, "refitTaps", 6f), StoryEffect.ParseList(d, "onDone", ctx + ".drill"));
        }

        return new EncounterDef(
            id, map,
            Str(el, "title") ?? id.ToUpperInvariant(),
            el.TryGetProperty("when", out var w) ? StoryCondition.Parse(w, ctx) : StoryCondition.Always,
            el.TryGetProperty("endWhen", out var ew) ? StoryCondition.Parse(ew, ctx) : null,
            Pair(el, "respawn", ctx) ?? (1f, 1f),
            el.TryGetProperty("hideNpcs", out var h) ? h.EnumerateArray().Select(x => x.GetString() ?? "").ToArray() : Array.Empty<string>(),
            allies, groups, drill,
            StoryEffect.ParseList(el, "onClear", ctx),
            el.TryGetProperty("freePlay", out var fp) && fp.ValueKind == JsonValueKind.True);
    }

    private static EncounterGroup ParseGroup(JsonElement g, string ctx)
    {
        var id = Str(g, "id") ?? throw new InvalidDataException($"{ctx}: group without id.");
        var kind = GroupStartKind.Begin;
        string? after = null;
        (float, float, float)? near = null;
        var when = StoryCondition.Always;
        if (g.TryGetProperty("after", out var a))
        {
            kind = GroupStartKind.After;
            after = a.GetString();
        }
        else if (g.TryGetProperty("near", out var n))
        {
            kind = GroupStartKind.Near;
            var v = n.EnumerateArray().Select(x => x.GetSingle()).ToArray();
            if (v.Length != 3)
                throw new InvalidDataException($"{ctx}: near is [x, y, radius].");
            near = (v[0], v[1], v[2]);
        }
        else if (g.TryGetProperty("when", out var wh))
        {
            kind = GroupStartKind.When;
            when = StoryCondition.Parse(wh, ctx);
        }

        var members = new List<EncounterMember>();
        var defaults = g.TryGetProperty("defaults", out var df) ? df : default;
        foreach (var m in g.GetProperty("members").EnumerateArray())
        {
            var at = Pair(m, "at", ctx) ?? throw new InvalidDataException($"{ctx}: member needs 'at'.");
            var count = (int)Float(m, "count", 1f);
            var memberId = Str(m, "id");
            if (memberId is not null && count > 1)
                throw new InvalidDataException($"{ctx}: member '{memberId}' has an id, so it cannot have a count.");
            for (var i = 0; i < Math.Max(1, count); i++)
            {
                members.Add(new EncounterMember(
                    at.X + i * 0.9f, at.Y,
                    Str(m, "sprite") ?? Str(defaults, "sprite") ?? "npc_thug",
                    Str(m, "name") ?? Str(defaults, "name") ?? "",
                    Str(m, "weapon") ?? Str(defaults, "weapon") ?? "npc_pistol",
                    (int)Float(m, "hp", Float(defaults, "hp", 90f)),
                    Float(m, "speed", Float(defaults, "speed", 48f)),
                    Float(m, "fire", Float(defaults, "fire", 1.3f)),
                    Bool(m, "hold") ?? Bool(defaults, "hold") ?? false,
                    Float(m, "aggro", Float(defaults, "aggro", 5f)),
                    Float(m, "range", Float(defaults, "range", 240f)),
                    Str(m, "facing") ?? Str(defaults, "facing"),
                    memberId));
            }
        }

        return new EncounterGroup(id, kind, after, near, when,
            Float(g, "delay", 0f), Float(g, "stagger", 0.35f),
            Pair(g, "checkpoint", ctx), Str(g, "toast"), Str(g, "bark"), members,
            g.TryGetProperty("calmUntil", out var cu) ? StoryCondition.Parse(cu, ctx + ".calmUntil") : null,
            Str(g, "barkBy"));
    }

    private static string? Str(JsonElement el, string key) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static float Float(JsonElement el, string key, float fallback) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fallback;

    private static bool? Bool(JsonElement el, string key) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;

    private static (float X, float Y)? Pair(JsonElement el, string key, string ctx)
    {
        if (!el.TryGetProperty(key, out var v))
            return null;
        var a = v.EnumerateArray().Select(x => x.GetSingle()).ToArray();
        if (a.Length != 2)
            throw new InvalidDataException($"{ctx}: '{key}' is [x, y].");
        return (a[0], a[1]);
    }
}
