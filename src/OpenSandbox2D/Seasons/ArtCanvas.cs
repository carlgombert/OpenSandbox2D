using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Seasons;

/// <summary>
/// A palette-colour image the seasonal ops rewrite in place. Origin offsets the noise so a baked map stays seamless;
/// <see cref="Bare"/> is the leafless variant a tree drops to; <see cref="RoofDepth"/> marks building roofs.
/// </summary>
public sealed class ArtCanvas
{
    public ArtCanvas(Color[] pixels, int width, int height, int originX = 0, int originY = 0, int seed = 0)
    {
        if (pixels.Length != width * height)
            throw new ArgumentException("Pixel count does not match size.");
        Pixels = pixels;
        Width = width;
        Height = height;
        OriginX = originX;
        OriginY = originY;
        Seed = seed;
    }

    public Color[] Pixels { get; }
    public int Width { get; }
    public int Height { get; }
    public int OriginX { get; }
    public int OriginY { get; }
    public int Seed { get; }
    /// <summary>Same-size leafless variant (null: dropped leaves leave a hole).</summary>
    public Color[]? Bare { get; init; }
    /// <summary>Buildings: rows of roof below each column's top pixel (the footprint depth); 0 otherwise.</summary>
    public int RoofDepth { get; init; }

    public Color this[int x, int y]
    {
        get => Pixels[y * Width + x];
        set => Pixels[y * Width + x] = value;
    }

    public bool Opaque(int x, int y) =>
        x >= 0 && y >= 0 && x < Width && y < Height && Pixels[y * Width + x].A > 0;

    public float Noise(int x, int y, float scale, int salt) =>
        SeasonNoise.Clumps(x + OriginX, y + OriginY, scale, Seed * 31 + salt);

    public float Hash(int x, int y, int salt) => SeasonNoise.Hash01(x + OriginX, y + OriginY, Seed * 31 + salt);

    public static float Luma(Color c) => (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255f;
}
