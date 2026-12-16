using System.Text.Json;

namespace OpenSandbox2D.Story;

/// <summary>
/// Where an objective points, for the HUD marker and the map. One of: a place on a map
/// (<c>{"map":"town_center","x":102,"y":37}</c>), a whole map (<c>{"map":"interior_home"}</c>: the marker
/// leads to its door), or a person (<c>{"npc":"conductor_pavel"}</c>: follows their schedule).
/// <c>label</c> overrides the marker caption.
/// </summary>
public sealed record ObjectiveTarget(string? Map, float? X, float? Y, string? Npc, string? LabelEn)
{
    public static ObjectiveTarget? Parse(JsonElement parent, string context)
    {
        if (!parent.TryGetProperty("target", out var el))
            return null;
        if (el.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"{context}: 'target' must be an object.");

        string? Str(string n) => el.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
        float? Num(string n) => el.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetSingle() : null;

        var t = new ObjectiveTarget(Str("map"), Num("x"), Num("y"), Str("npc"), Str("label"));
        if (t.Map is null && t.Npc is null)
            throw new InvalidDataException($"{context}: 'target' needs a map or an npc.");
        if (t.X.HasValue != t.Y.HasValue)
            throw new InvalidDataException($"{context}: 'target' needs both x and y, or neither.");
        return t;
    }
}
