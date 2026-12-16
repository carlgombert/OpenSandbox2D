using System.Text.Json;

namespace OpenSandbox2D.Story;

/// <summary>One of the people leading a <see cref="WalkDef"/>: a stand-in for the real NPC, wearing their sprite.</summary>
public sealed record WalkerDef(string Npc, string Sprite, string Name);

/// <summary>A line someone in the group says. <see cref="After"/>: a reply, said that many seconds after the line before it.</summary>
public sealed record WalkBark(string Npc, string Text, float? After = null);

/// <summary>
/// A lead walk (content/story/walks.json): while <see cref="When"/> holds on <see cref="Map"/>, the walkers set off
/// from <see cref="Start"/> and follow <see cref="Route"/> in single file. They stop and wait when the player is more
/// than <see cref="WaitDistance"/> tiles behind the last of them, and go on when the player is back within
/// <see cref="ResumeDistance"/>. At the end of the route they stand and wait, saying <see cref="ArriveBarks"/>.
/// </summary>
public sealed record WalkDef(
    string Id,
    string Map,
    StoryCondition When,
    bool FreePlay,
    IReadOnlyList<WalkerDef> Walkers,
    (int X, int Y) Start,
    IReadOnlyList<(int X, int Y)> Route,
    float WaitDistance,
    float ResumeDistance,
    float BarkEvery,
    IReadOnlyList<WalkBark> WalkBarks,
    IReadOnlyList<WalkBark> WaitBarks,
    IReadOnlyList<WalkBark> ArriveBarks);

public sealed class StoryWalks
{
    public static readonly StoryWalks Empty = new(Array.Empty<WalkDef>());

    public StoryWalks(IEnumerable<WalkDef> walks) => All = walks.ToArray();

    public IReadOnlyList<WalkDef> All { get; }

    /// <summary>The walk that should be on <paramref name="mapId"/> now, or null.</summary>
    public WalkDef? ActiveFor(string mapId, IStoryState state, bool story)
    {
        foreach (var w in All)
        {
            if (string.Equals(w.Map, mapId, StringComparison.OrdinalIgnoreCase) && (story || w.FreePlay) && w.When.Evaluate(state))
                return w;
        }

        return null;
    }

    public static StoryWalks LoadFromFile(string path, Func<string, (string Sprite, string Name)?> npcLook) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), Path.GetFileName(path), npcLook) : Empty;

    /// <param name="npcLook">The sprite and name of a cast NPC, so a walker can be written as just its id.</param>
    public static StoryWalks Parse(string json, string source, Func<string, (string Sprite, string Name)?> npcLook)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty("walks", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'walks' array.");
        var list = new List<WalkDef>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            var ctx = $"{source}[{i++}]";
            string Need(JsonElement e, string key, string c) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
                ? v.GetString()!
                : throw new InvalidDataException($"{c}: needs '{key}'.");
            float Num(string key, float fallback) => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fallback;

            var id = Need(el, "id", ctx);
            if (!ids.Add(id))
                throw new InvalidDataException($"{ctx}: duplicate walk '{id}'.");
            ctx = $"{source}:{id}";

            var walkers = new List<WalkerDef>();
            if (!el.TryGetProperty("walkers", out var wa) || wa.ValueKind != JsonValueKind.Array || wa.GetArrayLength() == 0)
                throw new InvalidDataException($"{ctx}: needs a 'walkers' array.");
            foreach (var w in wa.EnumerateArray())
            {
                var npc = w.ValueKind == JsonValueKind.String ? w.GetString()! : Need(w, "npc", ctx);
                var look = npcLook(npc);
                string? Opt(string key) => w.ValueKind == JsonValueKind.Object && w.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                var sprite = Opt("sprite") ?? look?.Sprite ?? throw new InvalidDataException($"{ctx}: walker '{npc}' is not in npcs.json and has no sprite.");
                walkers.Add(new WalkerDef(npc, sprite, Opt("name") ?? look?.Name ?? npc));
            }

            var start = Point(el, "start", ctx);
            if (!el.TryGetProperty("route", out var ra) || ra.ValueKind != JsonValueKind.Array || ra.GetArrayLength() == 0)
                throw new InvalidDataException($"{ctx}: needs a 'route' of [x, y] points.");
            var route = ra.EnumerateArray().Select((p, k) => PointOf(p, $"{ctx}.route[{k}]")).ToList();

            var wait = Num("waitDistance", 8f);
            var resume = Num("resumeDistance", Math.Max(2f, wait - 3f));
            if (resume >= wait)
                throw new InvalidDataException($"{ctx}: resumeDistance must be below waitDistance.");

            List<WalkBark> Barks(string key)
            {
                var barks = new List<WalkBark>();
                if (!el.TryGetProperty(key, out var b))
                    return barks;
                foreach (var x in b.EnumerateArray())
                {
                    var npc = Need(x, "npc", $"{ctx}.{key}");
                    if (!walkers.Any(w => string.Equals(w.Npc, npc, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidDataException($"{ctx}.{key}: '{npc}' is not one of the walkers.");
                    float? after = x.TryGetProperty("after", out var af) && af.ValueKind == JsonValueKind.Number ? af.GetSingle() : null;
                    barks.Add(new WalkBark(npc, Need(x, "text", $"{ctx}.{key}"), after));
                }

                return barks;
            }

            var when = el.TryGetProperty("when", out var we) ? StoryCondition.Parse(we, $"{ctx}.when") : StoryCondition.Always;
            var freePlay = el.TryGetProperty("freePlay", out var fp) && fp.ValueKind == JsonValueKind.True;
            list.Add(new WalkDef(id, Need(el, "map", ctx), when, freePlay, walkers, start, route, wait, resume,
                Num("barkEvery", 9f), Barks("walkBarks"), Barks("waitBarks"), Barks("arriveBarks")));
        }

        return new StoryWalks(list);
    }

    private static (int X, int Y) Point(JsonElement el, string key, string ctx) =>
        el.TryGetProperty(key, out var p) ? PointOf(p, $"{ctx}.{key}") : throw new InvalidDataException($"{ctx}: needs '{key}' [x, y].");

    private static (int X, int Y) PointOf(JsonElement p, string ctx)
    {
        if (p.ValueKind != JsonValueKind.Array || p.GetArrayLength() != 2)
            throw new InvalidDataException($"{ctx}: a point is [x, y].");
        return (p[0].GetInt32(), p[1].GetInt32());
    }
}

/// <summary>What the group is doing.</summary>
public enum WalkPhase
{
    Leading,
    Waiting,
    Arrived
}

/// <summary>
/// The pacing of a lead walk. Pure: fed the player's distance behind the group and whether the leader has
/// reached the end, it says whether to walk, and which line (if any) to say now. Lines rotate; nobody repeats
/// themselves until the rest of the list has been said.
/// </summary>
public sealed class WalkPacer
{
    private readonly WalkDef _def;
    private float _barkTimer;
    private int _walkBark;
    private int _waitBark;
    private int _arriveBark;

    public WalkPacer(WalkDef def)
    {
        _def = def;
        _barkTimer = 2.5f;
    }

    public WalkPhase Phase { get; private set; } = WalkPhase.Leading;

    /// <summary>One frame. <paramref name="behind"/>: tiles from the player to the last walker.</summary>
    public WalkBark? Update(float behind, bool leaderAtEnd, float dt)
    {
        var before = Phase;
        if (leaderAtEnd)
            Phase = WalkPhase.Arrived;
        else if (Phase == WalkPhase.Arrived || (Phase == WalkPhase.Leading && behind > _def.WaitDistance))
            Phase = WalkPhase.Waiting;
        else if (Phase == WalkPhase.Waiting && behind <= _def.ResumeDistance)
            Phase = WalkPhase.Leading;

        _barkTimer -= dt;
        if (Phase != before)
        {
            // a new state speaks up straight away (stopping to wait, arriving), a resume quietly
            _barkTimer = Phase == WalkPhase.Leading ? Math.Max(_barkTimer, 3f) : 0.6f;
            return null;
        }

        if (_barkTimer > 0f)
            return null;
        var (list, idx) = Phase switch
        {
            WalkPhase.Waiting => (_def.WaitBarks, _waitBark++),
            WalkPhase.Arrived => (_def.ArriveBarks, _arriveBark++),
            _ => (_def.WalkBarks, _walkBark++)
        };
        _barkTimer = Phase == WalkPhase.Waiting ? Math.Max(4f, _def.BarkEvery * 0.6f) : _def.BarkEvery;
        if (list.Count == 0)
            return null;
        // a reply comes straight after the line it answers
        if (list[(idx + 1) % list.Count].After is { } reply)
            _barkTimer = reply;
        return list[idx % list.Count];
    }
}
