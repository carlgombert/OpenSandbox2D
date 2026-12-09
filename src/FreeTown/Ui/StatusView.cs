using FreeTown.Rendering;
using FreeTown.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui;

/// <summary>Top corners: hearts and cash (left), clock and location (right).</summary>
public sealed class StatusView
{
    private const int HeartStep = 10;
    private readonly UiPainter _paint;
    private readonly LocationNames _locations;
    private readonly UiText _measure;

    public StatusView(UiPainter paint, LocationNames locations, UiText measure)
    {
        _paint = paint;
        _locations = locations;
        _measure = measure;
    }

    private Rectangle StatusRect(HudState s) =>
        new(4, 4, Math.Max(64, 8 + s.HpMax * HeartStep), 30);

    private Rectangle ClockRect(HudState s)
    {
        var place = _locations.For(s.MapId);
        var w = (int)MathF.Ceiling(Math.Max(_measure.Measure(place, HudLayout.Tiny + 0.5f), 34f)) + 24;
        return new Rectangle(HudLayout.W - 4 - w, 4, w, 30);
    }

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        var r = StatusRect(s);
        _paint.Panel(sb, r, PanelStyle.Plaque);
        _paint.Hearts(sb, r.X + 3, r.Y + 3, s.HpCurrent, s.HpMax, HeartStep);
        _paint.Sprite(sb, "ui_coin", r.X + 4, r.Y + 17);

        var c = ClockRect(s);
        _paint.Panel(sb, c, PanelStyle.Plaque);
        _paint.Sprite(sb, HudFormat.IsNight(s.Hour) ? "ui_moon" : "ui_sun", c.X + 4, c.Y + 4);
        _paint.Divider(sb, c.X + 4, c.Y + 18, c.Width - 8);
    }

    public void DrawText(in UiText t, HudState s)
    {
        var r = StatusRect(s);
        t.Draw($"{s.Wallet:N0}", r.X + 16, r.Y + 17.5f, HudLayout.Body, Palette.Gold);

        var c = ClockRect(s);
        t.Draw(HudFormat.Clock(s.Hour), c.Right - 5, c.Y + 4.5f, HudLayout.Title, Palette.Paper, TextAlign.Right);
        t.Draw(_locations.For(s.MapId), c.X + c.Width / 2f, c.Y + 20.5f, HudLayout.Tiny + 0.5f,
            Palette.Named("tan"), TextAlign.Center);
    }
}
