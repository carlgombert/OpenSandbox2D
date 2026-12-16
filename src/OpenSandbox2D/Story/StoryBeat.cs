using System.Text.Json;

namespace OpenSandbox2D.Story;

/// <summary>
/// "When this is true, the world does this": usually plays a cutscene. Beats are how the story reaches
/// the player: on entering a place, at a time of day, or after a flag. A beat fires once per world
/// (recorded as <see cref="FiredFlag"/>) unless <see cref="Repeat"/> is set.
/// </summary>
public sealed class StoryBeat
{
    public string Id { get; init; } = "";
    public StoryCondition When { get; init; } = StoryCondition.Always;
    public string? Cutscene { get; init; }
    public IReadOnlyList<StoryEffect> Effects { get; init; } = Array.Empty<StoryEffect>();
    public bool Repeat { get; init; }

    /// <summary>Also fires in free play (<c>"freePlay": true</c>).</summary>
    public bool FreePlay { get; init; }

    public string FiredFlag => $"beat_{Id}";

    public static IReadOnlyList<StoryBeat> ParseList(string json, string sourceName)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var root = doc.RootElement;
        if (!root.TryGetProperty("beats", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{sourceName}: missing 'beats' array.");

        var list = new List<StoryBeat>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var i = 0;
        foreach (var b in arr.EnumerateArray())
        {
            var ctx = $"{sourceName}.beats[{i++}]";
            var id = b.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidDataException($"{ctx}: missing 'id'.");
            if (!ids.Add(id))
                throw new InvalidDataException($"{ctx}: duplicate beat id '{id}'.");
            if (!b.TryGetProperty("when", out var when))
                throw new InvalidDataException($"{ctx}: missing 'when'.");

            var beat = new StoryBeat
            {
                Id = id,
                When = StoryCondition.Parse(when, $"{ctx}.when"),
                Cutscene = b.TryGetProperty("cutscene", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null,
                Effects = StoryEffect.ParseList(b, "effects", ctx),
                Repeat = b.TryGetProperty("repeat", out var r) && r.ValueKind == JsonValueKind.True,
                FreePlay = b.TryGetProperty("freePlay", out var fp) && fp.ValueKind == JsonValueKind.True
            };
            if (beat.Cutscene is null && beat.Effects.Count == 0)
                throw new InvalidDataException($"{ctx}: a beat needs a cutscene or effects.");
            list.Add(beat);
        }

        return list;
    }
}
