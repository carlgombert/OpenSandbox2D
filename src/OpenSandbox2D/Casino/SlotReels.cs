namespace OpenSandbox2D.Casino;

/// <summary>
/// Physical layout of the three-reel machine: the reel strips and the five paylines.
/// A reel "stop" is the strip index shown on the middle row; rows above and below are
/// the previous and next strip entries.
/// </summary>
public static class SlotReels
{
    public const int Count = 3;

    private const SlotSymbol C = SlotSymbol.Cherry;
    private const SlotSymbol L = SlotSymbol.Lemon;
    private const SlotSymbol P = SlotSymbol.Plum;
    private const SlotSymbol E = SlotSymbol.Bell;
    private const SlotSymbol B = SlotSymbol.Bar;
    private const SlotSymbol S = SlotSymbol.Seven;

    // Weighted strips: richer symbols get fewer stops, and the third reel is stingiest with cherries.
    private static readonly SlotSymbol[][] Strips =
    {
        new[] { S, C, L, P, E, C, B, L, P, C, E, B, L, P, S, C, E, L, B, P },
        new[] { S, L, P, C, E, L, B, P, L, E, C, P, L, S, E, L, C, P, E, B },
        new[] { S, P, L, E, P, C, L, B, P, E, L, P, S, L, E, C, P, L, E, B },
    };

    /// <summary>Row offset per reel for each payline (-1 top, 0 middle, +1 bottom).</summary>
    private static readonly int[][] LineRows =
    {
        new[] { 0, 0, 0 },
        new[] { -1, -1, -1 },
        new[] { 1, 1, 1 },
        new[] { -1, 0, 1 },
        new[] { 1, 0, -1 },
    };

    /// <summary>Line counts the player can choose; lines are always enabled in order.</summary>
    public static readonly IReadOnlyList<int> LineChoices = new[] { 1, 3, 5 };

    public static int LineCount => LineRows.Length;

    public static IReadOnlyList<SlotSymbol> Strip(int reel) => Strips[reel];

    public static int StripLength(int reel) => Strips[reel].Length;

    public static int RowOf(int line, int reel) => LineRows[line][reel];

    /// <summary>Symbol on <paramref name="row"/> (-1..1, or further for animation) of a reel resting at <paramref name="stop"/>.</summary>
    public static SlotSymbol SymbolAt(int reel, int stop, int row)
    {
        var strip = Strips[reel];
        var i = ((stop + row) % strip.Length + strip.Length) % strip.Length;
        return strip[i];
    }

    /// <summary>Next line choice after <paramref name="lines"/> (wraps), or previous when <paramref name="dir"/> is negative.</summary>
    public static int StepLines(int lines, int dir)
    {
        var i = 0;
        for (var k = 0; k < LineChoices.Count; k++)
        {
            if (LineChoices[k] == lines)
                i = k;
        }

        var n = LineChoices.Count;
        return LineChoices[((i + dir) % n + n) % n];
    }
}
