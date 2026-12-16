using OpenSandbox2D.Audio;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Story;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>
/// Map tab: a picture of the current map rendered by the world renderer, with you, the doors, the
/// ticket kiosk and every open objective on it. Drag or arrow keys to pan, wheel or +/- to zoom.
/// </summary>
public sealed class MapScreen
{
    private static readonly Rectangle Window = MenuTabs.Window;
    private static readonly Rectangle View = new(48, 47, 384, 170);
    private static readonly Rectangle ZoomOut = new(48, 221, 15, 14);
    private static readonly Rectangle ZoomIn = new(65, 221, 15, 14);
    private static readonly Rectangle CenterMe = new(84, 221, 52, 14);

    /// <summary>Zoom steps: texture divisor and integer upscale. Scale = Up / Div.</summary>
    private static readonly (int Div, int Up)[] Levels = { (8, 1), (6, 1), (4, 1), (3, 1), (2, 1), (1, 1), (1, 2) };

    private readonly UiPainter _paint;
    private readonly UiText _measure;
    private readonly ISfxSink? _sfx;
    private string _mapId = "";
    private int _minLevel;
    private int _level;
    private float _cx, _cy;
    private bool _dragging;
    private float _dragX, _dragY;
    private float _blink;
    private bool _hoverOut, _hoverIn, _hoverMe;
    private string? _tooltip;
    private Vector2 _tooltipAt;
    private string? _pendingFocus;

    public MapScreen(UiPainter paint, UiText measure, ISfxSink? sfx)
    {
        _paint = paint;
        _measure = measure;
        _sfx = sfx;
    }

    private static float Scale(int level) => Levels[level].Up / (float)Levels[level].Div;

    /// <summary>Reset to the whole map, centred on the player (called when the tab is opened).</summary>
    public void Open() => _mapId = "";

    /// <summary>Centre on a mission's marker next frame.</summary>
    public void Focus(string missionId) => _pendingFocus = missionId;

    private void Reset(MenuContext ctx, IMinimapSource map)
    {
        _mapId = ctx.MapId;
        // Smallest zoom that shows the whole map, but never so small it turns to mush.
        _minLevel = 0;
        for (var i = 0; i < Levels.Length; i++)
        {
            if (map.PixelWidth * Scale(i) <= View.Width && map.PixelHeight * Scale(i) <= View.Height)
                _minLevel = i;
        }

        _minLevel = Math.Min(_minLevel, Levels.Length - 2);
        _level = _minLevel;
        _cx = (ctx.PlayerTileX + 0.5f) * ctx.TileSize;
        _cy = (ctx.PlayerTileY + 0.5f) * ctx.TileSize;
        Clamp(map);
    }

    /// <summary>Reset the view when the map changes; false until the picture exists.</summary>
    private bool EnsureMap(MenuContext ctx, out IMinimapSource map)
    {
        map = ctx.Minimap!;
        if (ctx.Minimap is null || ctx.Minimap.PixelWidth == 0)
            return false;
        if (_mapId != ctx.MapId)
            Reset(ctx, map);
        return true;
    }

    private void Clamp(IMinimapSource map)
    {
        var s = Scale(_level);
        _cx = Axis(_cx, map.PixelWidth, View.Width / s);
        _cy = Axis(_cy, map.PixelHeight, View.Height / s);
    }

    private static float Axis(float c, float world, float view) =>
        world <= view ? world / 2f : Math.Clamp(c, view / 2f, world - view / 2f);

    private Vector2 ToScreen(float tileX, float tileY, int tileSize)
    {
        var s = Scale(_level);
        return new Vector2(View.Center.X + (tileX * tileSize - _cx) * s, View.Center.Y + (tileY * tileSize - _cy) * s);
    }

    private void ZoomBy(int step, IMinimapSource map)
    {
        var next = Math.Clamp(_level + step, _minLevel, Levels.Length - 1);
        if (next == _level)
            return;
        _level = next;
        Clamp(map);
        _sfx?.Play(WorldSfx.UiMove);
    }

    // ------------------------------------------------------------------ input

    public void Update(UiInput ui, bool held, MenuContext ctx, float dt)
    {
        _blink += dt;
        _tooltip = null;
        if (!EnsureMap(ctx, out var map))
            return;

        if (_pendingFocus is { } focus)
        {
            _pendingFocus = null;
            if (ctx.Objectives.FirstOrDefault(o => o.MissionId == focus) is { } target)
            {
                _cx = target.Marker.TileX * ctx.TileSize;
                _cy = target.Marker.TileY * ctx.TileSize;
                _level = Math.Max(_level, Math.Min(Levels.Length - 1, _minLevel + 1));
            }
        }

        _hoverOut = ui.Over(ZoomOut) && _level > _minLevel;
        _hoverIn = ui.Over(ZoomIn) && _level < Levels.Length - 1;
        _hoverMe = ui.Over(CenterMe);
        if (ui.Click && _hoverOut)
            ZoomBy(-1, map);
        else if (ui.Click && _hoverIn)
            ZoomBy(1, map);
        if ((ui.Click && _hoverMe) || ui.Confirm)
        {
            _cx = (ctx.PlayerTileX + 0.5f) * ctx.TileSize;
            _cy = (ctx.PlayerTileY + 0.5f) * ctx.TileSize;
            _sfx?.Play(WorldSfx.UiClick);
        }

        if (ui.Wheel != 0 && ui.Over(View))
        {
            // Keep the spot under the pointer still while zooming.
            var s0 = Scale(_level);
            var wx = _cx + (ui.X - View.Center.X) / s0;
            var wy = _cy + (ui.Y - View.Center.Y) / s0;
            ZoomBy(-Math.Sign(ui.Wheel), map);
            var s1 = Scale(_level);
            _cx = wx - (ui.X - View.Center.X) / s1;
            _cy = wy - (ui.Y - View.Center.Y) / s1;
        }

        if (ui.Click && ui.Over(View))
        {
            _dragging = true;
            _dragX = ui.X;
            _dragY = ui.Y;
        }

        if (_dragging)
        {
            if (!held || !ui.Active)
                _dragging = false;
            else
            {
                var s = Scale(_level);
                _cx -= (ui.X - _dragX) / s;
                _cy -= (ui.Y - _dragY) / s;
                _dragX = ui.X;
                _dragY = ui.Y;
            }
        }

        if (ui.NavX != 0 || ui.NavY != 0)
        {
            var s = Scale(_level);
            _cx += ui.NavX * 48 / s;
            _cy += ui.NavY * 48 / s;
        }

        Clamp(map);
        FindTooltip(ui, ctx);
    }

    private void FindTooltip(UiInput ui, MenuContext ctx)
    {
        if (!ui.Over(View) || _dragging)
            return;
        var best = 7f;
        void Try(float tx, float ty, string label)
        {
            var p = ToScreen(tx, ty, ctx.TileSize);
            var d = Vector2.Distance(p, new Vector2(ui.X, ui.Y));
            if (d >= best)
                return;
            best = d;
            _tooltip = label;
            _tooltipAt = p;
        }

        foreach (var pin in ctx.Pins)
            Try(pin.TileX, pin.TileY, pin.LabelEn);
        foreach (var o in ctx.Objectives)
            Try(o.Marker.TileX, o.Marker.TileY, $"{o.TitleEn}: {o.Marker.LabelEn}");
        foreach (var cop in ctx.PoliceBlips)
            Try(cop.TileX, cop.TileY, cop.NameEn);
        Try(ctx.PlayerTileX + 0.5f, ctx.PlayerTileY + 0.5f, "You");
    }

    // ------------------------------------------------------------------ drawing

    public void DrawPixels(SpriteBatch sb, MenuContext ctx)
    {
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.5f);
        _paint.Panel(sb, Window);
        _paint.Header(sb, Window);

        _paint.Rect(sb, View, Palette.Named("soot"));
        if (EnsureMap(ctx, out var map) && map.Get(Levels[_level].Div) is { } tex)
            DrawMap(sb, tex, ctx);

        // Frame over the edges of the picture.
        var frame = UiPainter.Inset(View, -1);
        _paint.Outline(sb, frame, Palette.Named("coal"));
        _paint.Rect(sb, frame.X + 1, frame.Bottom - 1, frame.Width - 1, 1, Palette.Named("gunmetal"));
        _paint.Rect(sb, frame.Right - 1, frame.Y + 1, 1, frame.Height - 1, Palette.Named("gunmetal"));

        _paint.Button(sb, ZoomOut, _level > _minLevel, _hoverOut);
        _paint.Button(sb, ZoomIn, _level < Levels.Length - 1, _hoverIn);
        _paint.Button(sb, CenterMe, true, _hoverMe);

        // Legend swatches.
        var lx = 150;
        PlayerDot(sb, lx + 2, 228, true);
        lx += 32;
        ObjectivePin(sb, lx + 2, 228, true);
        lx += 36;
        DoorMark(sb, lx + 2, 228);
        lx += 34;
        TrainMark(sb, lx + 2, 228);

        if (_tooltip is not null)
        {
            var w = (int)_measure.Measure(_tooltip, HudLayout.Small) + 8;
            var r = TooltipRect(w);
            _paint.Panel(sb, r, PanelStyle.Plaque);
        }
    }

    private Rectangle TooltipRect(int w)
    {
        var x = (int)Math.Clamp(_tooltipAt.X - w / 2f, View.X + 2, View.Right - w - 2);
        var y = (int)_tooltipAt.Y - 18;
        if (y < View.Y + 2)
            y = (int)_tooltipAt.Y + 8;
        return new Rectangle(x, y, w, 11);
    }

    private void DrawMap(SpriteBatch sb, Texture2D tex, MenuContext ctx)
    {
        var (div, up) = Levels[_level];
        // Texture origin on screen, snapped to whole texture pixels so nothing shimmers while panning.
        var ox = View.Center.X - (int)MathF.Round(_cx / div) * up;
        var oy = View.Center.Y - (int)MathF.Round(_cy / div) * up;
        var sx0 = Math.Max(0, (View.X - ox) / up);
        var sy0 = Math.Max(0, (View.Y - oy) / up);
        var sx1 = Math.Min(tex.Width, (View.Right - ox + up - 1) / up);
        var sy1 = Math.Min(tex.Height, (View.Bottom - oy + up - 1) / up);
        if (sx1 > sx0 && sy1 > sy0)
        {
            var src = new Rectangle(sx0, sy0, sx1 - sx0, sy1 - sy0);
            var dst = Rectangle.Intersect(new Rectangle(ox + sx0 * up, oy + sy0 * up, src.Width * up, src.Height * up), View);
            // Trim the source to what survived the clip (only matters for 2× zoom).
            src = new Rectangle((dst.X - ox) / up, (dst.Y - oy) / up, dst.Width / up, dst.Height / up);
            sb.Draw(tex, new Rectangle(dst.X, dst.Y, src.Width * up, src.Height * up), src, Color.White);
        }

        foreach (var pin in ctx.Pins)
        {
            var p = ToScreen(pin.TileX, pin.TileY, ctx.TileSize);
            if (!Inside(p, 2))
                continue;
            if (pin.Train)
                TrainMark(sb, (int)p.X, (int)p.Y);
            else
                DoorMark(sb, (int)p.X, (int)p.Y);
        }

        foreach (var o in ctx.Objectives.OrderBy(o => o.Tracked))
        {
            var p = ToScreen(o.Marker.TileX, o.Marker.TileY, ctx.TileSize);
            // Off-screen objectives sit on the frame edge, pointing the way.
            var cp = new Vector2(Math.Clamp(p.X, View.X + 4, View.Right - 5), Math.Clamp(p.Y, View.Y + 9, View.Bottom - 3));
            ObjectivePin(sb, (int)cp.X, (int)cp.Y, o.Tracked);
        }

        if (ctx.PoliceSearchZone is { } zone)
        {
            var zp = ToScreen(zone.TileX, zone.TileY, ctx.TileSize);
            var rPx = Math.Max(6, (int)MathF.Round(zone.RadiusTiles * ctx.TileSize * Scale(_level)));
            DrawSearchRing(sb, (int)zp.X, (int)zp.Y, rPx);
        }

        foreach (var cop in ctx.PoliceBlips)
        {
            var cp = ToScreen(cop.TileX, cop.TileY, ctx.TileSize);
            if (!Inside(cp, 2))
                continue;
            PoliceDot(sb, (int)cp.X, (int)cp.Y, cop.Alerted);
        }

        var me = ToScreen(ctx.PlayerTileX + 0.5f, ctx.PlayerTileY + 0.5f, ctx.TileSize);
        if (Inside(me, 2))
            PlayerDot(sb, (int)me.X, (int)me.Y, _blink % 1f < 0.6f);
    }

    private static bool Inside(Vector2 p, int margin) =>
        p.X >= View.X + margin && p.X < View.Right - margin && p.Y >= View.Y + margin && p.Y < View.Bottom - margin;

    private void PlayerDot(SpriteBatch sb, int x, int y, bool ring)
    {
        if (ring)
            _paint.Outline(sb, new Rectangle(x - 3, y - 3, 7, 7), Palette.Named("white") * 0.8f);
        _paint.Rect(sb, x - 2, y - 1, 5, 3, Palette.Named("coal"));
        _paint.Rect(sb, x - 1, y - 2, 3, 5, Palette.Named("coal"));
        _paint.Rect(sb, x - 1, y - 1, 3, 3, Palette.Gold);
        _paint.Rect(sb, x - 1, y - 1, 1, 1, Palette.Named("cream"));
    }

    /// <summary>Map pin: head above the point, needle down onto it.</summary>
    private void ObjectivePin(SpriteBatch sb, int x, int y, bool tracked)
    {
        var head = Palette.Named(tracked ? "crimson" : "honey");
        var dark = Palette.Named(tracked ? "maroon" : "brassdark");
        _paint.Rect(sb, x - 2, y - 9, 5, 5, Palette.Named("coal"));
        _paint.Rect(sb, x - 3, y - 8, 7, 3, Palette.Named("coal"));
        _paint.Rect(sb, x - 1, y - 8, 3, 3, head);
        _paint.Rect(sb, x - 2, y - 7, 5, 1, head);
        _paint.Rect(sb, x - 1, y - 8, 1, 1, Palette.Named(tracked ? "pink" : "cream"));
        _paint.Rect(sb, x - 1, y - 5, 3, 1, dark);
        _paint.Rect(sb, x, y - 4, 1, 4, Palette.Named("paper"));
        _paint.Rect(sb, x + 1, y - 3, 1, 3, Palette.Black * 0.4f);
    }

    private void DoorMark(SpriteBatch sb, int x, int y)
    {
        _paint.Rect(sb, x - 2, y - 2, 5, 5, Palette.Named("coal"));
        _paint.Rect(sb, x - 1, y - 1, 3, 3, Palette.Named("linen"));
        _paint.Rect(sb, x, y, 1, 1, Palette.Named("bark"));
    }

    private void TrainMark(SpriteBatch sb, int x, int y)
    {
        _paint.Rect(sb, x - 3, y - 2, 7, 5, Palette.Named("coal"));
        _paint.Rect(sb, x - 2, y - 1, 5, 3, Palette.Named("river"));
        _paint.Rect(sb, x - 1, y, 3, 1, Palette.Named("cream"));
    }

    private void PoliceDot(SpriteBatch sb, int x, int y, bool alerted)
    {
        var flip = ((int)(_blink * 5f) & 1) == 0;
        var col = alerted
            ? (flip ? Palette.Named("signalred") : Palette.Named("neonblue"))
            : Palette.Named("slateblue");
        _paint.Rect(sb, x - 2, y - 2, 5, 5, Palette.Named("coal"));
        _paint.Rect(sb, x - 1, y - 1, 3, 3, col);
        _paint.Rect(sb, x, y, 1, 1, Palette.White);
    }

    private void DrawSearchRing(SpriteBatch sb, int cx, int cy, int radius)
    {
        var flip = ((int)(_blink * 3.5f) & 1) == 0;
        var col = (flip ? Palette.Named("signalred") : Palette.Named("neonblue")) * 0.7f;
        const int steps = 28;
        for (var i = 0; i < steps; i++)
        {
            if ((i & 1) == 1)
                continue;
            var a = i * (MathF.Tau / steps);
            var px = cx + (int)MathF.Round(MathF.Cos(a) * radius);
            var py = cy + (int)MathF.Round(MathF.Sin(a) * radius);
            if (px >= View.X + 1 && px < View.Right - 2 && py >= View.Y + 1 && py < View.Bottom - 2)
                _paint.Rect(sb, px, py, 2, 2, col);
        }
    }

    public void DrawText(in UiText t, MenuContext ctx)
    {
        var header = new Rectangle(Window.X + 3, Window.Y + 3, Window.Width - 6, 13);
        t.Draw("Map", header.X + 14, header.Y + 2.5f, 8f, Palette.Gold);
        t.Draw(ctx.PlaceEn, header.X + 36, header.Y + 3f, HudLayout.Body, Palette.Paper);
        var (div, up) = Levels[_level];
        t.Draw(up > 1 ? $"{up}:1" : $"1:{div}", header.Right - 6, header.Y + 3f, HudLayout.Small, Palette.Named("tan"), TextAlign.Right);

        if (ctx.Minimap is null || ctx.Minimap.Get(div) is null)
            t.Draw("Drawing the map...", View.Center.X, View.Center.Y - 3, HudLayout.Body, Palette.Named("fog"), TextAlign.Center);

        t.Draw("-", ZoomOut.Center.X, ZoomOut.Y + 3.5f, HudLayout.Title, Palette.Paper, TextAlign.Center);
        t.Draw("+", ZoomIn.Center.X, ZoomIn.Y + 3.5f, HudLayout.Title, Palette.Paper, TextAlign.Center);
        t.Draw("Find me", CenterMe.Center.X, CenterMe.Y + 4f, HudLayout.Small, Palette.Paper, TextAlign.Center);

        var fog = Palette.Named("fog");
        t.Draw("You", 157, 225.5f, HudLayout.Small, fog);
        t.Draw("Task", 189, 225.5f, HudLayout.Small, fog);
        t.Draw("Door", 225, 225.5f, HudLayout.Small, fog);
        t.Draw("Train", 259, 225.5f, HudLayout.Small, fog);
        t.Draw("Drag to move · wheel to zoom", Window.Right - 9, 225.5f, HudLayout.Small, Palette.Named("tan"), TextAlign.Right);

        if (_tooltip is { } tip)
        {
            var w = (int)_measure.Measure(tip, HudLayout.Small) + 8;
            var r = TooltipRect(w);
            t.Draw(tip, r.X + 4, r.Y + 2f, HudLayout.Small, Palette.Paper);
        }
    }
}
