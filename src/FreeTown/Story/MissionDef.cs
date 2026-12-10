using System.Text.Json;

namespace FreeTown.Story;

public enum MissionGroup
{
    Intro,
    Main,
    Side,
    Job
}

/// <summary>One journal step. Done once <see cref="Done"/> has held at least once (latched as a flag).</summary>
public sealed record MissionObjective(string Id, string TextEn, StoryCondition Done, string? HintEn = null,
    ObjectiveTarget? Target = null);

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

    /// <summary>When the mission starts (is offered and enters the journal).</summary>
    public StoryCondition Start { get; init; } = StoryCondition.Always;

    /// <summary>Ordered: objectives latch one at a time, in order. Unordered: any order.</summary>
    public bool Ordered { get; init; } = true;

    public IReadOnlyList<MissionObjective> Objectives { get; init; } = Array.Empty<MissionObjective>();
    public IReadOnlyList<StoryEffect> OnStart { get; init; } = Array.Empty<StoryEffect>();
    public IReadOnlyList<StoryEffect> OnComplete { get; init; } = Array.Empty<StoryEffect>();

    public string ActiveFlag => ActiveFlagFor(Id);
    public string DoneFlag => DoneFlagFor(Id);
    public string ObjectiveFlag(string objectiveId) => $"mission_{Id}_{objectiveId}";

    public static string ActiveFlagFor(string id) => $"mission_{id}_active";
    public static string DoneFlagFor(string id) => $"mission_{id}_done";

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
                Opt(o, "hint"), ObjectiveTarget.Parse(o, octx)));
        }

        return new MissionDef
        {
            Id = id,
            TitleEn = Req(root, "title", ctx),
            SummaryEn = Opt(root, "summary") ?? "",
            Group = ParseGroup(Opt(root, "group"), ctx),
            Giver = Opt(root, "giver"),
            Start = root.TryGetProperty("start", out var start) ? StoryCondition.Parse(start, $"{ctx}.start") : StoryCondition.Always,
            Ordered = !root.TryGetProperty("ordered", out var ord) || ord.ValueKind != JsonValueKind.False,
            Objectives = objectives,
            OnStart = StoryEffect.ParseList(root, "onStart", ctx),
            OnComplete = StoryEffect.ParseList(root, "onComplete", ctx)
        };
    }

    private static MissionGroup ParseGroup(string? raw, string ctx) => (raw ?? "side").ToLowerInvariant() switch
    {
        "intro" => MissionGroup.Intro,
        "main" => MissionGroup.Main,
        "side" => MissionGroup.Side,
        "job" => MissionGroup.Job,
        _ => throw new InvalidDataException($"{ctx}: unknown group '{raw}'.")
    };

    private static string Req(JsonElement el, string name, string ctx) =>
        Opt(el, name) is { Length: > 0 } v ? v : throw new InvalidDataException($"{ctx}: missing string '{name}'.");

    private static string? Opt(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}
