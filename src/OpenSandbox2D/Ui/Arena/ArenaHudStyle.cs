namespace OpenSandbox2D.Ui.Arena;

/// <summary>
/// The in-match arena HUD is see-through, so panels never hide an enemy behind them. Menus that take over the
/// screen (scoreboard, results, the Battle Royale maps and bag) stay solid.
/// </summary>
public static class ArenaHudStyle
{
    /// <summary>Opacity multiplier for in-match HUD pixels (text stays solid to stay readable).</summary>
    public const float Alpha = 0.6f;

    /// <summary>Draws with <see cref="Alpha"/> until disposed, then restores the painter's previous opacity.</summary>
    public static PainterAlphaScope Translucent(UiPainter paint) => new(paint, Alpha);

    /// <summary>Full opacity until disposed (a solid menu drawn in the middle of a see-through HUD).</summary>
    public static PainterAlphaScope Solid(UiPainter paint) => new(paint, 1f);
}

public readonly struct PainterAlphaScope : IDisposable
{
    private readonly UiPainter _paint;
    private readonly float _previous;

    public PainterAlphaScope(UiPainter paint, float alpha)
    {
        _paint = paint;
        _previous = paint.Alpha;
        paint.Alpha = alpha;
    }

    public void Dispose() => _paint.Alpha = _previous;
}
