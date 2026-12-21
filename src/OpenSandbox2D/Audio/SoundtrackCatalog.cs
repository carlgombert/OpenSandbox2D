using System.Text.Json;

namespace OpenSandbox2D.Audio;

/// <summary>A random duration between <see cref="Min"/> and <see cref="Max"/> seconds.</summary>
public readonly record struct SecondsRange(float Min, float Max)
{
    public float Pick(Random rng) => Max <= Min ? Min : Min + (float)rng.NextDouble() * (Max - Min);
}

/// <summary>
/// One soundtrack piece (content/data/soundtrack.json): when it may start (seasons, dayparts, situations; an
/// empty list means any) and how loud it plays. <see cref="File"/> is relative to content/.
/// </summary>
public sealed record SoundtrackTrack(
    string Id,
    string File,
    IReadOnlyList<string> Seasons,
    IReadOnlyList<string> Times,
    IReadOnlyList<string> Situations,
    float Volume)
{
    public bool AllowsSeason(string season) => Seasons.Count == 0 || Seasons.Contains(season, StringComparer.OrdinalIgnoreCase);
    public bool AllowsTime(string daypart) => Times.Count == 0 || Times.Contains(daypart, StringComparer.OrdinalIgnoreCase);
    public bool AllowsSituation(string situation) => Situations.Count == 0 || Situations.Contains(situation, StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// How the soundtrack behaves in one situation. <see cref="Volume"/> 0 means the score stops there (the venue has
/// its own music, or a fight is on); <see cref="ResumeGapSeconds"/> is the quiet after leaving it.
/// </summary>
public sealed record SoundtrackSituationRule(string Id, float Volume, float? FadeOutSeconds, SecondsRange? ResumeGapSeconds)
{
    public bool Audible => Volume > 0f;
}

public readonly record struct SoundtrackDaypart(string Id, float From, float To)
{
    public bool Contains(float hour) => From <= To ? hour >= From && hour < To : hour >= From || hour < To;
}

/// <summary>How far each kind of interruption pulls the score down, and how fast.</summary>
public readonly record struct SoundtrackDuck(float Dialogue, float Cutscene, float Paused, float Seconds);

/// <summary>
/// The soundtrack rules from content/data/soundtrack.json. Pure C#: tracks, dayparts, gaps, fades, ducking,
/// per-situation behaviour and the map/cutscene to situation table.
/// </summary>
public sealed class SoundtrackCatalog
{
    public const string Outdoors = "outdoors";
    public const string Interior = "interior";

    private readonly Dictionary<string, SoundtrackSituationRule> _situations;

    public SoundtrackCatalog(
        IReadOnlyList<SoundtrackTrack> tracks,
        IReadOnlyList<SoundtrackDaypart> dayparts,
        IReadOnlyDictionary<string, SoundtrackSituationRule> situations,
        IReadOnlyDictionary<string, string> maps,
        IReadOnlyDictionary<string, string> cutscenes,
        SecondsRange gap,
        SecondsRange firstGap,
        SecondsRange interruptGap,
        float fadeInSeconds,
        float fadeOutSeconds,
        SoundtrackDuck duck,
        int dangerWantedStars,
        float dangerHoldSeconds,
        int fallbackDaysPerSeason)
    {
        Tracks = tracks;
        Dayparts = dayparts;
        _situations = new Dictionary<string, SoundtrackSituationRule>(situations, StringComparer.OrdinalIgnoreCase);
        Maps = maps;
        Cutscenes = cutscenes;
        Gap = gap;
        FirstGap = firstGap;
        InterruptGap = interruptGap;
        FadeInSeconds = Math.Max(0.05f, fadeInSeconds);
        FadeOutSeconds = Math.Max(0.05f, fadeOutSeconds);
        Duck = duck;
        DangerWantedStars = dangerWantedStars;
        DangerHoldSeconds = dangerHoldSeconds;
        FallbackDaysPerSeason = Math.Max(1, fallbackDaysPerSeason);
    }

    public static readonly SoundtrackCatalog Empty = Parse("""{ "tracks": [] }""", "empty");

    public IReadOnlyList<SoundtrackTrack> Tracks { get; }
    public IReadOnlyList<SoundtrackDaypart> Dayparts { get; }
    public IReadOnlyDictionary<string, string> Maps { get; }
    public IReadOnlyDictionary<string, string> Cutscenes { get; }
    public SecondsRange Gap { get; }
    public SecondsRange FirstGap { get; }
    public SecondsRange InterruptGap { get; }
    public float FadeInSeconds { get; }
    public float FadeOutSeconds { get; }
    public SoundtrackDuck Duck { get; }
    public int DangerWantedStars { get; }
    public float DangerHoldSeconds { get; }
    public int FallbackDaysPerSeason { get; }

    /// <summary>The rule for <paramref name="situation"/>; an unknown one plays at full volume.</summary>
    public SoundtrackSituationRule Situation(string situation) =>
        _situations.TryGetValue(situation, out var r) ? r : new SoundtrackSituationRule(situation, 1f, null, null);

    /// <summary>The daypart id that holds <paramref name="hour"/>, or "" when none does.</summary>
    public string DaypartAt(float hour)
    {
        foreach (var d in Dayparts)
        {
            if (d.Contains(hour))
                return d.Id;
        }

        return "";
    }

    /// <summary>
    /// The file actually played for <paramref name="file"/> (relative to content/): a .wav plays as is; anything
    /// else (an .mp3) plays from its 16-bit WAV in the .cache folder beside it, made at build time.
    /// </summary>
    public static string PlayableFile(string file)
    {
        if (file.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            return file;
        var dir = Path.GetDirectoryName(file) ?? "";
        return Path.Combine(dir, ".cache", Path.GetFileNameWithoutExtension(file) + ".wav");
    }

    public static SoundtrackCatalog LoadFromFile(string path) =>
        System.IO.File.Exists(path) ? Parse(System.IO.File.ReadAllText(path), Path.GetFileName(path)) : Empty;

    public static SoundtrackCatalog Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        var root = doc.RootElement;

        var dayparts = new List<SoundtrackDaypart>();
        if (root.TryGetProperty("dayparts", out var dps))
        {
            foreach (var d in dps.EnumerateArray())
            {
                var id = Str(d, "id", $"{source}.dayparts") ?? throw new InvalidDataException($"{source}.dayparts: needs 'id'.");
                dayparts.Add(new SoundtrackDaypart(id, Num(d, "from", 0f), Num(d, "to", 24f)));
            }
        }

        var situations = new Dictionary<string, SoundtrackSituationRule>(StringComparer.OrdinalIgnoreCase);
        if (root.TryGetProperty("situations", out var sits))
        {
            foreach (var s in sits.EnumerateObject())
            {
                if (s.Name.StartsWith("//", StringComparison.Ordinal))
                    continue;
                var ctx = $"{source}.situations.{s.Name}";
                var volume = Num(s.Value, "volume", 1f);
                if (volume is < 0f or > 1f)
                    throw new InvalidDataException($"{ctx}: volume must be 0–1.");
                float? fadeOut = s.Value.TryGetProperty("fadeOutSeconds", out var fo) ? fo.GetSingle() : null;
                situations[s.Name] = new SoundtrackSituationRule(s.Name, volume, fadeOut, Range(s.Value, "resumeGapSeconds", ctx));
            }
        }

        var tracks = new List<SoundtrackTrack>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("tracks", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'tracks' array.");
        var i = 0;
        foreach (var t in arr.EnumerateArray())
        {
            var ctx = $"{source}.tracks[{i++}]";
            var id = Str(t, "id", ctx) ?? throw new InvalidDataException($"{ctx}: needs 'id'.");
            if (!ids.Add(id))
                throw new InvalidDataException($"{ctx}: duplicate track '{id}'.");
            var file = Str(t, "file", ctx) ?? throw new InvalidDataException($"{ctx}: needs 'file'.");
            var volume = Num(t, "volume", 0.7f);
            if (volume is < 0f or > 1f)
                throw new InvalidDataException($"{ctx}: volume must be 0–1.");
            var seasons = List(t, "seasons").Select(s => SoundtrackSeason.Normalize(s)
                ?? throw new InvalidDataException($"{ctx}: unknown season '{s}'.")).ToArray();
            var times = List(t, "times");
            foreach (var time in times)
            {
                if (dayparts.Count > 0 && !dayparts.Any(d => string.Equals(d.Id, time, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException($"{ctx}: unknown daypart '{time}'.");
            }

            tracks.Add(new SoundtrackTrack(id, file, seasons, times, List(t, "situations"), volume));
        }

        var duck = root.TryGetProperty("duck", out var dk)
            ? new SoundtrackDuck(Num(dk, "dialogue", 0.5f), Num(dk, "cutscene", 0.3f), Num(dk, "paused", 0.35f), Num(dk, "seconds", 0.8f))
            : new SoundtrackDuck(0.5f, 0.3f, 0.35f, 0.8f);
        var danger = root.TryGetProperty("danger", out var dg) ? dg : default;

        return new SoundtrackCatalog(
            tracks,
            dayparts,
            situations,
            Table(root, "maps"),
            Table(root, "cutscenes"),
            Range(root, "gapSeconds", source) ?? new SecondsRange(60f, 150f),
            Range(root, "firstGapSeconds", source) ?? new SecondsRange(5f, 12f),
            Range(root, "interruptGapSeconds", source) ?? new SecondsRange(20f, 45f),
            Num(root, "fadeInSeconds", 4f),
            Num(root, "fadeOutSeconds", 3f),
            duck,
            danger.ValueKind == JsonValueKind.Object ? (int)Num(danger, "wantedStars", 1f) : 1,
            danger.ValueKind == JsonValueKind.Object ? Num(danger, "holdSeconds", 25f) : 25f,
            (int)Num(root, "fallbackDaysPerSeason", 28f));
    }

    private static string? Str(JsonElement el, string key, string ctx) =>
        el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
            ? v.GetString()
            : null;

    private static float Num(JsonElement el, string key, float fallback) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fallback;

    private static string[] List(JsonElement el, string key) =>
        el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.Trim()).Where(x => x.Length > 0).ToArray()
            : Array.Empty<string>();

    private static SecondsRange? Range(JsonElement el, string key, string ctx)
    {
        if (!el.TryGetProperty(key, out var v))
            return null;
        if (v.ValueKind == JsonValueKind.Number)
            return new SecondsRange(v.GetSingle(), v.GetSingle());
        if (v.ValueKind != JsonValueKind.Array || v.GetArrayLength() != 2)
            throw new InvalidDataException($"{ctx}.{key}: needs [min, max] seconds.");
        var min = v[0].GetSingle();
        var max = v[1].GetSingle();
        if (min < 0f || max < min)
            throw new InvalidDataException($"{ctx}.{key}: needs 0 <= min <= max.");
        return new SecondsRange(min, max);
    }

    private static Dictionary<string, string> Table(JsonElement root, string key)
    {
        var table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (root.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in v.EnumerateObject())
            {
                if (p.Name.StartsWith("//", StringComparison.Ordinal))
                    continue;
                if (p.Value.ValueKind == JsonValueKind.String)
                    table[p.Name] = p.Value.GetString()!;
            }
        }

        return table;
    }
}
