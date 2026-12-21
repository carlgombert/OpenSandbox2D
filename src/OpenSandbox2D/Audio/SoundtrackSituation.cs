namespace OpenSandbox2D.Audio;

/// <summary>What the game is doing this frame, as far as the soundtrack cares. Pure.</summary>
public readonly record struct SoundtrackSituationInput(
    bool InTitle,
    string? MapId,
    string? CutsceneId,
    bool ArenaRunning,
    bool CasinoTableOpen,
    int WantedStars,
    float SecondsSinceViolence);

/// <summary>
/// Turns <see cref="SoundtrackSituationInput"/> into one situation id (a key of soundtrack.json "situations").
/// Priority: title, arena, danger, a mapped cutscene (the train ride), a casino table, the map table, then
/// interior_* maps are "interior" and everything else "outdoors". Pure.
/// </summary>
public static class SoundtrackSituation
{
    public const string Title = "title";
    public const string Arena = "arena";
    public const string Danger = "danger";
    public const string Casino = "casino";

    public static string Resolve(in SoundtrackSituationInput input, SoundtrackCatalog catalog)
    {
        if (input.InTitle)
            return Title;
        if (input.ArenaRunning)
            return Arena;
        if (Lookup(catalog.Maps, input.MapId) == Arena)
            return Arena;
        if ((catalog.DangerWantedStars > 0 && input.WantedStars >= catalog.DangerWantedStars)
            || input.SecondsSinceViolence < catalog.DangerHoldSeconds)
            return Danger;
        if (Lookup(catalog.Cutscenes, input.CutsceneId) is { } scene)
            return scene;
        if (input.CasinoTableOpen)
            return Casino;
        if (Lookup(catalog.Maps, input.MapId) is { } mapped)
            return mapped;
        return input.MapId is not null && input.MapId.StartsWith("interior_", StringComparison.OrdinalIgnoreCase)
            ? SoundtrackCatalog.Interior
            : SoundtrackCatalog.Outdoors;
    }

    /// <summary>Exact key first, then the longest "prefix*" key that matches.</summary>
    public static string? Lookup(IReadOnlyDictionary<string, string> table, string? key)
    {
        if (string.IsNullOrEmpty(key))
            return null;
        if (table.TryGetValue(key, out var exact))
            return exact;
        string? best = null;
        var bestLen = -1;
        foreach (var (pattern, value) in table)
        {
            if (!pattern.EndsWith('*'))
                continue;
            var prefix = pattern[..^1];
            if (prefix.Length > bestLen && key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                best = value;
                bestLen = prefix.Length;
            }
        }

        return best;
    }
}
