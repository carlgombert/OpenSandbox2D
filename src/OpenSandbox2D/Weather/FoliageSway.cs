namespace OpenSandbox2D.Weather;

/// <summary>
/// Pure wind-sway classifier and offset calculator for outdoor foliage props (trees, bushes, hedges, crops).
/// Produces crisp integer pixel offsets for top/mid canopy slices while keeping trunks anchored.
/// </summary>
public static class FoliageSway
{
    public enum Kind : byte
    {
        None,
        Tree,
        Shrub
    }

    public static Kind Classify(string? propId)
    {
        if (string.IsNullOrWhiteSpace(propId))
            return Kind.None;
        var id = propId.Trim();
        if (id.StartsWith("tree_", StringComparison.OrdinalIgnoreCase))
            return Kind.Tree;
        if (id.StartsWith("bush", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("hedge", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("crop_", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("flower", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("reed", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("weed", StringComparison.OrdinalIgnoreCase))
            return Kind.Shrub;
        return Kind.None;
    }

    /// <summary>
    /// Horizontal canopy sway in whole virtual pixels (-2..2) for a foliage prop at (<paramref name="worldX"/>, <paramref name="worldY"/>).
    /// Returns 0 when wind is very calm so sprites stay rock-steady on still days.
    /// </summary>
    public static int SwayPixels(Kind kind, float worldX, float worldY, float windX, float gust, float timeSeconds)
    {
        if (kind == Kind.None)
            return 0;
        var absWind = MathF.Abs(windX);
        if (absWind < 0.08f && gust < 0.08f)
            return 0;

        // Per-prop phase so neighboring trees sway slightly out of lockstep like real gusts sweeping a street.
        var phase = (worldX * 0.037f + worldY * 0.021f) % MathF.Tau;
        var freq = kind == Kind.Tree ? 2.1f : 3.2f;
        var wave = MathF.Sin(timeSeconds * freq + phase) * 0.65f +
                   MathF.Sin(timeSeconds * (freq * 1.73f) + phase * 1.9f) * 0.35f;

        // Mean lean in the wind direction + gust oscillation.
        var lean = windX * (kind == Kind.Tree ? 1.15f : 0.85f);
        var amp = (0.35f + absWind * 0.7f + gust * 0.95f) * (kind == Kind.Tree ? 1.0f : 0.75f);
        var raw = lean + wave * amp;
        var maxPx = kind == Kind.Tree ? 2 : 1;
        return Math.Clamp((int)MathF.Round(raw), -maxPx, maxPx);
    }
}
