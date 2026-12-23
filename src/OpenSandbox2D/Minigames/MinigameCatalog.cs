using System.Text.Json;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.Minigames;

/// <summary>
/// One story minigame from content/data/minigames.json: which screen it is, its words, its tuning, and the story
/// effects for each ending. <c>scoreCash</c> pays <c>score * scoreCash / 100</c> on a win (bar tips, shootaround).
/// </summary>
public sealed class MinigameDef
{
    public string Id { get; init; } = "";
    public string Kind { get; init; } = "";
    public string TitleEn { get; init; } = "";
    public string HintEn { get; init; } = "";
    public IReadOnlyDictionary<string, JsonElement> Params { get; init; } = new Dictionary<string, JsonElement>();
    public IReadOnlyList<StoryEffect> OnWin { get; init; } = Array.Empty<StoryEffect>();
    public IReadOnlyList<StoryEffect> OnLose { get; init; } = Array.Empty<StoryEffect>();
    public IReadOnlyList<StoryEffect> OnQuit { get; init; } = Array.Empty<StoryEffect>();
    public int ScoreCash { get; init; }

    public float Float(string key, float fallback) =>
        Params.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fallback;

    public int Int(string key, int fallback) =>
        Params.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : fallback;

    public string Str(string key, string fallback) =>
        Params.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;

    public IReadOnlyList<string> Strings(string key) =>
        Params.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Select(x => x.GetString() ?? "").ToArray()
            : Array.Empty<string>();
}

public sealed class MinigameCatalog
{
    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
        { "id", "kind", "title", "hint", "onWin", "onLose", "onQuit", "scoreCash" };

    private readonly Dictionary<string, MinigameDef> _byId;

    public static readonly MinigameCatalog Empty = new(Array.Empty<MinigameDef>());

    public MinigameCatalog(IEnumerable<MinigameDef> defs) =>
        _byId = defs.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<MinigameDef> All => _byId.Values;

    public bool TryGet(string id, out MinigameDef def) => _byId.TryGetValue(id, out def!);

    /// <summary>One catalog from several files (story minigames plus business job minigames). Ids must not clash.</summary>
    public static MinigameCatalog Merge(params MinigameCatalog[] catalogs)
    {
        var all = catalogs.SelectMany(c => c.All).ToList();
        var clash = all.GroupBy(d => d.Id, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (clash is not null)
            throw new InvalidDataException($"Minigame id '{clash.Key}' is defined twice.");
        return new MinigameCatalog(all);
    }

    public static MinigameCatalog LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), path) : Empty;

    public static MinigameCatalog Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty("minigames", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'minigames' array.");
        var list = new List<MinigameDef>();
        foreach (var el in arr.EnumerateArray())
        {
            var id = el.GetProperty("id").GetString() ?? throw new InvalidDataException($"{source}: minigame without id.");
            var ctx = $"{source}:{id}";
            var kind = el.TryGetProperty("kind", out var k) ? k.GetString() ?? "" : "";
            if (kind.Length == 0)
                throw new InvalidDataException($"{ctx}: needs a kind.");
            var ps = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var p in el.EnumerateObject())
            {
                if (!Reserved.Contains(p.Name))
                    ps[p.Name] = p.Value.Clone();
            }

            list.Add(new MinigameDef
            {
                Id = id,
                Kind = kind,
                TitleEn = el.TryGetProperty("title", out var t) ? t.GetString() ?? id : id,
                HintEn = el.TryGetProperty("hint", out var h) ? h.GetString() ?? "" : "",
                Params = ps,
                OnWin = StoryEffect.ParseList(el, "onWin", ctx),
                OnLose = StoryEffect.ParseList(el, "onLose", ctx),
                OnQuit = StoryEffect.ParseList(el, "onQuit", ctx),
                ScoreCash = el.TryGetProperty("scoreCash", out var sc) ? sc.GetInt32() : 0
            });
        }

        return new MinigameCatalog(list);
    }
}
