using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering;

/// <summary>Procedural radial light textures: banded falloff + 4×4 Bayer dither at edges.</summary>
public sealed class LightTextureCache : IDisposable
{
    public const int BandCount = 6;

    private static readonly int[,] Bayer4 =
    {
        { 0, 8, 2, 10 },
        { 12, 4, 14, 6 },
        { 3, 11, 1, 9 },
        { 15, 7, 13, 5 }
    };

    private readonly GraphicsDevice _device;
    private readonly Dictionary<int, Texture2D> _byRadius = new();
    private bool _disposed;

    public LightTextureCache(GraphicsDevice device) => _device = device;

    public Texture2D Get(int radius)
    {
        radius = Math.Max(1, radius);
        if (_byRadius.TryGetValue(radius, out var tex))
            return tex;

        tex = Bake(radius);
        _byRadius[radius] = tex;
        return tex;
    }

    /// <summary>Pure bake of alpha 0..255 for tests (diameter = radius*2+1).</summary>
    public static byte[] BakeAlpha(int radius)
    {
        radius = Math.Max(1, radius);
        var size = radius * 2 + 1;
        var data = new byte[size * size];
        var cx = radius;
        var cy = radius;
        var invR = 1f / radius;

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var dx = x - cx;
                var dy = y - cy;
                var dist = MathF.Sqrt(dx * dx + dy * dy) * invR;
                if (dist >= 1f)
                    continue;

                var continuous = 1f - dist;
                var bandF = continuous * (BandCount - 1);
                var band = (int)MathF.Floor(bandF);
                var frac = bandF - band;
                var threshold = (Bayer4[y & 3, x & 3] + 0.5f) / 16f;
                if (frac > threshold && band < BandCount - 1)
                    band++;

                var level = band / (float)(BandCount - 1);
                data[y * size + x] = (byte)Math.Clamp((int)(level * 255f), 0, 255);
            }
        }

        return data;
    }

    private Texture2D Bake(int radius)
    {
        var size = radius * 2 + 1;
        var alpha = BakeAlpha(radius);
        var colors = new Color[size * size];
        for (var i = 0; i < colors.Length; i++)
        {
            var a = alpha[i];
            colors[i] = a == 0 ? Color.Transparent : new Color((byte)255, (byte)255, (byte)255, a);
        }

        var tex = new Texture2D(_device, size, size);
        tex.SetData(colors);
        return tex;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        foreach (var tex in _byRadius.Values)
            tex.Dispose();
        _byRadius.Clear();
    }
}
