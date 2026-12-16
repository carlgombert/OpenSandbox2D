using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// The moving part of water, drawn over the baked bed: foam along the waterline with
/// crests that travel along the shore, foam that laps out and back, and short ripple
/// strokes that drift, wobble and twinkle (the odd one glints). Pure computation: fills
/// a transparent window of palette colors for a given time.
/// </summary>
public sealed class WaterSurface
{
    private const int Band = 7;
    private const int Cell = 12;

    private readonly WaterField _field;
    private readonly int _seed;
    private readonly Color _line, _crest, _rippleDeep, _rippleShallow, _glint;

    public WaterSurface(WaterField field, GroundConfig.WaterLook look, int seed)
    {
        _field = field;
        _seed = seed;
        _line = Palette.Named(look.FoamLine);
        _crest = Palette.Named(look.FoamCrest);
        _rippleDeep = Palette.Named(look.RippleDeep);
        _rippleShallow = Palette.Named(look.RippleShallow);
        _glint = Palette.Named(look.Glint);
    }

    public WaterField Field => _field;

    /// <summary>
    /// Fills <paramref name="buf"/> (w×h, row-major) with the surface for the map-pixel window
    /// at (<paramref name="ox"/>, <paramref name="oy"/>). Pixels with nothing to show stay transparent.
    /// </summary>
    public void Fill(Color[] buf, int ox, int oy, int w, int h, float time)
    {
        Array.Clear(buf, 0, w * h);
        var x0 = Math.Max(ox, _field.X);
        var y0 = Math.Max(oy, _field.Y);
        var x1 = Math.Min(ox + w, _field.X + _field.Width);
        var y1 = Math.Min(oy + h, _field.Y + _field.Height);
        for (var y = y0; y < y1; y++)
        for (var x = x0; x < x1; x++)
        {
            var k = _field.KindAt(x, y);
            if (!WaterField.IsSurface(k))
                continue;
            if (PixelAt(x, y, k, _field.DistAt(x, y), time) is { } c)
                buf[(y - oy) * w + (x - ox)] = c;
        }
    }

    /// <summary>The animated color of one water pixel, or null to show the bed.</summary>
    public Color? PixelAt(int x, int y, WaterKind kind, int dist, float t)
    {
        if (dist == 1)
        {
            // Foam on the waterline; brighter crests run along the shore.
            var crest = MathF.Sin(t * 1.8f - (x + y) * 0.23f + GroundNoise.Hash(x >> 3, y >> 3, _seed + 3) * 2f);
            return crest > 0.6f ? _crest : _line;
        }

        if (dist <= 3)
        {
            // The foam swells out a pixel or two and draws back.
            var lap = MathF.Sin(t * 1.3f + GroundNoise.Value(x / 10f, y / 10f, _seed + 5) * 6.28f);
            if (dist == 2 && lap > 0.25f)
                return _line;
            if (dist == 3 && lap > 0.8f && ((x + y) & 1) == 0)
                return _line;
            return null;
        }

        return Ripple(x, y, kind, t);
    }

    private Color? Ripple(int x, int y, WaterKind kind, float t)
    {
        // Rows of strokes that bend with a slow wave.
        var wob = MathF.Sin(x * 0.21f + t * 1.6f + FloorDiv(y, Band) * 2.1f);
        var yy = y + (wob > 0.55f ? 1 : wob < -0.55f ? -1 : 0);
        if (Mod(yy, Band) != 0)
            return null;
        var row = FloorDiv(yy, Band);

        // Each row drifts its own way.
        var speed = (1.2f + GroundNoise.Hash(row, 0, _seed + 7) * 1.8f) * ((row & 1) == 0 ? 1f : -1f);
        var xx = x + (int)MathF.Floor(t * speed) + (row & 3) * 5;
        var seg = FloorDiv(xx, Cell);
        var within = xx - seg * Cell;
        var hs = GroundNoise.Hash(seg, row, _seed + 11);
        if (hs < 0.3f)
            return null;
        var len = 2 + (int)(GroundNoise.Hash(seg, row, _seed + 13) * 4f);
        var start = (int)(GroundNoise.Hash(seg, row, _seed + 17) * (Cell - len));

        // Strokes grow, shrink and vanish on their own clocks.
        var life = MathF.Sin(t * (0.7f + hs * 0.9f) + hs * 31f);
        if (life < 0.15f)
            return null;
        var eff = Math.Max(1, (int)MathF.Round(len * life));
        var s0 = start + (len - eff) / 2;
        if (within < s0 || within >= s0 + eff)
            return null;
        if (life > 0.95f && hs > 0.8f && within == s0 + eff / 2)
            return _glint;
        return kind == WaterKind.Ledge ? _rippleShallow : _rippleDeep;
    }

    private static int FloorDiv(int a, int b) => (int)MathF.Floor(a / (float)b);

    private static int Mod(int a, int b) => ((a % b) + b) % b;
}
