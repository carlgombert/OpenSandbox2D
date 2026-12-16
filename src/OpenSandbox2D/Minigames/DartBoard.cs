namespace OpenSandbox2D.Minigames;

/// <summary>Where a dart went and what it scored.</summary>
public readonly record struct DartHit(float X, float Y, int Points, string Label)
{
    /// <summary>Off the board and into the wall (or the door frame).</summary>
    public bool Wall => Label == "WALL";
}

/// <summary>
/// A standard bristle board in board units: the outside of the double ring is radius 1, y points down, the 20 is
/// straight up. Real proportions (bull 6.35 mm, outer bull 15.9 mm, treble 99–107 mm, double 162–170 mm). Pure.
/// </summary>
public static class DartBoard
{
    /// <summary>Segments clockwise from the top.</summary>
    public static readonly int[] Order = { 20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5 };

    public const float Bull = 0.037f;
    public const float OuterBull = 0.094f;
    public const float TrebleIn = 0.582f;
    public const float TrebleOut = 0.629f;
    public const float DoubleIn = 0.953f;
    /// <summary>The black surround: a dart here scores nothing but stays on the board.</summary>
    public const float Surround = 1.28f;

    public static DartHit Score(float x, float y)
    {
        var r = MathF.Sqrt(x * x + y * y);
        if (r > Surround)
            return new DartHit(x, y, 0, "WALL");
        if (r > 1f)
            return new DartHit(x, y, 0, "MISS");
        if (r <= Bull)
            return new DartHit(x, y, 50, "BULL");
        if (r <= OuterBull)
            return new DartHit(x, y, 25, "25");
        var n = Segment(x, y);
        if (r >= TrebleIn && r <= TrebleOut)
            return new DartHit(x, y, 3 * n, $"T{n}");
        if (r >= DoubleIn)
            return new DartHit(x, y, 2 * n, $"D{n}");
        return new DartHit(x, y, n, n.ToString());
    }

    /// <summary>The number of the wedge at (x, y).</summary>
    public static int Segment(float x, float y)
    {
        var deg = MathF.Atan2(x, -y) * 180f / MathF.PI;      // 0 at the top, clockwise
        if (deg < 0f)
            deg += 360f;
        return Order[(int)((deg + 9f) / 18f) % 20];
    }

    /// <summary>A point in the middle of a wedge's band: <paramref name="radius"/> from the centre.</summary>
    public static (float X, float Y) PointIn(int number, float radius, float nudgeDeg = 0f)
    {
        var i = Array.IndexOf(Order, number);
        if (i < 0)
            throw new ArgumentOutOfRangeException(nameof(number));
        var a = (i * 18f + nudgeDeg) * MathF.PI / 180f;
        return (MathF.Sin(a) * radius, -MathF.Cos(a) * radius);
    }
}
