using System.Text.Json;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.Minigames;

/// <summary>One dial safe from content/data/safes.json: its combination, how forgiving it is, and what opening it does.</summary>
public sealed class SafeDef
{
    public string Id { get; init; } = "";
    public string TitleEn { get; init; } = "";
    /// <summary>A line under the dial: what the player knows ("Painted on the door: 1997.").</summary>
    public string HintEn { get; init; } = "";
    public IReadOnlyList<int> Combination { get; init; } = Array.Empty<int>();
    public float Window { get; init; } = 10f;
    public float JamSeconds { get; init; } = 1.4f;
    /// <summary>Story effects applied when the door opens (items, flags, a cutscene).</summary>
    public IReadOnlyList<StoryEffect> OnOpen { get; init; } = Array.Empty<StoryEffect>();

    public SafeLock NewLock(int seed = 0) =>
        new(Combination, Window, jamSeconds: JamSeconds, start: (seed * 37 + 11) % 100);
}

public sealed class SafeCatalog
{
    private readonly Dictionary<string, SafeDef> _byId;

    public static readonly SafeCatalog Empty = new(Array.Empty<SafeDef>());

    public SafeCatalog(IEnumerable<SafeDef> safes) =>
        _byId = safes.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<SafeDef> All => _byId.Values;

    public bool TryGet(string id, out SafeDef def) => _byId.TryGetValue(id, out def!);

    public static SafeCatalog LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), path) : Empty;

    public static SafeCatalog Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty("safes", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'safes' array.");
        var list = new List<SafeDef>();
        foreach (var el in arr.EnumerateArray())
        {
            var id = el.GetProperty("id").GetString() ?? throw new InvalidDataException($"{source}: safe without id.");
            var ctx = $"{source}:{id}";
            var combo = el.GetProperty("combination").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            if (combo.Length == 0)
                throw new InvalidDataException($"{ctx}: empty combination.");
            list.Add(new SafeDef
            {
                Id = id,
                TitleEn = el.TryGetProperty("title", out var t) ? t.GetString() ?? id : id,
                HintEn = el.TryGetProperty("hint", out var h) ? h.GetString() ?? "" : "",
                Combination = combo,
                Window = el.TryGetProperty("window", out var w) ? w.GetSingle() : 10f,
                JamSeconds = el.TryGetProperty("jamSeconds", out var j) ? j.GetSingle() : 1.4f,
                OnOpen = StoryEffect.ParseList(el, "onOpen", ctx)
            });
        }

        return new SafeCatalog(list);
    }
}
