using System.Text.Json;

namespace FreeTown.Story;

/// <summary>
/// Story-gated NPCs (content/story/presence.json): Dolgov's guys stand at the turnstile only during the blockade,
/// Zhenya drinks in the hotel lounge only until the heist, Edik waits at the dacha only until it is sold.
/// An NPC with no rule is always present. In free play (no story state) a ruled NPC shows only if its rule says
/// <c>"sandbox": true</c>.
/// <code>{ "presence": [ { "npc": "dolgov_vitya", "when": { "flag": "moscow_blockade" } } ] }</code>
/// </summary>
public sealed class StoryPresence
{
    private readonly Dictionary<string, (StoryCondition When, bool Sandbox)> _rules;

    public static readonly StoryPresence Empty = new(new Dictionary<string, (StoryCondition, bool)>());

    private StoryPresence(Dictionary<string, (StoryCondition, bool)> rules) => _rules = rules;

    public int Count => _rules.Count;

    public bool Governs(string npcId) => _rules.ContainsKey(npcId);

    public bool IsPresent(string npcId, IStoryState? state)
    {
        if (!_rules.TryGetValue(npcId, out var rule))
            return true;
        return state is null ? rule.Sandbox : rule.When.Evaluate(state);
    }

    /// <summary>A short key over the given NPCs that changes when any of them appears or leaves.</summary>
    public string Signature(IEnumerable<string> npcIds, IStoryState? state)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var id in npcIds)
        {
            if (_rules.ContainsKey(id))
                sb.Append(IsPresent(id, state) ? '1' : '0');
        }

        return sb.ToString();
    }

    public static StoryPresence LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), Path.GetFileName(path)) : Empty;

    public static StoryPresence Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty("presence", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'presence' array.");
        var rules = new Dictionary<string, (StoryCondition, bool)>(StringComparer.OrdinalIgnoreCase);
        var i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            var ctx = $"{source}[{i++}]";
            var npc = el.TryGetProperty("npc", out var n) && n.ValueKind == JsonValueKind.String
                ? n.GetString()!
                : throw new InvalidDataException($"{ctx}: needs an npc.");
            var when = el.TryGetProperty("when", out var w) ? StoryCondition.Parse(w, ctx) : StoryCondition.Always;
            var sandbox = el.TryGetProperty("sandbox", out var sb) && sb.ValueKind == JsonValueKind.True;
            if (!rules.TryAdd(npc, (when, sandbox)))
                throw new InvalidDataException($"{ctx}: {npc} already has a presence rule.");
        }

        return new StoryPresence(rules);
    }
}
