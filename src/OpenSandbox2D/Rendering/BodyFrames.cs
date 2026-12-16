namespace OpenSandbox2D.Rendering;

/// <summary>
/// Column layout of a character sheet (tools/artgen/characters.py POSES). Each direction row holds the same columns.
/// Older 4-column sheets still draw: <see cref="Resolve"/> falls back to the walk frames.
/// </summary>
public static class BodyFrames
{
    public const int Walk = 0;     // 0..3
    public const int Run = 4;      // 4..7: 5 and 7 are the planted strides, 4 and 6 in the air
    public const int Breathe = 8;  // idle exhale; also the crouch a hop lands in
    public const int Plant = 9;    // weight thrown back on stopping
    public const int Flinch = 10;  // hit
    public const int Reach = 11;   // hand out: doors, counters, pickups
    public const int Sit = 12;
    public const int Kneel = 13;   // getting up
    public const int Crawl = 14;   // 14..15: no legs, pulling along on the arms
    public const int Count = 16;

    /// <summary>The column to draw from a sheet that has <paramref name="frameCount"/> columns.</summary>
    public static int Resolve(int column, int frameCount)
    {
        if (frameCount <= 0)
            return 0;
        if (column >= 0 && column < frameCount)
            return column;
        if (column is >= Run and < Run + 4)
            return Resolve(column - Run, frameCount);
        return 0;
    }

    /// <summary>Column and lift (pixels drawn higher) in one byte, for LAN snapshots.</summary>
    public static byte Pack(int column, int lift) =>
        (byte)((Math.Clamp(column, 0, 31) & 0x1f) | ((Math.Clamp(lift, 0, 3) & 3) << 5));

    public static (int Column, int Lift) Unpack(byte packed) => (packed & 0x1f, (packed >> 5) & 3);
}
