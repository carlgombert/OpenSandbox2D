namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// Quantises a shaped stick vector into the 8 walking directions PlayerIntent understands, with a little
/// angular hysteresis so a stick resting on a sector edge does not flicker between two directions.
/// </summary>
public sealed class StickDirection8
{
    private static readonly (int X, int Y)[] Dirs =
    {
        (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1)
    };

    private const float Sector = MathF.PI / 4f;
    private int _sector = -1;

    /// <summary>Extra degrees past the sector edge before switching.</summary>
    public float HysteresisDegrees { get; set; } = 7f;

    public (int X, int Y) Update(float x, float y)
    {
        if (x * x + y * y <= 1e-8f)
        {
            _sector = -1;
            return (0, 0);
        }

        var angle = MathF.Atan2(y, x); // y down: +angle turns clockwise on screen
        if (_sector >= 0)
        {
            var center = _sector * Sector;
            var diff = MathF.Abs(WrapPi(angle - center));
            if (diff <= Sector / 2f + HysteresisDegrees * MathF.PI / 180f)
                return Dirs[_sector];
        }

        var s = (int)MathF.Round(angle / Sector);
        _sector = ((s % 8) + 8) % 8;
        return Dirs[_sector];
    }

    private static float WrapPi(float a)
    {
        while (a > MathF.PI) a -= 2f * MathF.PI;
        while (a < -MathF.PI) a += 2f * MathF.PI;
        return a;
    }
}
