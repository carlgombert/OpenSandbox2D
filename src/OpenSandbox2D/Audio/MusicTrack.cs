using System.Text.Json;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.Audio;

/// <summary>
/// A recorded song that plays on one map (content/data/music.json): looped from <see cref="StartSeconds"/> to the
/// end, at <see cref="Volume"/>, optionally low-pass filtered at <see cref="LowPassHz"/>, and silent while
/// <see cref="SilentWhen"/> holds. The Como Tap karaoke is one.
/// </summary>
public sealed record MusicTrack(
    string Id,
    string File,
    string Map,
    float StartSeconds,
    float Volume,
    float FadeSeconds,
    StoryCondition? SilentWhen,
    float? LowPassHz);

public sealed class MusicCatalog
{
    public static readonly MusicCatalog Empty = new(Array.Empty<MusicTrack>());

    public MusicCatalog(IEnumerable<MusicTrack> tracks) => Tracks = tracks.ToArray();

    public IReadOnlyList<MusicTrack> Tracks { get; }

    public static MusicCatalog LoadFromFile(string path) =>
        System.IO.File.Exists(path) ? Parse(System.IO.File.ReadAllText(path), Path.GetFileName(path)) : Empty;

    public static MusicCatalog Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty("tracks", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'tracks' array.");
        var list = new List<MusicTrack>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            var ctx = $"{source}[{i++}]";
            string Need(string key) => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
                ? v.GetString()!
                : throw new InvalidDataException($"{ctx}: needs '{key}'.");
            float Num(string key, float fallback) => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fallback;

            var id = Need("id");
            if (!ids.Add(id))
                throw new InvalidDataException($"{ctx}: duplicate track '{id}'.");
            var volume = Num("volume", 0.6f);
            if (volume is < 0f or > 1f)
                throw new InvalidDataException($"{ctx}: volume must be 0–1.");
            float? lowPassHz = null;
            if (el.TryGetProperty("lowPassHz", out var lowPass))
            {
                if (lowPass.ValueKind != JsonValueKind.Number)
                    throw new InvalidDataException($"{ctx}: lowPassHz must be a number.");
                lowPassHz = lowPass.GetSingle();
                if (lowPassHz is <= 0f or >= 24000f)
                    throw new InvalidDataException($"{ctx}: lowPassHz must be greater than 0 and less than 24000 Hz.");
            }

            var start = Num("startSeconds", 0f);
            if (start < 0f)
                throw new InvalidDataException($"{ctx}: startSeconds must not be negative.");
            StoryCondition? silent = el.TryGetProperty("silentWhen", out var sw) ? StoryCondition.Parse(sw, $"{ctx}.silentWhen") : null;
            list.Add(new MusicTrack(id, Need("file"), Need("map"), start, volume, Math.Max(0.05f, Num("fadeSeconds", 1.5f)), silent, lowPassHz));
        }

        return new MusicCatalog(list);
    }
}
