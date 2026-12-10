using System.Text.Json;

namespace FreeTown.Story;

/// <summary>
/// One thing the story does to the world. Flags are applied by the mission tracker itself; the rest
/// (items, cutscenes, toasts) are handed to the host, which owns inventory, scenes and the HUD.
/// JSON: <c>{"setFlag":"x"}</c>, <c>{"clearFlag":"x"}</c>, <c>{"giveItem":"id","count":1}</c>,
/// <c>{"takeItem":"id","count":1}</c>, <c>{"cutscene":"id"}</c>, <c>{"toast":"text"}</c>.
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
        throw new InvalidDataException($"{context}: unknown effect.");
    }

    private static string? Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}

public sealed record SetFlagEffect(string Flag) : StoryEffect;

public sealed record ClearFlagEffect(string Flag) : StoryEffect;

public sealed record GiveItemEffect(string ItemId, int Count = 1) : StoryEffect;

public sealed record TakeItemEffect(string ItemId, int Count = 1) : StoryEffect;

public sealed record CutsceneEffect(string CutsceneId) : StoryEffect;

public sealed record ToastEffect(string TextEn) : StoryEffect;
