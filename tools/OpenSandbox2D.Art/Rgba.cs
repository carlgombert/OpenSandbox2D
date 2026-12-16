namespace OpenSandbox2D.Art;

public readonly record struct Rgba(byte R, byte G, byte B, byte A = 255)
{
    public static Rgba Transparent => new(0, 0, 0, 0);

    public uint ToBgraPremul()
    {
        if (A == 0)
            return 0;
        if (A == 255)
            return (uint)(B | (G << 8) | (R << 16) | (A << 24));
        var r = (byte)(R * A / 255);
        var g = (byte)(G * A / 255);
        var b = (byte)(B * A / 255);
        return (uint)(b | (g << 8) | (r << 16) | (A << 24));
    }
}
