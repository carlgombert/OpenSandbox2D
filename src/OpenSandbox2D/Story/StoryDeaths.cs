using System.Text.Json;
using OpenSandbox2D.Combat;

namespace OpenSandbox2D.Story;

/// <summary>
/// One person the story keeps dead (content/story/deaths.json): while <see cref="While"/> holds they stay a body at
/// <see cref="Map"/> (<see cref="X"/>, <see cref="Y"/>) with <see cref="Severed"/> gone, never respawn, and come back
/// to life the moment it stops holding. Morrie lies headless on the Como Tap floor until the clinic clones him.
/// </summary>
public sealed record StoryDeathRule(
    string NpcId,
    StoryCondition While,
    string Map,
    float X,
    float Y,
    DismemberedParts Severed,
    bool FreePlay);

/// <summary>The rules of content/story/deaths.json. Pure: the game applies them (Game1.StoryDeaths).</summary>
public sealed class StoryDeaths
{
    public static readonly StoryDeaths Empty = new(Array.Empty<StoryDeathRule>());

    public StoryDeaths(IEnumerable<StoryDeathRule> rules) => Rules = rules.ToArray();

    public IReadOnlyList<StoryDeathRule> Rules { get; }

    /// <summary>Does this rule hold now? In a free-play save only <c>"freePlay": true</c> rules run.</summary>
    public static bool Holds(StoryDeathRule rule, IStoryState state, bool story) =>
        (story || rule.FreePlay) && rule.While.Evaluate(state);

    /// <summary>True while some rule keeps <paramref name="npcId"/> dead.</summary>
    public bool KeepsDead(string npcId, IStoryState? state, bool story)
    {
        if (state is null)
            return false;
        foreach (var r in Rules)
        {
            if (string.Equals(r.NpcId, npcId, StringComparison.OrdinalIgnoreCase) && Holds(r, state, story))
                return true;
        }

        return false;
    }

    public static StoryDeaths LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), Path.GetFileName(path)) : Empty;

    public static StoryDeaths Parse(string json, string source)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!doc.RootElement.TryGetProperty("deaths", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{source}: needs a 'deaths' array.");
        var list = new List<StoryDeathRule>();
        var i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            var ctx = $"{source}[{i++}]";
            string Need(string key) => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String
                ? v.GetString()!
                : throw new InvalidDataException($"{ctx}: needs '{key}'.");
            var npc = Need("npc");
            var map = Need("map");
            if (!el.TryGetProperty("while", out var w))
                throw new InvalidDataException($"{ctx}: needs 'while'.");
            if (!el.TryGetProperty("x", out var xv) || !el.TryGetProperty("y", out var yv))
                throw new InvalidDataException($"{ctx}: needs x and y.");
            var severed = DismemberedParts.None;
            if (el.TryGetProperty("severed", out var sv))
            {
                foreach (var part in sv.EnumerateArray())
                {
                    severed |= (part.GetString() ?? "").ToLowerInvariant() switch
                    {
                        "head" => DismemberedParts.Head,
                        "leftarm" or "left_arm" => DismemberedParts.LeftArm,
                        "rightarm" or "right_arm" => DismemberedParts.RightArm,
                        "leftleg" or "left_leg" => DismemberedParts.LeftLeg,
                        "rightleg" or "right_leg" => DismemberedParts.RightLeg,
                        "torso" => DismemberedParts.TorsoShredded,
                        var other => throw new InvalidDataException($"{ctx}: unknown severed part '{other}'.")
                    };
                }
            }

            list.Add(new StoryDeathRule(npc, StoryCondition.Parse(w, ctx + ".while"), map, xv.GetSingle(), yv.GetSingle(), severed,
                el.TryGetProperty("freePlay", out var fp) && fp.ValueKind == JsonValueKind.True));
        }

        var dup = list.GroupBy(r => r.NpcId, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (dup is not null)
            throw new InvalidDataException($"{source}: {dup.Key} has two death rules.");
        return new StoryDeaths(list);
    }
}
