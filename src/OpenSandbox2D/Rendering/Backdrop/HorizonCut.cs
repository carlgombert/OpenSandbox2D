using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering.Backdrop;

/// <summary>
/// Cuts the baked ground off at the horizon so the backdrop shows above it, and paints the ground's lip:
/// a lit rim, darker grass under it, and blades of grass standing against the sky.
/// </summary>
public static class HorizonCut
{
    public static void Apply(Color[] px, int width, int height, int horizonPx, CrestDef crest, int seed)
    {
        if (horizonPx <= 0 || horizonPx >= height)
            return;
        var tip = Palette.Named(crest.Tip);
        var rim = Palette.Named(crest.Rim);
        var under = Palette.Named(crest.Under);
        var tuft = Palette.Named(crest.Tuft);
        var broad = Math.Max(4, width / 40);
        var fine = Math.Max(8, width / 9);

        for (var x = 0; x < width; x++)
        {
            // A slow swell plus a fine ripple, so the lip never runs flat for long.
            var wobble = (PeriodicNoise.Value(x, width, broad, seed) - 0.5f) * 3.6f +
                         (PeriodicNoise.Value(x, width, fine, seed + 3) - 0.5f) * 2.2f;
            var crestY = horizonPx + (int)MathF.Round(wobble);
            var blade = PeriodicNoise.Hash(x, 1, seed) switch
            {
                > 0.9f => 3,
                > 0.74f => 2,
                > 0.55f => 1,
                _ => 0
            };

            for (var y = 0; y < crestY && y < height; y++)
                px[y * width + x] = y >= crestY - blade ? tuft : Color.Transparent;

            Set(px, width, height, x, crestY, tip);
            Set(px, width, height, x, crestY + 1, rim);
            if (((x + crestY) & 1) == 0)
                Set(px, width, height, x, crestY + 2, under);
            if (((x + crestY) & 3) == 0)
                Set(px, width, height, x, crestY + 3, under);
        }
    }

    private static void Set(Color[] px, int width, int height, int x, int y, Color c)
    {
        if (y >= 0 && y < height)
            px[y * width + x] = c;
    }
}
