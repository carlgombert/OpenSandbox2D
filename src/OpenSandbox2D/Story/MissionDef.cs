using System.Text.Json;

namespace OpenSandbox2D.Story;

public enum MissionGroup
{
    Intro,
    Main,
    Side,
    Job,
    /// <summary>Jobs an owned business offers (content/story/missions/90_biz_*.json). Started from the owner's office, never from the journal.</summary>
    Business
}

/// <summary>One journal step. Done once <see cref="Done"/> has held at least once (latched as a flag).</summary>
/// <param name="CalloutEn">Optional big top-of-screen prompt while this objective is next ("AIR THIS PLACE OUT").</param>
/// <param name="CalloutSeconds">How long the callout stays up; 0 keeps it up until the objective is done.</param>
public sealed record MissionObjective(string Id, string TextEn, StoryCondition Done, string? HintEn = null,
    ObjectiveTarget? Target = null, string? CalloutEn = null, float CalloutSeconds = 0f);

/// <summary>
/// A mission from content/story/missions/*.json. Missions never run code: they watch the world through
/// conditions and record progress in flags (<see cref="ActiveFlag"/>, <see cref="DoneFlag"/>, and one
/// latch flag per objective), so saving, loading and skipping cutscenes need no extra state.
/// </summary>
public sealed class MissionDef
{
    public string Id { get; init; } = "";
    public string TitleEn { get; init; } = "";
    public string SummaryEn { get; init; } = "";
    public MissionGroup Group { get; init; } = MissionGroup.Side;
    public string? Giver { get; init; }

    /// <summary>Also runs in free play (<c>"freePlay": true</c>): side jobs that stand on their own, like Carl's.</summary>
    public bool FreePlay { get; init; }

    /// <summary>Maps where nobody calls the police while this mission is active: <c>"noPolice": ["interior_recwell"]</c>,
    /// or <c>true</c> for anywhere. Its fight is a private matter, like clearing the rec with Carl: crimes there are
    /// not reported and witnesses stand down.</summary>
    public IReadOnlyList<string> NoPoliceMaps { get; init; } = Array.Empty<string>();

    /// <summary>True when crimes on <paramref name="mapId"/> go unreported while this mission is active.</summary>
    public bool HoldsPolice(string mapId) =>
        NoPoliceMaps.Any(m => m == "*" || string.Equals(m, mapId, StringComparison.OrdinalIgnoreCase));

    /// <summary>When the mission starts (is offered and enters the journal).</summary>
    public StoryCondition Start { get; init; } = StoryCondition.Always;

    /// <summary>Ordered: objectives latch one at a time, in order. Unordered: any order.</summary>
    public bool Ordered { get; init; } = true;

    public IReadOnlyList<MissionObjective> Objectives { get; init; } = Array.Empty<MissionObjective>();
    public IReadOnlyList<StoryEffect> OnStart { get; init; } = Array.Empty<StoryEffect>();
    public IReadOnlyList<StoryEffect> OnComplete { get; init; } = Array.Empty<StoryEffect>();

    /// <summary>How a free-play save plays this mission again from the journal (<c>"replay"</c>), or null when it cannot.</summary>
    public MissionReplay? Replay { get; init; }

    public string ActiveFlag => ActiveFlagFor(Id);
    public string DoneFlag => DoneFlagFor(Id);
    public string ObjectiveFlag(string objectiveId) => $"mission_{Id}_{objectiveId}";

    public static string ActiveFlagFor(string id) => $"mission_{id}_active";
    public static string DoneFlagFor(string id) => $"mission_{id}_done";

    private static IReadOnlyList<string> ParseNoPolice(JsonElement root, string ctx)
    {
        if (!root.TryGetProperty("noPolice", out var np))
            return Array.Empty<string>();
        return np.ValueKind switch
        {
            JsonValueKind.True => new[] { "*" },
            JsonValueKind.False => Array.Empty<string>(),
            JsonValueKind.String => new[] { np.GetString()! },
            JsonValueKind.Array => np.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.String
                ? e.GetString()!
                : throw new InvalidDataException($"{ctx}.noPolice: map ids must be strings.")).ToList(),
            _ => throw new InvalidDataException($"{ctx}.noPolice: expected true or a list of map ids.")
        };
    }

    public static MissionDef Parse(string json, string sourceName)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var root = doc.RootElement;
        var id = Req(root, "id", sourceName);
        var ctx = $"{sourceName}:{id}";

        if (!root.TryGetProperty("objectives", out var objs) || objs.ValueKind != JsonValueKind.Array ||
            objs.GetArrayLength() == 0)
            throw new InvalidDataException($"{ctx}: needs at least one objective.");

        var objectives = new List<MissionObjective>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var i = 0;
        foreach (var o in objs.EnumerateArray())
        {
            var octx = $"{ctx}.objectives[{i++}]";
            var oid = Req(o, "id", octx);
            if (!seen.Add(oid))
                throw new InvalidDataException($"{octx}: duplicate objective id '{oid}'.");
            if (!o.TryGetProperty("done", out var done))
                throw new InvalidDataException($"{octx}: missing 'done' condition.");
            objectives.Add(new MissionObjective(oid, Req(o, "en", octx), StoryCondition.Parse(done, $"{octx}.done"),
                Opt(o, "hint"), ObjectiveTarget.Parse(o, octx), Opt(o, "callout"),
                o.TryGetProperty("calloutSeconds", out var cs) && cs.ValueKind == JsonValueKind.Number ? cs.GetSingle() : 0f));
        }

        var group = ParseGroup(Opt(root, "group"), ctx);
        var defaultFreePlay = group is MissionGroup.Side or MissionGroup.Job or MissionGroup.Business;
        var freePlay = root.TryGetProperty("freePlay", out var fp)
            ? fp.ValueKind == JsonValueKind.True
            : defaultFreePlay;

        return new MissionDef
        {
            Id = id,
            TitleEn = Req(root, "title", ctx),
            SummaryEn = Opt(root, "summary") ?? "",
            Group = group,
            Giver = Opt(root, "giver"),
            FreePlay = freePlay,
            NoPoliceMaps = ParseNoPolice(root, ctx),
            Start = root.TryGetProperty("start", out var start) ? StoryCondition.Parse(start, $"{ctx}.start") : StoryCondition.Always,
            Ordered = !root.TryGetProperty("ordered", out var ord) || ord.ValueKind != JsonValueKind.False,
            Objectives = objectives,
            OnStart = StoryEffect.ParseList(root, "onStart", ctx),
            OnComplete = StoryEffect.ParseList(root, "onComplete", ctx),
            Replay = root.TryGetProperty("replay", out var replay) ? MissionReplay.Parse(replay, $"{ctx}.replay") : null
        };
    }

    private static MissionGroup ParseGroup(string? raw, string ctx) => (raw ?? "side").ToLowerInvariant() switch
    {
        "intro" => MissionGroup.Intro,
        "main" => MissionGroup.Main,
        "side" => MissionGroup.Side,
        "job" => MissionGroup.Job,
        "business" => MissionGroup.Business,
        _ => throw new InvalidDataException($"{ctx}: unknown group '{raw}'.")
    };

    private static string Req(JsonElement el, string name, string ctx) =>
        Opt(el, name) is { Length: > 0 } v ? v : throw new InvalidDataException($"{ctx}: missing string '{name}'.");

    private static string? Opt(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}
