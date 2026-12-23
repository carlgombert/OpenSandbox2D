using System.Text.Json;

namespace OpenSandbox2D.Story;

/// <summary>
/// A place in the world the player can use for the story: press the deed to the tractor's tyre,
/// search shelf six, open the safe. From content/story/spots.json.
/// <list type="bullet">
/// <item><c>show</c>: when the prompt appears at all (usually "the mission is at this step").</item>
/// <item><c>require</c> + <c>blocked</c>: the spot is there, but says no until this holds
/// ("Dusya is still at her kiosk."). This is how a lock stays in-world.</item>
/// <item><c>effects</c> run on use, <c>text</c> opens in the reading panel, then <c>cutscene</c> plays.
/// A spot fires once unless <c>repeat</c>.</item>
/// </list>
/// </summary>
public sealed class StorySpot
{
    public string Id { get; init; } = "";
    public string Map { get; init; } = "";
    /// <summary>Tile the player stands on or next to (within <see cref="Radius"/> tiles).</summary>
    public float X { get; init; }
    public float Y { get; init; }
    public float Radius { get; init; } = 1.5f;
    /// <summary>Prompt text after the key cap ("Search shelf six").</summary>
    public string PromptEn { get; init; } = "";
    public StoryCondition Show { get; init; } = StoryCondition.Always;
    /// <summary>Optional override for <see cref="Show"/> in free play (e.g. a job board that is always readable without main-story flags).</summary>
    public StoryCondition? FreePlayShow { get; init; }
    public StoryCondition Require { get; init; } = StoryCondition.Always;
    public string BlockedEn { get; init; } = "";
    /// <summary>What the player finds, shown in the reading panel after a successful use (optional).</summary>
    public string TextEn { get; init; } = "";
    public IReadOnlyList<StoryEffect> Effects { get; init; } = Array.Empty<StoryEffect>();
    public string? Cutscene { get; init; }
    public bool Repeat { get; init; }

    /// <summary>Also usable in free play (<c>"freePlay": true</c>).</summary>
    public bool FreePlay { get; init; }

    public string UsedFlag => $"spot_{Id}";

    public bool IsShown(IStoryState s) =>
        string.Equals(s.MapId, Map, StringComparison.OrdinalIgnoreCase) && (Repeat || !s.HasFlag(UsedFlag)) && Show.Evaluate(s);

    /// <summary>Player body centre, in tiles, is within <see cref="Radius"/> of the spot tile's centre.</summary>
    public bool InReach(float playerTileX, float playerTileY) =>
        MathF.Abs(playerTileX - (X + 0.5f)) <= Radius && MathF.Abs(playerTileY - (Y + 0.5f)) <= Radius;

    public static IReadOnlyList<StorySpot> ParseList(string json, string sourceName)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        if (!doc.RootElement.TryGetProperty("spots", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{sourceName}: needs a 'spots' array.");

        var list = new List<StorySpot>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            var ctx = $"{sourceName}.spots[{i++}]";
            var id = Str(el, "id") ?? throw new InvalidDataException($"{ctx}: missing 'id'.");
            if (!ids.Add(id))
                throw new InvalidDataException($"{ctx}: duplicate spot '{id}'.");
            ctx = $"{sourceName}:{id}";
            var require = el.TryGetProperty("require", out var r) ? StoryCondition.Parse(r, $"{ctx}.require") : StoryCondition.Always;
            var blocked = Str(el, "blocked") ?? "";
            if (el.TryGetProperty("require", out _) && blocked.Length == 0)
                throw new InvalidDataException($"{ctx}: a spot with 'require' needs 'blocked' text, so the refusal is in-world.");
            if (Str(el, "text") is { Length: > 0 } && Str(el, "cutscene") is not null)
                throw new InvalidDataException($"{ctx}: use 'text' or 'cutscene', not both (the cutscene would hide the text).");
            list.Add(new StorySpot
            {
                Id = id,
                Map = Str(el, "map") ?? throw new InvalidDataException($"{ctx}: missing 'map'."),
                X = Num(el, "x") ?? throw new InvalidDataException($"{ctx}: missing 'x'."),
                Y = Num(el, "y") ?? throw new InvalidDataException($"{ctx}: missing 'y'."),
                Radius = Num(el, "radius") ?? 1.5f,
                PromptEn = Str(el, "prompt") ?? throw new InvalidDataException($"{ctx}: missing 'prompt'."),
                Show = el.TryGetProperty("show", out var sh) ? StoryCondition.Parse(sh, $"{ctx}.show") : StoryCondition.Always,
                FreePlayShow = el.TryGetProperty("freePlayShow", out var fpsh) ? StoryCondition.Parse(fpsh, $"{ctx}.freePlayShow") : null,
                Require = require,
                BlockedEn = blocked,
                TextEn = Str(el, "text") ?? "",
                Effects = StoryEffect.ParseList(el, "effects", ctx),
                Cutscene = Str(el, "cutscene"),
                Repeat = el.TryGetProperty("repeat", out var rep) && rep.ValueKind == JsonValueKind.True,
                FreePlay = el.TryGetProperty("freePlay", out var fp) && fp.ValueKind == JsonValueKind.True
            });
        }

        return list;
    }

    private static string? Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static float? Num(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetSingle() : null;
}

/// <summary>
/// A door that stays shut until a condition holds (content/story/locks.json). Pressing it shows
/// <see cref="LockedEn"/>: what the player sees on the door, never "locked by the story".
/// </summary>
public sealed record DoorLock(string Map, int X, int Y, StoryCondition Open, string LockedEn)
{
    public static IReadOnlyList<DoorLock> ParseList(string json, string sourceName)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        if (!doc.RootElement.TryGetProperty("locks", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{sourceName}: needs a 'locks' array.");
        var list = new List<DoorLock>();
        var i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            var ctx = $"{sourceName}.locks[{i++}]";
            string Req(string n) => el.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String && p.GetString() is { Length: > 0 } v
                ? v
                : throw new InvalidDataException($"{ctx}: missing '{n}'.");
            int Int(string n) => el.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.Number
                ? p.GetInt32()
                : throw new InvalidDataException($"{ctx}: missing '{n}'.");
            if (!el.TryGetProperty("open", out var open))
                throw new InvalidDataException($"{ctx}: missing 'open' condition.");
            list.Add(new DoorLock(Req("map"), Int("x"), Int("y"), StoryCondition.Parse(open, $"{ctx}.open"), Req("locked")));
        }

        return list;
    }
}

/// <summary>The story's hold on the world: spots to use and doors that stay shut. Story mode only.</summary>
public sealed class StoryWorld
{
    public StoryWorld(IReadOnlyList<StorySpot> spots, IReadOnlyList<DoorLock> locks)
    {
        Spots = spots;
        Locks = locks;
    }

    public static StoryWorld Empty { get; } = new(Array.Empty<StorySpot>(), Array.Empty<DoorLock>());

    public IReadOnlyList<StorySpot> Spots { get; }
    public IReadOnlyList<DoorLock> Locks { get; }

    public static StoryWorld LoadFromDirectory(string storyDir)
    {
        // spots.json plus any spots_*.json (business jobs keep theirs in spots_business.json).
        var spots = new List<StorySpot>();
        var main = Path.Combine(storyDir, "spots.json");
        if (File.Exists(main))
            spots.AddRange(StorySpot.ParseList(File.ReadAllText(main), "spots.json"));
        if (Directory.Exists(storyDir))
        {
            foreach (var extra in Directory.EnumerateFiles(storyDir, "spots_*.json").OrderBy(p => p, StringComparer.Ordinal))
                spots.AddRange(StorySpot.ParseList(File.ReadAllText(extra), Path.GetFileName(extra)));
        }

        var locks = Path.Combine(storyDir, "locks.json");
        return new StoryWorld(
            spots,
            File.Exists(locks) ? DoorLock.ParseList(File.ReadAllText(locks), "locks.json") : Array.Empty<DoorLock>());
    }

    /// <summary>What a free-play save uses: the spots marked <c>"freePlay": true</c> (with any <c>freePlayShow</c> override applied), and no locked doors.</summary>
    public StoryWorld FreePlayOnly() => new(
        Spots.Where(s => s.FreePlay)
            .Select(s => s.FreePlayShow is null
                ? s
                : new StorySpot
                {
                    Id = s.Id,
                    Map = s.Map,
                    X = s.X,
                    Y = s.Y,
                    Radius = s.Radius,
                    PromptEn = s.PromptEn,
                    Show = s.FreePlayShow,
                    FreePlayShow = s.FreePlayShow,
                    Require = s.Require,
                    BlockedEn = s.BlockedEn,
                    TextEn = s.TextEn,
                    Effects = s.Effects,
                    Cutscene = s.Cutscene,
                    Repeat = s.Repeat,
                    FreePlay = s.FreePlay
                })
            .ToList(),
        Array.Empty<DoorLock>());

    /// <summary>Spots whose prompt shows on the player's map right now.</summary>
    public IEnumerable<StorySpot> Shown(IStoryState s) => Spots.Where(p => p.IsShown(s));

    /// <summary>Why this door will not open, or null when it opens.</summary>
    public string? LockedText(string map, int x, int y, IStoryState s)
    {
        foreach (var l in Locks)
        {
            if (l.X == x && l.Y == y && string.Equals(l.Map, map, StringComparison.OrdinalIgnoreCase) && !l.Open.Evaluate(s))
                return l.LockedEn;
        }

        return null;
    }

    /// <summary>
    /// Use a spot. Returns the refusal text when <see cref="StorySpot.Require"/> does not hold; otherwise applies
    /// the flag effects (and the used flag) to <paramref name="s"/> and returns null, with the rest
    /// (items, cutscene, toasts) in <paramref name="hostEffects"/> for the game to carry out.
    /// </summary>
    public static string? Use(StorySpot spot, IStoryState s, out IReadOnlyList<StoryEffect> hostEffects)
    {
        hostEffects = Array.Empty<StoryEffect>();
        if (!spot.Require.Evaluate(s))
            return spot.BlockedEn;

        var host = new List<StoryEffect>();
        foreach (var e in spot.Effects)
        {
            switch (e)
            {
                case SetFlagEffect set:
                    s.SetFlag(set.Flag);
                    break;
                case ClearFlagEffect clear:
                    s.ClearFlag(clear.Flag);
                    break;
                case AddStatEffect stat:
                    s.AddStat(stat.StatId, stat.Delta);
                    break;
                default:
                    host.Add(e);
                    break;
            }
        }

        if (!spot.Repeat)
            s.SetFlag(spot.UsedFlag);
        if (spot.Cutscene is { } cut)
            host.Add(new CutsceneEffect(cut));
        hostEffects = host;
        return null;
    }
}
