using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>
/// A garden eel colony: burrow mouths in the sand and thin eels standing up out of them like
/// question marks, leaning with the current, snapping at plankton, sinking out of sight when
/// someone taps the glass and peeking back up a little at a time.
/// </summary>
public sealed class GardenEelFeature : ITankFeature
{
    private readonly GardenEelSim _sim;
    private readonly Texture2D _pixel;

    public GardenEelFeature(GardenEelSim sim, SpriteFactory sprites)
    {
        _sim = sim;
        _pixel = sprites.WhitePixel;
    }

    public Vector2? Focus
    {
        get
        {
            // a front-row eel standing well out, nearest the middle of the tank
            GardenEel? best = null;
            foreach (var e in _sim.Eels)
            {
                if (e.Row == 2 && e.Out > 0.8f && (best is null || MathF.Abs(e.X - _sim.Width / 2f) < MathF.Abs(best.X - _sim.Width / 2f)))
                    best = e;
            }

            if (best is null)
                return null;
            _sim.PointAt(best, 0.85f, out var x, out var y);
            return new Vector2(x, y);
        }
    }

    public void Update(float dt) => _sim.Update(dt);

    public void Tap(float x, float y) => _sim.Startle(x, y);

    public void Point(float x, float y)
    {
    }

    public string? HoverAt(float x, float y, out Rectangle bounds)
    {
        bounds = Rectangle.Empty;
        var e = _sim.HitTest(x, y);
        if (e is null)
            return null;
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (var k = 0; k <= 8; k++)
        {
            _sim.PointAt(e, k / 8f, out var px, out var py);
            x0 = MathF.Min(x0, px);
            x1 = MathF.Max(x1, px);
            y0 = MathF.Min(y0, py);
            y1 = MathF.Max(y1, py);
        }

        bounds = new Rectangle((int)x0 - 4, (int)y0 - 4, (int)(x1 - x0) + 9, (int)(y1 - y0) + 7);
        return e.LabelWithName;
    }

    public void DrawMiddle(SpriteBatch sb, Point origin)
    {
        foreach (var e in _sim.Eels)
        {
            Burrow(sb, origin, e);
            if (e.Out > 0.02f)
                Eel(sb, origin, e);
        }

        var t = _sim.Time;
        foreach (var p in _sim.Plankton)
        {
            var a = 0.45f + 0.3f * MathF.Sin(t * 2.3f + p.Wobble * 3f);
            Px(sb, origin.X + p.X, origin.Y + p.Y, Palette.Named(p.Wobble > 3f ? "ivory" : "frost") * a);
        }
    }

    public void DrawFront(SpriteBatch sb, Point origin)
    {
    }

    public void DrawGallery(SpriteBatch sb)
    {
    }

    public void DrawText(in UiText t)
    {
    }

    private void Burrow(SpriteBatch sb, Point origin, GardenEel e)
    {
        var x = origin.X + (int)MathF.Round(e.X);
        var y = origin.Y + (int)MathF.Round(e.BaseY);
        var w = e.Row == 0 ? 3 : 4;
        sb.Draw(_pixel, new Rectangle(x - w / 2 - 1, y - 1, w + 2, 1), Palette.Named("cream") * 0.8f);   // the little rim of sand
        sb.Draw(_pixel, new Rectangle(x - w / 2, y, w, 1), Palette.Named("umber"));
        sb.Draw(_pixel, new Rectangle(x - w / 2 + 1, y + 1, w - 2, 1), Palette.Named("tan"));
    }

    private void Eel(SpriteBatch sb, Point origin, GardenEel e)
    {
        var visible = e.Length * e.Out;
        var steps = Math.Max(2, (int)MathF.Ceiling(visible * 1.3f));
        var thick = e.Row == 0 ? 2 : 3;
        var spotted = e.Look != "splendid";
        var (light, mid, dark) = spotted ? ("white", "ivory", "bone") : ("saffron", "amber", "burntorange");
        var seed = (uint)(e.Index * 7919 + 13);

        for (var k = 0; k <= steps; k++)
        {
            var s = k / (float)steps;
            _sim.PointAt(e, s, out var px, out var py);
            var x = origin.X + (int)MathF.Round(px);
            var y = origin.Y + (int)MathF.Round(py);
            // distance from the head along the body, so the pattern stays put as the eel rises
            var fromHead = (int)((1f - s) * visible);
            string c = mid;
            if (spotted)
            {
                if (StableHash.Mix((uint)fromHead / 2, seed) % 100 < 22)
                    c = "coal";
            }
            else if ((fromHead / 3) % 3 == 0)
            {
                c = "cream";
            }

            var left = x - thick / 2;
            sb.Draw(_pixel, new Rectangle(left, y, 1, 1), Palette.Named(light));
            sb.Draw(_pixel, new Rectangle(left + 1, y, thick - 1, 1), Palette.Named(c));
            if (thick > 2)
                sb.Draw(_pixel, new Rectangle(left + thick - 1, y, 1, 1), Palette.Named(c == mid ? dark : c));
        }

        // the head: a touch wider, a big dark eye facing into the current, a blunt snout
        _sim.PointAt(e, 1f, out var hx, out var hy);
        var ix = origin.X + (int)MathF.Round(hx);
        var iy = origin.Y + (int)MathF.Round(hy);
        var f = e.Facing;
        sb.Draw(_pixel, new Rectangle(ix - 1, iy - 1, 3, 2), Palette.Named(mid));
        sb.Draw(_pixel, new Rectangle(ix + f * 2, iy, 1, 1), Palette.Named(dark));
        sb.Draw(_pixel, new Rectangle(ix + f, iy - 1, 1, 1), Palette.Named("void"));
        if (thick > 2)
            sb.Draw(_pixel, new Rectangle(ix - f, iy - 2, 1, 1), Palette.Named(light));
    }

    private void Px(SpriteBatch sb, float x, float y, Color c) =>
        sb.Draw(_pixel, new Rectangle((int)MathF.Round(x), (int)MathF.Round(y), 1, 1), c);
}
