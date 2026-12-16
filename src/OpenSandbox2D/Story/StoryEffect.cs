using System.Text.Json;

namespace OpenSandbox2D.Story;

/// <summary>
/// One thing the story does to the world. Flags are applied by the mission tracker itself; the rest
/// (items, cutscenes, toasts) are handed to the host, which owns inventory, scenes and the HUD.
/// JSON: <c>{"setFlag":"x"}</c>, <c>{"clearFlag":"x"}</c>, <c>{"giveItem":"id","count":1}</c>,
/// <c>{"takeItem":"id","count":1}</c>, <c>{"cutscene":"id"}</c>, <c>{"toast":"text"}</c>,
/// <c>{"giveCash":n}</c>, <c>{"takeCash":n}</c>, <c>{"addStat":"id","count":n}</c>, <c>{"notice":"text"}</c>, <c>{"sleep":true}</c>,
/// <c>{"minigame":"id"}</c>, <c>{"dialogue":"id","speaker":"Job Board"}</c>, <c>{"cashIn":"cash_brick","each":1000}</c>.
/// </summary>
public abstract record StoryEffect
{
    public static IReadOnlyList<StoryEffect> ParseList(JsonElement parent, string name, string context)
    {
        if (!parent.TryGetProperty(name, out var arr))
            return Array.Empty<StoryEffect>();
        if (arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{context}: '{name}' must be an array.");
        return arr.EnumerateArray().Select((e, i) => Parse(e, $"{context}.{name}[{i}]")).ToArray();
    }

    public static StoryEffect Parse(JsonElement el, string context)
    {
        if (el.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"{context}: effect must be an object.");
        var count = el.TryGetProperty("count", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetInt32() : 1;
        if (Str(el, "setFlag") is { } set) return new SetFlagEffect(set);
        if (Str(el, "clearFlag") is { } clear) return new ClearFlagEffect(clear);
        if (Str(el, "giveItem") is { } give) return new GiveItemEffect(give, count);
        if (Str(el, "takeItem") is { } take) return new TakeItemEffect(take, count);
        if (Str(el, "cutscene") is { } cut) return new CutsceneEffect(cut);
        if (Str(el, "toast") is { } toast) return new ToastEffect(toast);
        if (Int(el, "giveCash") is { } giveCash) return new GiveCashEffect(giveCash);
        if (Int(el, "takeCash") is { } takeCash) return new TakeCashEffect(takeCash);
        if (Str(el, "addStat") is { } stat) return new AddStatEffect(stat, count);
        if (Str(el, "notice") is { } notice) return new NoticeEffect(notice);
        if (Str(el, "minigame") is { } game) return new MinigameEffect(game);
        if (Str(el, "dialogue") is { } talk)
            return new OpenDialogueEffect(talk, Str(el, "speaker") ?? "", Str(el, "portrait") ?? "", Str(el, "color") ?? "graphite");
        if (Str(el, "cashIn") is { } loot) return new CashInEffect(loot, Int(el, "each") ?? 0);
        if (Str(el, "resetMapNpcs") is { } resetMap) return new ResetMapNpcsEffect(resetMap);
        if (el.TryGetProperty("sleep", out var sleep) && sleep.ValueKind == JsonValueKind.True) return new SleepEffect();
        throw new InvalidDataException($"{context}: unknown effect.");
    }

    private static int? Int(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetInt32() : null;

    private static string? Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}

public sealed record SetFlagEffect(string Flag) : StoryEffect;

public sealed record ClearFlagEffect(string Flag) : StoryEffect;

public sealed record GiveItemEffect(string ItemId, int Count = 1) : StoryEffect;

public sealed record TakeItemEffect(string ItemId, int Count = 1) : StoryEffect;

public sealed record CutsceneEffect(string CutsceneId) : StoryEffect;

public sealed record ToastEffect(string TextEn) : StoryEffect;

/// <summary>Money for the wallet (a job's pay, a reward).</summary>
public sealed record GiveCashEffect(int Amount) : StoryEffect;

/// <summary>Money out of the wallet (as much as there is).</summary>
public sealed record TakeCashEffect(int Amount) : StoryEffect;

/// <summary>Adds <c>count</c> to a named counter (see <see cref="StoryCondition.StatMin"/>).</summary>
public sealed record AddStatEffect(string StatId, int Delta) : StoryEffect;

/// <summary>A short line at the top of the screen, as when a door will not open.</summary>
public sealed record NoticeEffect(string TextEn) : StoryEffect;

/// <summary>Sleep until morning where the player stands (a bench, a cot, the back seat).</summary>
public sealed record SleepEffect : StoryEffect;

/// <summary>Opens a minigame by id (a safe dial, a job): the host owns the screen and reports the result as flags.</summary>
public sealed record MinigameEffect(string GameId) : StoryEffect;

/// <summary>Opens a dialogue with no NPC behind it (a notice board, a radio): the speaker is just a name.</summary>
public sealed record OpenDialogueEffect(string DialogueId, string SpeakerEn, string PortraitStem, string ColorKey) : StoryEffect;

/// <summary>Takes every <c>ItemId</c> the player carries and pays <c>Each</c> per piece (loot turned into cash).</summary>
public sealed record CashInEffect(string ItemId, int Each) : StoryEffect;

/// <summary>Revives and resets all NPCs on/homed in <c>MapId</c> to full health and their scheduled posts.</summary>
public sealed record ResetMapNpcsEffect(string MapId) : StoryEffect;
