using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>
/// The electric eel: a long dark body with an orange throat and a rippling fin along its belly,
/// crackling with sparks when it fires. Sensors in the tank drive the string of bulbs over the
/// glass and the voltmeter beside it, so every discharge lights them up.
/// </summary>
public sealed class ElectricEelFeature : ITankFeature
{
    private static readonly string[] BulbLit = { "signalyellow", "neoncyan", "signalred", "neongreen", "neonpink" };
    private static readonly string[] BulbDark = { "brassdark", "harbor", "maroon", "emerald", "wine" };
    private const int BulbStep = 15;

    private readonly ElectricEelSim _sim;
    private readonly ElectricEelDef _def;
    private readonly AquariumCatalog _catalog;
    private readonly Texture2D _pixel;
    private readonly Rectangle _glass;
    private readonly int[] _bulbOrder;
    private float _lastZap;
    private float _lastZapAge = 99f;

    public ElectricEelFeature(ElectricEelSim sim, ElectricEelDef def, AquariumCatalog catalog, SpriteFactory sprites, Rectangle glass)
    {
        _sim = sim;
        _def = def;
        _catalog = catalog;
        _pixel = sprites.WhitePixel;
        _glass = glass;
        var (_, x0, x1) = AquariumLayout.BulbWire;
        var count = (x1 - x0) / BulbStep;
        // the bulbs come on in a scattered order, like fairy lights, not left to right
        _bulbOrder = Enumerable.Range(0, count).OrderBy(i => StableHash.Mix((uint)i, 77u)).ToArray();
    }

    public Vector2? Focus => new Vector2(_sim.HeadX, _sim.HeadY);

    public void Update(float dt)
    {
        var was = _sim.Zapping;
        _sim.Update(dt);
        _lastZapAge += dt;
        if (_sim.Zapping && (!was || _sim.PeakVolts > _lastZap))
        {
            _lastZap = _sim.PeakVolts;
            _lastZapAge = 0f;
        }
    }

    public void Tap(float x, float y) => _sim.Startle(x, y);

    public void Point(float x, float y)
    {
    }

    public string? HoverAt(float x, float y, out Rectangle bounds)
    {
        bounds = Rectangle.Empty;
        if (!_sim.Contains(x, y, 4f))
            return null;
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (var i = 0; i < ElectricEelSim.Segments; i++)
        {
            x0 = MathF.Min(x0, _sim.BodyX(i));
            x1 = MathF.Max(x1, _sim.BodyX(i));
            y0 = MathF.Min(y0, _sim.BodyY(i));
            y1 = MathF.Max(y1, _sim.BodyY(i));
        }

        bounds = new Rectangle((int)x0 - 5, (int)y0 - 5, (int)(x1 - x0) + 11, (int)(y1 - y0) + 11);
        return string.IsNullOrEmpty(_def.Name) ? _def.LabelEn : $"{_def.Name} · {_def.LabelEn}";
    }

    // ------------------------------------------------------------------ the eel

    private static float Radius(float f) =>
        f < 0.1f ? 2.8f + f / 0.1f * 1.4f : 4.2f * (1f - MathF.Pow((f - 0.1f) / 0.9f, 1.3f) * 0.8f);

    public void DrawMiddle(SpriteBatch sb, Point origin)
    {
        const int n = ElectricEelSim.Segments;
        var zap = _sim.Zap;
        var t = _sim.Time;

        // a cyan halo round the whole body while it fires
        if (zap > 0f)
            ForBody(origin, (x, y, r, f, i) => Disc(sb, x, y, r + 1.6f, Palette.Named("neoncyan") * (0.3f * zap)));

        // the long fin along the belly, rippling from head to tail
        for (var i = 5; i < n - 2; i++)
        {
            var (nx, ny) = BellyNormal(i);
            var r = Radius(i / (float)(n - 1));
            var ripple = 1.2f + 0.9f * MathF.Sin(t * 9f - i * 1.1f);
            var x = origin.X + _sim.BodyX(i) + nx * (r + ripple);
            var y = origin.Y + _sim.BodyY(i) + ny * (r + ripple);
            Px(sb, x, y, Palette.Named("olive") * 0.55f);
            Px(sb, x - nx, y - ny, Palette.Named("mossdark") * 0.7f);
        }

        // tail first, so the head is on top where the body crosses itself
        ForBody(origin, (x, y, r, f, i) => BodyDisc(sb, x, y, r, f));

        // eye and mouth
        var hx = origin.X + _sim.HeadX;
        var hy = origin.Y + _sim.HeadY;
        var fx = MathF.Cos(_sim.Heading);
        var fy = MathF.Sin(_sim.Heading);
        var (ux, uy) = fx >= 0f ? (fy, -fx) : (-fy, fx);           // the side of the head facing up
        Px(sb, hx + fx * 0.8f + ux * 1.3f, hy + fy * 0.8f + uy * 1.3f, Palette.Named("void"));
        Px(sb, hx + fx * 2.6f - ux * 0.6f, hy + fy * 2.6f - uy * 0.6f, Palette.Named("coal"));
    }

    /// <summary>Walks the body from tail to head in small steps: x, y, radius, 0..1 from head, segment.</summary>
    private void ForBody(Point origin, Action<float, float, float, float, int> draw)
    {
        const int n = ElectricEelSim.Segments;
        for (var i = n - 1; i > 0; i--)
        {
            for (var k = 0; k < 3; k++)
            {
                var u = k / 3f;
                var x = _sim.BodyX(i) + (_sim.BodyX(i - 1) - _sim.BodyX(i)) * u;
                var y = _sim.BodyY(i) + (_sim.BodyY(i - 1) - _sim.BodyY(i)) * u;
                var f = (i - u) / (n - 1);
                draw(origin.X + x, origin.Y + y, Radius(f), f, i);
            }
        }

        draw(origin.X + _sim.HeadX, origin.Y + _sim.HeadY, Radius(0f), 0f, 0);
    }

    private (float X, float Y) BellyNormal(int i)
    {
        var a = Math.Max(0, i - 1);
        var b = Math.Min(ElectricEelSim.Segments - 1, i + 1);
        var dx = _sim.BodyX(a) - _sim.BodyX(b);
        var dy = _sim.BodyY(a) - _sim.BodyY(b);
        var len = MathF.Max(0.001f, MathF.Sqrt(dx * dx + dy * dy));
        var nx = -dy / len;
        var ny = dx / len;
        return ny < 0f ? (-nx, -ny) : (nx, ny);
    }

    /// <summary>One slice of body, lit from above: dark olive back, near-black flank, orange throat.</summary>
    private void BodyDisc(SpriteBatch sb, float cx, float cy, float r, float f)
    {
        var ri = (int)MathF.Ceiling(r);
        var throat = f < 0.2f;
        for (var dy = -ri; dy <= ri; dy++)
        {
            var half = MathF.Sqrt(MathF.Max(0f, r * r - dy * dy));
            if (half < 0.5f)
                continue;
            var v = dy / MathF.Max(1f, r);
            var c = v < -0.6f ? "olive" : v < 0.15f ? "mossdark" : throat && v > 0.3f ? (v > 0.75f ? "amber" : "saffron") : v < 0.7f ? "pinedark" : "void";
            var x0 = (int)MathF.Round(cx - half);
            var x1 = (int)MathF.Round(cx + half);
            sb.Draw(_pixel, new Rectangle(x0, (int)MathF.Round(cy + dy), Math.Max(1, x1 - x0), 1), Palette.Named(c));
        }
    }

    private void Disc(SpriteBatch sb, float cx, float cy, float r, Color c)
    {
        var ri = (int)MathF.Ceiling(r);
        for (var dy = -ri; dy <= ri; dy++)
        {
            var half = MathF.Sqrt(MathF.Max(0f, r * r - dy * dy));
            if (half < 0.5f)
                continue;
            var x0 = (int)MathF.Round(cx - half);
            var x1 = (int)MathF.Round(cx + half);
            sb.Draw(_pixel, new Rectangle(x0, (int)MathF.Round(cy + dy), Math.Max(1, x1 - x0), 1), c);
        }
    }

    // ------------------------------------------------------------------ sparks and bubbles

    public void DrawFront(SpriteBatch sb, Point origin)
    {
        var zap = _sim.Zap;
        if (zap > 0f)
        {
            // the water flickers, and jagged arcs jump off the body
            var flicker = 0.5f + 0.5f * MathF.Sin(_sim.Time * 60f);
            sb.Draw(_pixel, new Rectangle(origin.X, origin.Y, _glass.Width, _glass.Height), Palette.Named("neoncyan") * (0.05f * zap * flicker));
            var frame = (uint)(_sim.Time * 20f);
            var arcs = 3 + (int)(zap * 9f);
            for (var a = 0; a < arcs; a++)
            {
                var h = StableHash.Mix(frame, (uint)a, 5u);
                var i = 1 + (int)(h % (ElectricEelSim.Segments - 3));
                var ang = (h >> 8) % 628 / 100f;
                var len = 7f + ((h >> 4) % 12) * (0.4f + zap);
                Arc(sb, origin.X + _sim.BodyX(i), origin.Y + _sim.BodyY(i), ang, len, h, zap);
            }
        }

        var rim = Palette.Named("frost");
        foreach (var b in _sim.Bubbles)
        {
            var x = origin.X + (int)b.X;
            var y = origin.Y + (int)b.Y;
            var a = b.Alpha;
            if (b.Radius < 1.5f)
            {
                sb.Draw(_pixel, new Rectangle(x, y, 1, 1), rim * (0.8f * a));
                continue;
            }

            sb.Draw(_pixel, new Rectangle(x, y - 1, 2, 1), rim * (0.7f * a));
            sb.Draw(_pixel, new Rectangle(x - 1, y, 1, 2), rim * (0.7f * a));
            sb.Draw(_pixel, new Rectangle(x + 2, y, 1, 2), rim * (0.45f * a));
            sb.Draw(_pixel, new Rectangle(x, y + 2, 2, 1), rim * (0.45f * a));
            sb.Draw(_pixel, new Rectangle(x, y, 1, 1), Palette.Named("white") * (0.9f * a));
        }
    }

    private void Arc(SpriteBatch sb, float x, float y, float ang, float len, uint seed, float zap)
    {
        var core = Palette.Named((seed & 3) == 0 ? "signalyellow" : "white");
        var glow = Palette.Named("neoncyan");
        var steps = Math.Max(3, (int)(len / 2.5f));
        var dx = MathF.Cos(ang);
        var dy = MathF.Sin(ang);
        for (var s = 0; s < steps; s++)
        {
            var jitter = ((StableHash.Mix(seed, (uint)s) % 5) - 2f) * 0.9f;
            var nx = x + dx * 2.5f - dy * jitter;
            var ny = y + dy * 2.5f + dx * jitter;
            Line(sb, x, y, nx, ny, glow * (0.5f * zap), 1);
            Line(sb, x, y, nx, ny, core * zap, 0);
            x = nx;
            y = ny;
        }
    }

    private void Line(SpriteBatch sb, float x0, float y0, float x1, float y1, Color c, int grow)
    {
        var n = (int)MathF.Max(MathF.Abs(x1 - x0), MathF.Abs(y1 - y0)) + 1;
        for (var k = 0; k <= n; k++)
        {
            var x = (int)MathF.Round(x0 + (x1 - x0) * k / n);
            var y = (int)MathF.Round(y0 + (y1 - y0) * k / n);
            sb.Draw(_pixel, new Rectangle(x - grow, y - grow, 1 + grow * 2, 1 + grow * 2), c);
        }
    }

    // ------------------------------------------------------------------ bulbs and the voltmeter

    public void DrawGallery(SpriteBatch sb)
    {
        var (wireY, x0, x1) = AquariumLayout.BulbWire;
        var level = Math.Clamp(_sim.Volts / (_sim.MaxVolts * 0.75f), 0f, 1f);
        var count = _bulbOrder.Length;
        var lit = level * count;

        float WireY(float x) => wireY + MathF.Abs(MathF.Sin((x - x0) / (x1 - x0) * MathF.PI * 2f)) * 7f;
        for (var x = x0; x <= x1; x++)
            sb.Draw(_pixel, new Rectangle(x, (int)WireY(x), 1, 1), Palette.Named("coal"));

        for (var b = 0; b < count; b++)
        {
            var x = x0 + 8 + b * BulbStep;
            var y = (int)WireY(x) + 1;
            var rank = Array.IndexOf(_bulbOrder, b);
            // idle: a faint glimmer from the eel's weak sensing pulses; a discharge lights them up
            var glow = Math.Clamp(lit - rank, 0f, 1f);
            glow = MathF.Max(glow, MathF.Max(0f, _sim.Volts - 2f) / 40f * (0.5f + 0.5f * MathF.Sin(_sim.Time * 7f + b * 2.1f)));
            var on = Palette.Named(BulbLit[b % BulbLit.Length]);
            var off = Palette.Named(BulbDark[b % BulbDark.Length]);
            sb.Draw(_pixel, new Rectangle(x, y, 2, 2), Palette.Named("graphite"));                // socket
            sb.Draw(_pixel, new Rectangle(x - 1, y + 2, 4, 4), off);
            sb.Draw(_pixel, new Rectangle(x, y + 6, 2, 1), off);
            if (glow <= 0.02f)
                continue;
            sb.Draw(_pixel, new Rectangle(x - 3, y, 8, 9), on * (0.18f * glow));                  // halo
            sb.Draw(_pixel, new Rectangle(x - 1, y + 2, 4, 4), on * glow);
            sb.Draw(_pixel, new Rectangle(x, y + 6, 2, 1), on * glow);
            sb.Draw(_pixel, new Rectangle(x, y + 3, 1, 1), Palette.Named("white") * glow);
        }

        // the needle
        var m = AquariumLayout.Voltmeter;
        var pivot = new Vector2(m.X + 5 + (m.Width - 10) / 2f, m.Y + 14 + 40 - 5);
        var ang = MathF.PI * (1f - Math.Clamp(_sim.Volts / _sim.MaxVolts, 0f, 1f));
        var red = Palette.Named("signalred");
        for (var k = 2; k < 25; k++)
            Px(sb, pivot.X + MathF.Cos(ang) * k, pivot.Y - MathF.Sin(ang) * k, red);
        var peak = MathF.PI * (1f - Math.Clamp(_sim.PeakVolts / _sim.MaxVolts, 0f, 1f));
        for (var k = 20; k < 26; k++)
            Px(sb, pivot.X + MathF.Cos(peak) * k, pivot.Y - MathF.Sin(peak) * k, Palette.Named("maroon"));
        sb.Draw(_pixel, new Rectangle((int)pivot.X - 1, (int)pivot.Y - 1, 3, 3), Palette.Named("coal"));
    }

    public void DrawText(in UiText t)
    {
        var m = AquariumLayout.Voltmeter;
        t.Draw(_catalog.Text("volts_title"), m.Center.X, m.Y + 4f, 6f, Palette.Named("silver"), TextAlign.Center, shadow: false);
        var readout = new Rectangle(m.X + 8, m.Y + 14 + 40 + 6, m.Width - 16, 16);
        var zapping = _sim.Zapping;
        t.Draw($"{_sim.Volts:0} V", readout.Right - 3, readout.Y + 3.5f, 9f,
            Palette.Named(zapping ? "signalyellow" : "neongreen"), TextAlign.Right, shadow: false);
        if (_lastZapAge < 6f)
        {
            var line = string.Format(System.Globalization.CultureInfo.InvariantCulture, _catalog.Text("volts_zap"), _lastZap);
            t.Draw(line, m.Center.X, readout.Bottom + 3f, 6f, Palette.Named(_lastZapAge < 0.8f ? "signalyellow" : "honey"), TextAlign.Center);
        }
        else
        {
            t.Draw(_catalog.Text("volts_idle"), m.Center.X, readout.Bottom + 3f, 6f, Palette.Named("tan"), TextAlign.Center);
        }
    }

    private void Px(SpriteBatch sb, float x, float y, Color c) =>
        sb.Draw(_pixel, new Rectangle((int)MathF.Round(x), (int)MathF.Round(y), 1, 1), c);
}
