using System.Text.Json;

namespace FreeTown.Story;

/// <summary>
/// A sentry's sweep: stands at a tile (or wherever <see cref="Npc"/> is), looks along an angle that swings between
/// <see cref="FromDeg"/> and <see cref="ToDeg"/> (0 = east, 90 = south) with a pause at each end.
/// </summary>
public sealed record CasingSentry(string? Npc, float X, float Y, float FromDeg, float ToDeg, float Period, float RangeTiles, float FovDeg)
{
    /// <summary>Looking angle in radians at time <paramref name="t"/>: ease across, hold a third of the period at each end.</summary>
    public float AngleAt(float t)
    {
        var p = Period <= 0f ? 1f : Period;
        var u = (t % (2f * p) + 2f * p) % (2f * p) / p;          // 0..2
        var leg = u < 1f ? u : 2f - u;                            // 0..1..0
        var k = Math.Clamp((leg - 0.17f) / 0.66f, 0f, 1f);
        k = k * k * (3f - 2f * k);
        var deg = FromDeg + (ToDeg - FromDeg) * k;
        return deg * MathF.PI / 180f;
    }

    /// <summary>Is the point (tiles) inside the cone when the sentry stands at (sx, sy) at time t?</summary>
    public bool Sees(float sx, float sy, float px, float py, float t)
    {
        var dx = px - sx;
        var dy = py - sy;
        var d2 = dx * dx + dy * dy;
        if (d2 > RangeTiles * RangeTiles || d2 < 0.0001f)
            return d2 < 0.0001f;
        var a = AngleAt(t);
        var diff = MathF.Atan2(dy, dx) - a;
        while (diff > MathF.PI) diff -= MathF.Tau;
        while (diff < -MathF.PI) diff += MathF.Tau;
        return MathF.Abs(diff) <= FovDeg * MathF.PI / 360f;
    }
}

/// <summary>Somewhere to stand and take notes: E to start, then keep still for <see cref="Seconds"/>.</summary>
public sealed record CasingNote(string Id, float X, float Y, float Radius, float Seconds, string LabelEn, string Flag, string DoneEn);

/// <summary>
/// Casing a place (content/data/casing.json): sentries sweep cones over the floor; notes are taken by standing
/// still at a spot. Lingering in a cone raises suspicion a little, staring at things inside one raises it fast.
/// Full suspicion runs <see cref="OnCaught"/> (security walks you out); every note taken runs <see cref="OnDone"/>.
/// </summary>
public sealed record CasingDef(
    string Id,
    string Map,
    string TitleEn,
    StoryCondition When,
    IReadOnlyList<CasingSentry> Sentries,
    IReadOnlyList<CasingNote> Notes,
    float LingerPerSecond,
    float StarePerSecond,
    float DecayPerSecond,
    IReadOnlyList<StoryEffect> OnCaught,
    IReadOnlyList<StoryEffect> OnDone);

public sealed class CasingCatalog
{
    private readonly CasingDef[] _defs;
    public static readonly CasingCatalog Empty = new(Array.Empty<CasingDef>());
    public CasingCatalog(IEnumerable<CasingDef> defs) => _defs = defs.ToArray();
    public IReadOnlyList<CasingDef> All => _defs;

    public CasingDef? ActiveFor(string mapId, IStoryState s) =>
        _defs.FirstOrDefault(d => string.Equals(d.Map, mapId, StringComparison.OrdinalIgnoreCase) && d.When.Evaluate(s));

    public static CasingCatalog LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), Path.GetFileName(path)) : Empty;

    public static CasingCatalog Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty("casing", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'casing' array.");
        var list = new List<CasingDef>();
        var i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            var ctx = $"{source}[{i++}]";
            string S(JsonElement e, string k, string fb = "") => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : fb;
            float F(JsonElement e, string k, float fb) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fb;
            IReadOnlyList<StoryEffect> Effects(string k) => el.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Array
                ? v.EnumerateArray().Select((x, j) => StoryEffect.Parse(x, $"{ctx}.{k}[{j}]")).ToArray()
                : Array.Empty<StoryEffect>();
            var sentries = new List<CasingSentry>();
            if (el.TryGetProperty("sentries", out var sa))
            {
                foreach (var s in sa.EnumerateArray())
                {
                    var sweep = s.TryGetProperty("sweep", out var sw) && sw.ValueKind == JsonValueKind.Array
                        ? sw.EnumerateArray().Select(v => v.GetSingle()).ToArray()
                        : new[] { 90f, 90f };
                    sentries.Add(new CasingSentry(s.TryGetProperty("npc", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null,
                        F(s, "x", 0), F(s, "y", 0), sweep[0], sweep.Length > 1 ? sweep[1] : sweep[0],
                        F(s, "period", 3f), F(s, "range", 6f), F(s, "fov", 60f)));
                }
            }

            var notes = new List<CasingNote>();
            if (el.TryGetProperty("notes", out var na))
            {
                foreach (var n in na.EnumerateArray())
                {
                    var id = S(n, "id");
                    notes.Add(new CasingNote(id, F(n, "x", 0), F(n, "y", 0), F(n, "radius", 1.4f), F(n, "seconds", 2.5f),
                        S(n, "label", "Take notes"), S(n, "flag", $"cased_{id}"), S(n, "done")));
                }
            }

            var when = el.TryGetProperty("when", out var w) ? StoryCondition.Parse(w, ctx) : StoryCondition.Always;
            list.Add(new CasingDef(S(el, "id"), S(el, "map"), S(el, "title", "Casing"), when, sentries, notes,
                F(el, "linger", 0.12f), F(el, "stare", 0.85f), F(el, "decay", 0.3f), Effects("onCaught"), Effects("onDone")));
        }

        return new CasingCatalog(list);
    }
}

public enum CasingEvent { None, NoteStarted, NoteTaken, NoteBroken, Caught, Done }

/// <summary>One casing in progress: the clock, suspicion, which note is being taken.</summary>
public sealed class CasingRun
{
    public CasingRun(CasingDef def) => Def = def;

    public CasingDef Def { get; }
    public float Clock { get; private set; }
    public float Suspicion01 { get; private set; }
    public CasingNote? Noting { get; private set; }
    public float NoteProgress01 { get; private set; }
    public bool Seen { get; private set; }
    public bool Finished { get; private set; }

    /// <summary>
    /// Advance. <paramref name="sentryAt"/> gives where each sentry stands now (tiles); <paramref name="hasNote"/>
    /// says whether a note's flag is already set; <paramref name="moved"/> is whether the player moved this frame.
    /// </summary>
    public CasingEvent Update(float dt, float px, float py, bool moved, Func<CasingSentry, (float X, float Y)> sentryAt,
        Func<CasingNote, bool> hasNote, Func<float, float, float, float, bool>? lineOfSight = null)
    {
        if (Finished)
            return CasingEvent.None;
        Clock += dt;
        Seen = false;
        foreach (var s in Def.Sentries)
        {
            var (sx, sy) = sentryAt(s);
            if (s.Sees(sx, sy, px, py, Clock) && (lineOfSight is null || lineOfSight(sx, sy, px, py)))
            {
                Seen = true;
                break;
            }
        }

        var ev = CasingEvent.None;
        if (Noting is { } note)
        {
            var dx = px - note.X;
            var dy = py - note.Y;
            if (moved && dx * dx + dy * dy > note.Radius * note.Radius)
            {
                Noting = null;
                NoteProgress01 = 0f;
                ev = CasingEvent.NoteBroken;
            }
            else
            {
                NoteProgress01 += dt / MathF.Max(0.1f, note.Seconds);
                if (NoteProgress01 >= 1f)
                {
                    Noting = null;
                    NoteProgress01 = 0f;
                    ev = CasingEvent.NoteTaken;
                }
            }
        }

        var rise = Seen ? (Noting is not null ? Def.StarePerSecond : Def.LingerPerSecond) : -Def.DecayPerSecond;
        Suspicion01 = Math.Clamp(Suspicion01 + rise * dt, 0f, 1f);
        if (Suspicion01 >= 1f)
        {
            Noting = null;
            NoteProgress01 = 0f;
            Suspicion01 = 0f;
            return CasingEvent.Caught;
        }

        if (ev == CasingEvent.NoteTaken && Def.Notes.All(n => hasNote(n) || ReferenceEquals(n, _lastStarted)))
        {
            Finished = true;
            return CasingEvent.Done;
        }

        return ev;
    }

    private CasingNote? _lastStarted;

    /// <summary>The note being started, for the caller to set its flag when <see cref="CasingEvent.NoteTaken"/> comes back.</summary>
    public CasingNote? LastStarted => _lastStarted;

    /// <summary>Start taking the nearest open note within reach (E). False if none is in reach.</summary>
    public bool TryStartNote(float px, float py, Func<CasingNote, bool> hasNote)
    {
        if (Noting is not null || Finished)
            return false;
        var best = NoteInReach(px, py, hasNote);
        if (best is null)
            return false;
        Noting = best;
        _lastStarted = best;
        NoteProgress01 = 0f;
        return true;
    }

    public CasingNote? NoteInReach(float px, float py, Func<CasingNote, bool> hasNote) =>
        Def.Notes.Where(n => !hasNote(n))
            .Select(n => (n, d: (px - n.X) * (px - n.X) + (py - n.Y) * (py - n.Y)))
            .Where(t => t.d <= t.n.Radius * t.n.Radius)
            .OrderBy(t => t.d)
            .Select(t => t.n)
            .FirstOrDefault();
}
