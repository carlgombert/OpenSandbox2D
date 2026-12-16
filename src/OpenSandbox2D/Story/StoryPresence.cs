using System.Text.Json;

namespace OpenSandbox2D.Story;

/// <summary>
/// Story-gated NPCs (content/story/presence.json): Dolgov's guys stand at the turnstile only during the blockade,
/// Zhenya drinks in the hotel lounge only until the heist, Edik waits at the dacha only until it is sold.
/// An NPC with no rule is always present. In free play a ruled NPC shows only if its rule says
/// <c>"sandbox": true</c>, unless the rule says <c>"freePlay": true</c>: then its condition runs in free play too
/// (the RecWell regulars, who clear out for Leg Day in either mode).
/// <code>{ "presence": [ { "npc": "dolgov_vitya", "when": { "flag": "moscow_blockade" } } ] }</code>
/// </summary>
public sealed class StoryPresence
{
    private readonly Dictionary<string, (StoryCondition When, bool Sandbox, bool FreePlay)> _rules;

    public static readonly StoryPresence Empty = new(new Dictionary<string, (StoryCondition, bool, bool)>());

    private StoryPresence(Dictionary<string, (StoryCondition, bool, bool)> rules) => _rules = rules;

    public int Count => _rules.Count;

    public bool Governs(string npcId) => _rules.ContainsKey(npcId);

    /// <param name="story">False in a free-play save: only <c>"freePlay"</c> rules read <paramref name="state"/> there.</param>
    public bool IsPresent(string npcId, IStoryState? state, bool story = true)
    {
        if (!_rules.TryGetValue(npcId, out var rule))
            return true;
        if (state is null || (!story && !rule.FreePlay))
            return rule.Sandbox;
        return rule.When.Evaluate(state);
    }

    /// <summary>A short key over the given NPCs that changes when any of them appears or leaves.</summary>
    public string Signature(IEnumerable<string> npcIds, IStoryState? state, bool story = true)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var id in npcIds)
        {
            if (_rules.ContainsKey(id))
                sb.Append(IsPresent(id, state, story) ? '1' : '0');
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
        var rules = new Dictionary<string, (StoryCondition, bool, bool)>(StringComparer.OrdinalIgnoreCase);
        var i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            var ctx = $"{source}[{i++}]";
            var npc = el.TryGetProperty("npc", out var n) && n.ValueKind == JsonValueKind.String
                ? n.GetString()!
                : throw new InvalidDataException($"{ctx}: needs an npc.");
            var when = el.TryGetProperty("when", out var w) ? StoryCondition.Parse(w, ctx) : StoryCondition.Always;
            var sandbox = el.TryGetProperty("sandbox", out var sb) && sb.ValueKind == JsonValueKind.True;
            var freePlay = el.TryGetProperty("freePlay", out var fp) && fp.ValueKind == JsonValueKind.True;
            if (!rules.TryAdd(npc, (when, sandbox, freePlay)))
                throw new InvalidDataException($"{ctx}: {npc} already has a presence rule.");
        }

        return new StoryPresence(rules);
    }
}
