using System.Text.Json;

namespace OpenSandbox2D.Story;

/// <summary>
/// How a free-play save plays a mission again from the journal. The mission's own flags (active, done, every
/// objective) are always cleared. <see cref="Clear"/> names the other flags its content set along the way (beats,
/// spots, cutscenes, encounters); a trailing <c>*</c> clears every flag with that prefix. <see cref="Start"/> runs
/// after the reset, usually setting the flag the mission's <c>start</c> waits for, so it begins at once.
/// </summary>
public sealed record MissionReplay(IReadOnlyList<string> Clear, IReadOnlyList<StoryEffect> Start)
{
    public static MissionReplay Parse(JsonElement el, string ctx)
    {
        if (el.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"{ctx}: expected an object with 'clear' and 'start'.");

        var clear = new List<string>();
        if (el.TryGetProperty("clear", out var arr))
        {
            if (arr.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException($"{ctx}.clear: expected a list of flags.");
            foreach (var f in arr.EnumerateArray())
            {
                if (f.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(f.GetString()))
                    throw new InvalidDataException($"{ctx}.clear: flags must be non-empty strings.");
                var flag = f.GetString()!;
                if (flag.IndexOf('*') is var star and >= 0 && (star != flag.Length - 1 || flag.Length == 1))
                    throw new InvalidDataException($"{ctx}.clear: '{flag}': '*' may only end a prefix.");
                clear.Add(flag);
            }
        }

        return new MissionReplay(clear, StoryEffect.ParseList(el, "start", ctx));
    }

    /// <summary>True when <paramref name="flag"/> is one this replay clears.</summary>
    public bool Clears(string flag) => Clear.Any(p => p.EndsWith('*')
        ? flag.StartsWith(p[..^1], StringComparison.OrdinalIgnoreCase)
        : string.Equals(flag, p, StringComparison.OrdinalIgnoreCase));
}
