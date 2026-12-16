namespace OpenSandbox2D.Factory;

/// <summary>The three chutes at the end of the sorting line, top to bottom.</summary>
public enum SortBin
{
    Export = 0,
    Press = 1,
    Scrap = 2
}

public static class SortBins
{
    public const int Count = 3;

    public static SortBin Parse(string? value, string source) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "export" => SortBin.Export,
            "press" => SortBin.Press,
            "scrap" => SortBin.Scrap,
            _ => throw new InvalidDataException($"{source}: unknown bin '{value}' (export|press|scrap).")
        };

    /// <summary>Move the diverter one chute up (-1) or down (+1), clamped.</summary>
    public static SortBin Step(SortBin bin, int delta) =>
        (SortBin)Math.Clamp((int)bin + delta, 0, Count - 1);
}
