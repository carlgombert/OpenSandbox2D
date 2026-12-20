using OpenSandbox2D.Arena;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Arena;

/// <summary>
/// The Battle Royale map: the deploy screen (click where to land), the full map on M (storm circles, place
/// names, gunfire), and the baked map texture the minimap reuses.
/// </summary>
public sealed class RoyaleMapView
{
    /// <summary>Map frame on screen (square, left of the side panel).</summary>
    public static readonly Rectangle Frame = new(HudLayout.W / 2 - 150, 18, 234, 234);
    private static readonly Rectangle Side = new(HudLayout.W / 2 + 92, 18, 128, 234);

    private readonly UiPainter _paint;
    private Texture2D? _tex;
    private string _texId = "";
    private float _hoverX = -1f, _hoverY = -1f;

    public RoyaleMapView(UiPainter paint) => _paint = paint;

    public Rectangle Inner => UiPainter.Inset(Frame, 4);

    /// <summary>Tile colours straight from the map, walls and roofs darkened, water and roads kept readable.</summary>
    public Texture2D TextureFor(GraphicsDevice gd, TileMap map)
    {
        if (_tex is not null && _texId == map.Id)
            return _tex;
        _tex?.Dispose();
        var tex = new Texture2D(gd, Math.Max(1, map.Width), Math.Max(1, map.Height));
        var data = new Color[tex.Width * tex.Height];
        var wall = Palette.Named("graphite");
        for (int y = 0; y < tex.Height; y++)
        {
            for (int x = 0; x < tex.Width; x++)
            {
                var c = TileColors.ForId(map.TileAt(x, y));
                if (map.IsBlocked(x, y))
                {
                    var key = TileColors.KeyForId(map.TileAt(x, y)) ?? "";
                    c = key.Contains("water", StringComparison.OrdinalIgnoreCase) ? c : Color.Lerp(c, wall, 0.65f);
                }
                data[y * tex.Width + x] = c;
            }
        }
        tex.SetData(data);
        _tex = tex;
        _texId = map.Id;
        return tex;
    }

    public (float X, float Y) ToWorld(Rectangle inner, TileMap map, float sx, float sy) =>
        ((sx - inner.X) / inner.Width * map.PixelWidth, (sy - inner.Y) / inner.Height * map.PixelHeight);

    public static Point ToScreen(Rectangle inner, TileMap map, float wx, float wy) => new(
        inner.X + (int)MathF.Round(wx / Math.Max(1, map.PixelWidth) * inner.Width),
        inner.Y + (int)MathF.Round(wy / Math.Max(1, map.PixelHeight) * inner.Height));

    /// <summary>Deploy screen: a click inside the map picks the landing spot.</summary>
    public bool HandleDeployInput(in UiInput ui, TileMap map, out float wx, out float wy)
    {
        var inner = Inner;
        wx = wy = 0f;
        _hoverX = _hoverY = -1f;
        if (!ui.Over(inner))
            return false;
        (_hoverX, _hoverY) = ToWorld(inner, map, ui.X, ui.Y);
        if (!ui.Click)
            return false;
        (wx, wy) = (_hoverX, _hoverY);
        return true;
    }

    public void DrawPixels(SpriteBatch sb, ArenaMatchState match, TileMap map, int localSimId, bool deploy, float clock)
    {
        var royale = match.Royale!;
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * (deploy ? 0.82f : 0.6f));
        _paint.Panel(sb, Frame, PanelStyle.Plaque);
        var inner = Inner;
        sb.Draw(TextureFor(sb.GraphicsDevice, map), inner, Color.White);

        DrawStorm(sb, royale.Storm, map, inner, deploy);

        // Places worth landing at: a soft disc under each name.
        foreach (var poi in royale.Map.Pois)
        {
            var p = ToScreen(inner, map, poi.X * map.TileSize, poi.Y * map.TileSize);
            _paint.Rect(sb, p.X - 1, p.Y - 1, 3, 3, Palette.Named("paper") * 0.9f);
        }

        var viewer = match.FindPlayer(localSimId);
        if (deploy)
        {
            // Everyone's picks that this player can see: their own, and other humans'.
            foreach (var c in match.Combatants)
            {
                if (c.IsBot || c.Royale is not { HasLandingPick: true } k)
                    continue;
                bool mine = viewer is not null && c.Key == viewer.Key;
                var p = ToScreen(inner, map, k.LandingX, k.LandingY);
                DrawPin(sb, p, mine ? Palette.Gold : Palette.Named("neoncyan"), clock);
            }
            if (_hoverX >= 0f)
            {
                var h = ToScreen(inner, map, _hoverX, _hoverY);
                _paint.Rect(sb, h.X - 4, h.Y, 9, 1, Palette.White * 0.8f);
                _paint.Rect(sb, h.X, h.Y - 4, 1, 9, Palette.White * 0.8f);
            }
        }
        else
        {
            foreach (var ping in match.Radar.Pings)
            {
                if (viewer is not null && string.Equals(ping.ShooterKey, viewer.Key, StringComparison.OrdinalIgnoreCase))
                    continue;
                float fade = Math.Clamp(1f - ping.Age / Math.Max(0.01f, ping.Duration), 0.2f, 1f);
                var p = ToScreen(inner, map, ping.X, ping.Y);
                _paint.Rect(sb, p.X - 2, p.Y - 2, 5, 5, Palette.Named("signalred") * (0.35f * fade));
                _paint.Rect(sb, p.X - 1, p.Y - 1, 3, 3, Palette.Named("coral") * fade);
            }
            if (viewer is { Alive: true })
            {
                var p = ToScreen(inner, map, viewer.X, viewer.Y);
                _paint.Rect(sb, p.X - 2, p.Y - 2, 5, 5, Palette.Black);
                _paint.Rect(sb, p.X - 1, p.Y - 1, 3, 3, Palette.Gold);
            }
        }

        _paint.Outline(sb, inner, Palette.Named("coal"));
        _paint.Panel(sb, Side, PanelStyle.Plaque);
        _paint.Rect(sb, Side.X + 2, Side.Y + 1, Side.Width - 4, 2, deploy ? Palette.Gold : Palette.Named("violet"));
        if (deploy)
        {
            float left = Math.Clamp(match.PhaseTimer / Math.Max(1f, royale.Catalog.DeploySeconds), 0f, 1f);
            var bar = new Rectangle(Side.X + 10, Side.Y + 46, Side.Width - 20, 4);
            _paint.Rect(sb, bar, Palette.Named("night"));
            _paint.Rect(sb, bar.X, bar.Y, (int)(bar.Width * left), bar.Height, Palette.Gold);
        }
    }

    public void DrawText(in UiText t, ArenaMatchState match, TileMap map, int localSimId, bool deploy)
    {
        var royale = match.Royale!;
        var inner = Inner;
        foreach (var poi in royale.Map.Pois)
        {
            var p = ToScreen(inner, map, poi.X * map.TileSize, poi.Y * map.TileSize);
            t.Draw(poi.NameEn.ToUpperInvariant(), p.X, p.Y + 3, HudLayout.Tiny, Palette.Paper, TextAlign.Center);
        }

        float x = Side.X + 10, y = Side.Y + 9;
        var tan = Palette.Named("tan");
        if (deploy)
        {
            t.Draw("CHOOSE WHERE", x, y, HudLayout.Body, Palette.Gold);
            t.Draw("TO LAND", x, y + 10, HudLayout.Body, Palette.Gold);
            int secs = Math.Max(1, (int)MathF.Ceiling(match.PhaseTimer));
            t.Draw($"Deploying in {secs}s", x, y + 25, HudLayout.Small, Palette.Paper);
            var me = match.FindPlayer(localSimId);
            string pick = me?.Royale is { HasLandingPick: true } k
                ? royale.PoiNameAt(k.LandingX, k.LandingY) ?? "Open country"
                : "Click the map";
            t.Draw("LANDING", x, y + 48, HudLayout.Tiny, tan);
            t.Draw(pick, x, y + 57, HudLayout.Small, Palette.Paper);
            if (_hoverX >= 0f)
            {
                t.Draw("UNDER CURSOR", x, y + 74, HudLayout.Tiny, tan);
                t.Draw(royale.PoiNameAt(_hoverX, _hoverY) ?? "Open country", x, y + 83, HudLayout.Small, Palette.Named("fog"));
            }
            t.Draw($"{match.RoyaleFieldSize} FIGHTERS", x, y + 104, HudLayout.Tiny, tan);
            t.Draw("Last one standing wins.", x, y + 114, HudLayout.Tiny, Palette.Paper);
            t.Draw("The storm closes in", x, y + 128, HudLayout.Tiny, Palette.Named("lavender"));
            t.Draw("after the first minute.", x, y + 137, HudLayout.Tiny, Palette.Named("lavender"));
            t.Draw("No pick: a random", x, y + 158, HudLayout.Tiny, Palette.Named("fog"));
            t.Draw("spot is chosen.", x, y + 167, HudLayout.Tiny, Palette.Named("fog"));
        }
        else
        {
            var s = royale.Storm;
            t.Draw("MAP", x, y, HudLayout.Body, Palette.Gold);
            t.Draw(StormLine(s), x, y + 14, HudLayout.Small, Palette.Named("lavender"));
            t.Draw($"{match.RoyaleAliveCount} left of {match.RoyaleFieldSize}", x, y + 28, HudLayout.Small, Palette.Paper);
            var me = match.FindPlayer(localSimId);
            if (me is not null)
            {
                t.Draw("YOU ARE AT", x, y + 46, HudLayout.Tiny, tan);
                t.Draw(royale.PoiNameAt(me.X, me.Y) ?? "Open country", x, y + 55, HudLayout.Small, Palette.Paper);
                float d = s.DistanceOutsideNext(me.X, me.Y);
                if (d > 0f && !s.Closed)
                {
                    t.Draw("TO THE NEXT ZONE", x, y + 72, HudLayout.Tiny, tan);
                    t.Draw($"{(int)(d / map.TileSize)} m", x, y + 81, HudLayout.Small, Palette.Named("coral"));
                }
            }
            t.Draw("White dashes: next zone", x, y + 104, HudLayout.Tiny, Palette.Named("fog"));
            t.Draw("Red: gunfire", x, y + 113, HudLayout.Tiny, Palette.Named("fog"));
            t.Draw("M or Esc to close", x, Side.Bottom - 16, HudLayout.Tiny, Palette.Named("fog"));
        }
    }

    public static string StormLine(RoyaleStorm s)
    {
        if (s.Closed)
            return "Final zone";
        int secs = Math.Max(0, (int)MathF.Ceiling(s.Timer));
        string time = $"{secs / 60}:{secs % 60:00}";
        return s.Shrinking ? $"Zone shrinking {time}" : $"Zone shrinks in {time}";
    }

    private void DrawPin(SpriteBatch sb, Point p, Color c, float clock)
    {
        int bob = (int)MathF.Round(MathF.Sin(clock * 5f) * 1.5f);
        _paint.Rect(sb, p.X - 2, p.Y - 1, 5, 2, Palette.Black * 0.5f);
        _paint.Rect(sb, p.X, p.Y - 8 + bob, 1, 7, Palette.Black);
        _paint.Rect(sb, p.X - 2, p.Y - 12 + bob, 5, 5, Palette.Black);
        _paint.Rect(sb, p.X - 1, p.Y - 11 + bob, 3, 3, c);
    }

    /// <summary>Storm overlay over a map rectangle: violet outside the circle, white dashes for the next one.</summary>
    public void DrawStorm(SpriteBatch sb, RoyaleStorm storm, TileMap map, Rectangle area, bool deploy,
        float worldLeft = 0f, float worldTop = 0f, float worldW = -1f, float worldH = -1f)
    {
        if (worldW <= 0f) worldW = map.PixelWidth;
        if (worldH <= 0f) worldH = map.PixelHeight;
        float sx = area.Width / worldW, sy = area.Height / worldH;
        float cx = area.X + (storm.CenterX - worldLeft) * sx;
        float cy = area.Y + (storm.CenterY - worldTop) * sy;
        float r = storm.Radius * sx;
        var fill = Palette.Named("violet") * 0.42f;
        if (!deploy)
        {
            for (int row = area.Y; row < area.Bottom; row++)
            {
                float dy = row + 0.5f - cy;
                if (MathF.Abs(dy) >= r)
                {
                    _paint.Rect(sb, area.X, row, area.Width, 1, fill);
                    continue;
                }
                float half = MathF.Sqrt(r * r - dy * dy);
                int l = (int)MathF.Round(cx - half), rr = (int)MathF.Round(cx + half);
                if (l > area.X) _paint.Rect(sb, area.X, row, Math.Min(l, area.Right) - area.X, 1, fill);
                if (rr < area.Right) _paint.Rect(sb, Math.Max(rr, area.X), row, area.Right - Math.Max(rr, area.X), 1, fill);
            }
            Circle(sb, area, cx, cy, r, Palette.Named("lavender"), dashed: false);
        }
        if (!storm.Closed && (storm.NextRadius < storm.Radius - 1f))
        {
            float nx = area.X + (storm.NextX - worldLeft) * sx;
            float ny = area.Y + (storm.NextY - worldTop) * sy;
            Circle(sb, area, nx, ny, storm.NextRadius * sx, Palette.White, dashed: true);
        }
    }

    private void Circle(SpriteBatch sb, Rectangle clip, float cx, float cy, float r, Color c, bool dashed)
    {
        if (r < 1f) return;
        int steps = Math.Clamp((int)(r * 6.3f), 24, 720);
        for (int i = 0; i < steps; i++)
        {
            if (dashed && (i / 3) % 2 == 1)
                continue;
            float a = i / (float)steps * MathF.Tau;
            int px = (int)MathF.Round(cx + MathF.Cos(a) * r);
            int py = (int)MathF.Round(cy + MathF.Sin(a) * r);
            if (clip.Contains(px, py))
                _paint.Rect(sb, px, py, 1, 1, c);
        }
    }
}
