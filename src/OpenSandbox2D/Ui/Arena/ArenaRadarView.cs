using OpenSandbox2D.Arena;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Arena;

/// <summary>
/// 68x68 top-left Corner Tactical Radar (hidden in Hardcore mode).
/// Displays the Arena map thumbnail, viewer position arrow, allied dots, fading red
/// unsuppressed gunfire pings, UAV Recon sweeps, and Mortar Strike danger rings.
/// </summary>
public sealed class ArenaRadarView
{
    private static readonly Rectangle Box = new(8, 8, 68, 68);
    private readonly UiPainter _paint;
    private readonly Dictionary<string, Texture2D> _mapCache = new(StringComparer.OrdinalIgnoreCase);
    private float _pulseTime;

    public ArenaRadarView(UiPainter paint)
    {
        _paint = paint;
    }

    public void Tick(float dt) => _pulseTime += dt;

    public void DrawPixels(SpriteBatch sb, ArenaMatchState match, TileMap map, int localSimId)
    {
        if (!match.Config.ShowRadar || match.Phase == ArenaMatchPhase.PostMatch)
            return;

        if (!_mapCache.TryGetValue(map.Id, out var thumb))
        {
            thumb = BuildMapTexture(sb.GraphicsDevice, map);
            _mapCache[map.Id] = thumb;
        }

        using var seeThrough = ArenaHudStyle.Translucent(_paint);
        _paint.Panel(sb, Box, PanelStyle.Plaque);

        var inner = UiPainter.Inset(Box, 3);
        sb.Draw(thumb, inner, Color.White * (0.88f * _paint.Alpha));

        float sx = inner.Width / (float)Math.Max(1, map.PixelWidth);
        float sy = inner.Height / (float)Math.Max(1, map.PixelHeight);

        Point ToRadar(float wx, float wy) => new(
            inner.X + Math.Clamp((int)MathF.Round(wx * sx), 1, inner.Width - 2),
            inner.Y + Math.Clamp((int)MathF.Round(wy * sy), 1, inner.Height - 2));

        var viewer = match.FindPlayer(localSimId);
        bool uavActive = viewer is not null && match.Streaks.HasUavFor(viewer.Key, viewer.Team, match.Config.IsTeamMode);

        // UAV sweeping scanline
        if (uavActive)
        {
            int scanY = inner.Y + (int)((_pulseTime * 42f) % inner.Height);
            _paint.Rect(sb, inner.X, scanY, inner.Width, 1, Palette.Named("sky") * 0.65f);
        }

        // Mortar warning zones
        foreach (var mortar in match.Streaks.ActiveMortars)
        {
            var pt = ToRadar(mortar.CenterX, mortar.CenterY);
            int rad = Math.Max(4, (int)MathF.Round(mortar.Radius * sx));
            float blink = 0.45f + 0.45f * MathF.Sin(_pulseTime * 14f);
            _paint.Rect(sb, pt.X - rad, pt.Y - rad, rad * 2, rad * 2, Palette.Named("coral") * (blink * 0.35f));
            _paint.Outline(sb, new Rectangle(pt.X - rad, pt.Y - rad, rad * 2, rad * 2), Palette.Named("coral") * blink);
        }

        // Allied dots (TDM)
        if (match.Config.IsTeamMode && viewer is not null)
        {
            foreach (var c in match.Combatants)
            {
                if (!c.Alive || c.Key == viewer.Key || c.Team != viewer.Team)
                    continue;
                var pt = ToRadar(c.X, c.Y);
                _paint.Rect(sb, pt.X - 1, pt.Y - 1, 3, 3, Palette.Named("sky"));
            }
        }

        // Red pings (gunshots + UAV sweeps)
        foreach (var ping in match.Radar.Pings)
        {
            if (viewer is not null && string.Equals(ping.ShooterKey, viewer.Key, StringComparison.OrdinalIgnoreCase))
                continue;
            float fade = Math.Clamp(1f - ping.Age / Math.Max(0.01f, ping.Duration), 0.15f, 1f);
            var pt = ToRadar(ping.X, ping.Y);
            Color col = ping.FromUav ? Palette.Named("coral") * fade : Palette.Named("crimson") * fade;
            _paint.Rect(sb, pt.X - 2, pt.Y - 2, 4, 4, col * 0.45f);
            _paint.Rect(sb, pt.X - 1, pt.Y - 1, 2, 2, Palette.Named("coral") * fade);
        }

        // Local viewer bright dot
        if (viewer is not null && viewer.Alive)
        {
            var pt = ToRadar(viewer.X, viewer.Y);
            _paint.Rect(sb, pt.X - 2, pt.Y - 2, 4, 4, Palette.Black);
            _paint.Rect(sb, pt.X - 1, pt.Y - 1, 2, 2, Palette.White);
        }

        _paint.Outline(sb, Box, uavActive ? Palette.Named("sky") : Palette.Named("gunmetal"));
    }

    public void DrawText(in UiText t, ArenaMatchState match, int localSimId)
    {
        if (!match.Config.ShowRadar || match.Phase == ArenaMatchPhase.PostMatch)
            return;

        var viewer = match.FindPlayer(localSimId);
        bool uavActive = viewer is not null && match.Streaks.HasUavFor(viewer.Key, viewer.Team, match.Config.IsTeamMode);
        if (uavActive)
            t.Draw("UAV ONLINE", Box.Center.X, Box.Bottom + 2, HudLayout.Tiny, Palette.Named("sky"), TextAlign.Center);
    }

    /// <summary>Bakes a crisp 1px-per-tile tactical map texture strictly from Palette colors.</summary>
    public static Texture2D BuildMapTexture(GraphicsDevice gd, TileMap map)
    {
        var tex = new Texture2D(gd, Math.Max(1, map.Width), Math.Max(1, map.Height));
        var data = new Color[tex.Width * tex.Height];
        var wallCol = Palette.Named("graphite");
        var floorCol = Palette.Named("slate");
        var grassCol = Palette.Named("olive");
        var roadCol = Palette.Named("gunmetal");
        var coverCol = Palette.Named("tan");

        for (int y = 0; y < tex.Height; y++)
        {
            for (int x = 0; x < tex.Width; x++)
            {
                if (map.IsBlocked(x, y))
                {
                    data[y * tex.Width + x] = wallCol;
                    continue;
                }
                var key = TileColors.KeyForId(map.TileAt(x, y)) ?? "";
                data[y * tex.Width + x] = key.Contains("grass", StringComparison.OrdinalIgnoreCase)
                    ? grassCol
                    : key.Contains("asphalt", StringComparison.OrdinalIgnoreCase) || key.Contains("road", StringComparison.OrdinalIgnoreCase)
                        ? roadCol
                        : floorCol;
            }
        }

        // Mark solid cover props onto the tactical radar
        foreach (var box in map.SolidBoxes)
        {
            int tx = Math.Clamp((int)((box.X + box.W * 0.5f) / map.TileSize), 0, tex.Width - 1);
            int ty = Math.Clamp((int)((box.Y + box.H * 0.5f) / map.TileSize), 0, tex.Height - 1);
            data[ty * tex.Width + tx] = coverCol;
        }

        tex.SetData(data);
        return tex;
    }
}
