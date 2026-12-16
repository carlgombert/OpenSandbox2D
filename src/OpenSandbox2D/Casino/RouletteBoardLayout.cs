namespace OpenSandbox2D.Casino;

/// <summary>One clickable betting area. Rect is in board-local pixels.</summary>
public readonly record struct RouletteSpot(RouletteBetKind Kind, int Number, int X, int Y, int W, int H)
{
    public int CenterX => X + W / 2;
    public int CenterY => Y + H / 2;

    public bool Contains(int x, int y) => x >= X && y >= Y && x < X + W && y < Y + H;

    public bool Covers(int winningNumber) => RoulettePayout.Wins(Kind, Number, winningNumber);
}

/// <summary>
/// Classic single-zero betting layout: zero on the left, 3×12 numbers, 2-to-1 column bets,
/// dozens, then the six even-money boxes. Pure geometry; no MonoGame types.
/// </summary>
public sealed class RouletteBoardLayout
{
    public const int ZeroWidth = 16;
    public const int CellWidth = 22;
    public const int CellHeight = 20;
    public const int ColumnBetWidth = 22;
    public const int DozenHeight = 17;
    public const int OutsideHeight = 17;

    private readonly List<RouletteSpot> _spots = new();

    public IReadOnlyList<RouletteSpot> Spots => _spots;
    public int Width => ZeroWidth + CellWidth * 12 + ColumnBetWidth;
    public int Height => CellHeight * 3 + DozenHeight + OutsideHeight;

    public RouletteBoardLayout()
    {
        _spots.Add(new RouletteSpot(RouletteBetKind.Straight, 0, 0, 0, ZeroWidth, CellHeight * 3));

        for (var c = 0; c < 12; c++)
        {
            for (var r = 0; r < 3; r++)
            {
                var number = c * 3 + (3 - r);
                _spots.Add(new RouletteSpot(
                    RouletteBetKind.Straight,
                    number,
                    ZeroWidth + c * CellWidth,
                    r * CellHeight,
                    CellWidth,
                    CellHeight));
            }
        }

        var colX = ZeroWidth + CellWidth * 12;
        _spots.Add(new RouletteSpot(RouletteBetKind.Column3, -1, colX, 0, ColumnBetWidth, CellHeight));
        _spots.Add(new RouletteSpot(RouletteBetKind.Column2, -1, colX, CellHeight, ColumnBetWidth, CellHeight));
        _spots.Add(new RouletteSpot(RouletteBetKind.Column1, -1, colX, CellHeight * 2, ColumnBetWidth, CellHeight));

        var dozenY = CellHeight * 3;
        var dozens = new[] { RouletteBetKind.Dozen1, RouletteBetKind.Dozen2, RouletteBetKind.Dozen3 };
        for (var d = 0; d < 3; d++)
        {
            _spots.Add(new RouletteSpot(
                dozens[d],
                -1,
                ZeroWidth + d * CellWidth * 4,
                dozenY,
                CellWidth * 4,
                DozenHeight));
        }

        var outsideY = dozenY + DozenHeight;
        var outside = new[]
        {
            RouletteBetKind.Low, RouletteBetKind.Even, RouletteBetKind.Red,
            RouletteBetKind.Black, RouletteBetKind.Odd, RouletteBetKind.High
        };
        for (var i = 0; i < outside.Length; i++)
        {
            _spots.Add(new RouletteSpot(
                outside[i],
                -1,
                ZeroWidth + i * CellWidth * 2,
                outsideY,
                CellWidth * 2,
                OutsideHeight));
        }
    }

    /// <summary>Spot index under a board-local point, or -1.</summary>
    public int HitTest(int x, int y)
    {
        for (var i = 0; i < _spots.Count; i++)
        {
            if (_spots[i].Contains(x, y))
                return i;
        }

        return -1;
    }

    public int IndexOfStraight(int number)
    {
        for (var i = 0; i < _spots.Count; i++)
        {
            if (_spots[i].Kind == RouletteBetKind.Straight && _spots[i].Number == number)
                return i;
        }

        return -1;
    }

    /// <summary>Nearest spot in the pressed direction (keyboard cursor). Returns <paramref name="from"/> if none.</summary>
    public int Neighbor(int from, int dx, int dy)
    {
        if (from < 0 || from >= _spots.Count || (dx == 0 && dy == 0))
            return from;

        var origin = _spots[from];
        var best = from;
        var bestScore = int.MaxValue;
        for (var i = 0; i < _spots.Count; i++)
        {
            if (i == from)
                continue;

            var s = _spots[i];
            // Edge-based gap so wide boxes (dozens) are reachable from any number above them.
            int primary;
            int secondary;
            if (dx != 0)
            {
                primary = dx > 0 ? s.X - (origin.X + origin.W - 1) : origin.X - (s.X + s.W - 1);
                secondary = AxisGap(origin.Y, origin.H, s.Y, s.H);
            }
            else
            {
                primary = dy > 0 ? s.Y - (origin.Y + origin.H - 1) : origin.Y - (s.Y + s.H - 1);
                secondary = AxisGap(origin.X, origin.W, s.X, s.W);
            }

            if (primary <= 0)
                continue;

            var score = primary + secondary * 4;
            if (score < bestScore)
            {
                bestScore = score;
                best = i;
            }
        }

        return best;
    }

    /// <summary>0 when the two spans overlap, otherwise the distance between them.</summary>
    private static int AxisGap(int a, int aLen, int b, int bLen)
    {
        if (b + bLen <= a)
            return a - (b + bLen) + 1;
        if (a + aLen <= b)
            return b - (a + aLen) + 1;
        return 0;
    }
}
