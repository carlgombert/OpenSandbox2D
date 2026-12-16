namespace OpenSandbox2D.Casino;

/// <summary>A winning payline after a spin. <see cref="Count"/> reels from the left match.</summary>
public readonly record struct SlotLineWin(int Line, SlotSymbol Symbol, int Count, int Multiplier, int Payout);

/// <summary>Line pays, in coins per line. Wins read left to right.</summary>
public static class SlotPaytable
{
    /// <summary>Rows for the on-screen pay table, richest first.</summary>
    public static readonly IReadOnlyList<(SlotSymbol Symbol, int Count, int Multiplier)> Rows = new[]
    {
        (SlotSymbol.Seven, 3, 100),
        (SlotSymbol.Bar, 3, 50),
        (SlotSymbol.Bell, 3, 25),
        (SlotSymbol.Plum, 3, 20),
        (SlotSymbol.Lemon, 3, 10),
        (SlotSymbol.Cherry, 3, 10),
        (SlotSymbol.Cherry, 2, 3),
        (SlotSymbol.Cherry, 1, 1),
    };

    /// <summary>Multiplier and matched count for one line of three symbols.</summary>
    public static (int Multiplier, int Count) Evaluate(SlotSymbol a, SlotSymbol b, SlotSymbol c)
    {
        if (a == b && b == c)
        {
            foreach (var row in Rows)
            {
                if (row.Symbol == a && row.Count == 3)
                    return (row.Multiplier, 3);
            }
        }

        if (a == SlotSymbol.Cherry && b == SlotSymbol.Cherry)
            return (3, 2);
        if (a == SlotSymbol.Cherry)
            return (1, 1);
        return (0, 0);
    }

    /// <summary>Exact expected return per coin on one line, over every combination of reel stops.</summary>
    public static double ReturnToPlayer()
    {
        long total = 0;
        long combos = 0;
        for (var i = 0; i < SlotReels.StripLength(0); i++)
        for (var j = 0; j < SlotReels.StripLength(1); j++)
        for (var k = 0; k < SlotReels.StripLength(2); k++)
        {
            total += Evaluate(SlotReels.Strip(0)[i], SlotReels.Strip(1)[j], SlotReels.Strip(2)[k]).Multiplier;
            combos++;
        }

        return total / (double)combos;
    }
}
