using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>
/// The tracked objective in the world: a bobbing pin over the spot (or the door that leads there),
/// or, when it is off screen, an arrow on the screen edge pointing the way.
/// </summary>
public sealed class ObjectiveMarkerView
{
    // Keep the edge arrow clear of the status plaques (top left) and the hotbar (bottom).
    private static readonly Rectangle Edge = new(14, 16, HudLayout.W - 28, HudLayout.HotbarY - 30);

    // 7×7 arrow heads pointing east and north-east; the other six directions are mirrors.
    private static readonly string[] East =
    {
        "..#....",
        "..##...",
        "###.#..",
        "###..#.",
        "###.#..",
        "..##...",
        "..#...."
    };

    private static readonly string[] NorthEast =
    {
        ".######",
        "..#...#",
        "...#..#",
        "....#.#",
        "...####",
        "..###.#",
        ".###..."
    };

    private readonly UiPainter _paint;
    private readonly UiText _measure;
    private float _time;

    public ObjectiveMarkerView(UiPainter paint, UiText measure)
    {
        _paint = paint;
        _measure = measure;
    }

    public void Update(float dt) => _time += dt;

    private static bool Has(HudState s) => s.MarkerX is not null && s.MarkerY is not null;

    private static bool OnScreen(Vector2 p) => p.X >= 6 && p.X < HudLayout.W - 6 && p.Y >= 18 && p.Y < HudLayout.H - 6;

    private (Vector2 Pin, bool OnScreen, Vector2 Dir) Layout(HudState s)
    {
        var ground = new Vector2(s.MarkerX!.Value, s.MarkerY!.Value);
        var bob = MathF.Round(MathF.Sin(_time * 3.2f) * 1.5f);
        var pin = new Vector2(MathF.Round(ground.X), MathF.Round(ground.Y - s.MarkerLift + bob));
        if (OnScreen(pin))
            return (pin, true, Vector2.Zero);

        var center = new Vector2(HudLayout.W / 2f, HudLayout.H / 2f);
        var d = ground - center;
        if (d.LengthSquared() < 1f)
            d = new Vector2(0, -1);
        // Push the centre→target ray out to the edge rectangle.
        var tx = d.X == 0 ? float.MaxValue : ((d.X > 0 ? Edge.Right : Edge.X) - center.X) / d.X;
        var ty = d.Y == 0 ? float.MaxValue : ((d.Y > 0 ? Edge.Bottom : Edge.Y) - center.Y) / d.Y;
        var at = center + d * MathF.Min(tx, ty);
        return (new Vector2(MathF.Round(at.X), MathF.Round(at.Y)), false, Vector2.Normalize(d));
    }

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        if (!Has(s))
            return;
        var (p, on, dir) = Layout(s);
        var x = (int)p.X;
        var y = (int)p.Y;
        if (on)
        {
            // Shadow dot on the ground, then the pin floating above it.
            _paint.Rect(sb, (int)s.MarkerX!.Value - 2, (int)s.MarkerY!.Value - 1, 5, 2, Palette.Black * 0.35f);
            Pin(sb, x, y);
            return;
        }

        var pulse = 0.75f + 0.25f * MathF.Sin(_time * 5f);
        _paint.Rect(sb, x - 7, y - 7, 15, 15, Palette.Black * 0.35f);
        Arrow(sb, x - 3 + (int)MathF.Round(dir.X * 3), y - 3 + (int)MathF.Round(dir.Y * 3), dir, Palette.Named("crimson") * pulse);
    }

    private void Pin(SpriteBatch sb, int x, int y)
    {
        var coal = Palette.Named("coal");
        _paint.Rect(sb, x - 3, y - 12, 7, 7, coal);
        _paint.Rect(sb, x - 4, y - 11, 9, 5, coal);
        _paint.Rect(sb, x - 2, y - 11, 5, 5, Palette.Named("crimson"));
        _paint.Rect(sb, x - 3, y - 10, 7, 3, Palette.Named("crimson"));
        _paint.Rect(sb, x - 2, y - 11, 2, 1, Palette.Named("pink"));
        _paint.Rect(sb, x - 2, y - 10, 1, 1, Palette.Named("pink"));
        _paint.Rect(sb, x - 2, y - 7, 5, 1, Palette.Named("maroon"));
        _paint.Rect(sb, x - 1, y - 5, 3, 5, coal);
        _paint.Rect(sb, x, y - 5, 1, 5, Palette.Named("paper"));
    }

    private void Arrow(SpriteBatch sb, int x, int y, Vector2 dir, Color color)
    {
        // Eight directions: east-like rows from East, diagonals from NorthEast, mirrored as needed.
        var angle = MathF.Atan2(dir.Y, dir.X);
        var octant = (int)MathF.Round(angle / (MathF.PI / 4f));
        octant = (octant + 8) % 8; // 0=E 1=SE 2=S 3=SW 4=W 5=NW 6=N 7=NE
        var diagonal = octant % 2 == 1;
        var art = diagonal ? NorthEast : East;
        var coal = Palette.Named("coal");
        for (var r = 0; r < 7; r++)
        for (var c = 0; c < 7; c++)
        {
            if (art[r][c] != '#')
                continue;
            var (px, py) = Orient(c, r, octant);
            _paint.Rect(sb, x + px - 1, y + py, 1, 1, coal);
            _paint.Rect(sb, x + px + 1, y + py, 1, 1, coal);
            _paint.Rect(sb, x + px, y + py - 1, 1, 1, coal);
            _paint.Rect(sb, x + px, y + py + 1, 1, 1, coal);
        }

        for (var r = 0; r < 7; r++)
        for (var c = 0; c < 7; c++)
        {
            if (art[r][c] != '#')
                continue;
            var (px, py) = Orient(c, r, octant);
            _paint.Rect(sb, x + px, y + py, 1, 1, color);
        }
    }

    /// <summary>Map a cell of the east / north-east art to the wanted octant.</summary>
    private static (int X, int Y) Orient(int c, int r, int octant) => octant switch
    {
        0 => (c, r), // E
        4 => (6 - c, r), // W
        2 => (r, c), // S: transpose east
        6 => (r, 6 - c), // N
        7 => (c, r), // NE
        5 => (6 - c, r), // NW
        1 => (c, 6 - r), // SE
        3 => (6 - c, 6 - r), // SW
        _ => (c, r)
    };

    public void DrawText(in UiText t, HudState s)
    {
        if (!Has(s) || string.IsNullOrWhiteSpace(s.MarkerLabelEn))
            return;
        var (p, on, dir) = Layout(s);
        if (on)
        {
            t.Draw(s.MarkerLabelEn!, p.X + 0.5f, p.Y - 20f, HudLayout.Tiny + 0.5f, Palette.Paper, TextAlign.Center);
            return;
        }

        // Caption on the inner side of the arrow so it never leaves the screen.
        var w = _measure.Measure(s.MarkerLabelEn!, HudLayout.Tiny + 0.5f);
        var lx = Math.Clamp(p.X - dir.X * 12f, 6f + w / 2f, HudLayout.W - 6f - w / 2f);
        var ly = Math.Clamp(p.Y - dir.Y * 12f - 3f, 18f, HudLayout.HotbarY - 16f);
        t.Draw(s.MarkerLabelEn!, lx, ly, HudLayout.Tiny + 0.5f, Palette.Paper, TextAlign.Center);
    }
}
