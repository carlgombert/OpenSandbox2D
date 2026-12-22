using OpenSandbox2D.Rendering;
using OpenSandbox2D.Seasons;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>Top corners: granular health bar, bleed cue and cash (left), clock and location (right).</summary>
public sealed class StatusView
{
    private const int StatusWidth = 96;
    private readonly UiPainter _paint;
    private readonly LocationNames _locations;
    private readonly UiText _measure;
    private float _clock;

    public StatusView(UiPainter paint, LocationNames locations, UiText measure)
    {
        _paint = paint;
        _locations = locations;
        _measure = measure;
    }

    public void Update(float dt) => _clock += MathF.Max(0f, dt);

    private static Rectangle StatusRect() => new(4, 4, StatusWidth, 30);

    private static Rectangle BleedBadgeRect() => new(4, 36, 46, 11);

    private static Rectangle DazeBarRect(bool bleeding) => new(4, bleeding ? 49 : 36, StatusWidth, 10);

    private Rectangle ClockRect(HudState s)
    {
        var place = _locations.For(s.MapId);
        var placeW = _measure.Measure(place, HudLayout.Tiny + 0.5f) + 16f;
        var timeW = _measure.Measure(HudFormat.Clock(s.Hour), HudLayout.Title);
        var topW = 20f + timeW + 6f;
        if (!string.IsNullOrWhiteSpace(s.DateText))
            topW += _measure.Measure(s.DateText, HudLayout.Small) + 7f;
        var w = (int)MathF.Ceiling(Math.Max(Math.Max(placeW, topW), 58f));
        return new Rectangle(HudLayout.W - 4 - w, 4, w, 30);
    }

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        var r = StatusRect();
        _paint.Panel(sb, r, PanelStyle.Plaque);
        _paint.Sprite(sb, "ui_heart_full", r.X + 4, r.Y + 3);
        _paint.HealthBar(sb, new Rectangle(r.X + 18, r.Y + 5, 52, 6), s.HpCurrent, s.HpMax, s.PlayerBleeding, _clock);
        _paint.Sprite(sb, "ui_coin", r.X + 4, r.Y + 17);

        if (s.PlayerBleeding)
        {
            var badge = BleedBadgeRect();
            _paint.Panel(sb, badge, PanelStyle.Plaque);
            var pulse = ((int)(_clock * 8f) & 1) == 0;
            _paint.Outline(sb, badge, pulse ? Palette.Named("signalred") : Palette.Blood);
            // Tiny crimson blood droplet glyph
            _paint.Rect(sb, badge.X + 5, badge.Y + 3, 1, 1, Palette.Named("coral"));
            _paint.Rect(sb, badge.X + 4, badge.Y + 4, 3, 3, Palette.Named("signalred"));
            _paint.Rect(sb, badge.X + 5, badge.Y + 7, 1, 1, Palette.Blood);
        }

        if (s.PlayerDazeFraction > 0.02f || s.MeleeStatusEn is not null)
        {
            var dr = DazeBarRect(s.PlayerBleeding);
            _paint.Panel(sb, dr, PanelStyle.Plaque);
            var bar = new Rectangle(dr.X + 4, dr.Y + 6, dr.Width - 8, 2);
            _paint.Rect(sb, bar, Palette.Named("soot"));
            var fillW = (int)MathF.Round(bar.Width * Math.Clamp(s.PlayerDazeFraction, 0f, 1f));
            if (fillW > 0)
            {
                var fillColor = s.PlayerUnconscious ? Palette.Named("coral")
                    : s.PlayerDazeFraction >= 0.7f ? Palette.Gold
                    : Palette.Named("amber");
                _paint.Rect(sb, bar.X, bar.Y, fillW, bar.Height, fillColor);
            }
        }

        var c = ClockRect(s);
        _paint.Panel(sb, c, PanelStyle.Plaque);
        var night = s.IsDaylight is { } day ? !day : HudFormat.IsNight(s.Hour);
        _paint.Sprite(sb, night ? "ui_moon" : "ui_sun", c.X + 4, c.Y + 4);
        _paint.Divider(sb, c.X + 4, c.Y + 18, c.Width - 8);
    }

    public void DrawText(in UiText t, HudState s)
    {
        var r = StatusRect();
        var low = s.HpMax > 0 && s.HpCurrent <= s.HpMax * 0.3f;
        var hpColor = s.PlayerBleeding || low ? Palette.Named("coral") : Palette.Paper;
        t.Draw($"{s.HpCurrent}", r.Right - 4, r.Y + 4f, HudLayout.Small, hpColor, TextAlign.Right);
        t.Draw($"{s.Wallet:N0}", r.X + 16, r.Y + 17.5f, HudLayout.Body, Palette.Gold);

        if (s.PlayerBleeding)
        {
            var badge = BleedBadgeRect();
            t.Draw("BLEED", badge.X + 11, badge.Y + 2.5f, HudLayout.Tiny + 0.5f, Palette.Named("coral"));
        }

        if (s.PlayerDazeFraction > 0.02f || s.MeleeStatusEn is not null)
        {
            var dr = DazeBarRect(s.PlayerBleeding);
            var label = s.MeleeStatusEn ?? "DAZE";
            var col = s.MeleeStatusEn is "GUARD" or "CLINCH" ? Palette.Sky
                : s.PlayerGroggy || s.PlayerUnconscious ? Palette.Gold
                : Palette.Paper;
            t.Draw(label, dr.X + 4, dr.Y + 0.5f, HudLayout.Tiny, col);
        }

        var c = ClockRect(s);
        if (!string.IsNullOrWhiteSpace(s.DateText))
        {
            var dateColor = s.CurrentSeason switch
            {
                Season.Spring => Palette.Named("springleaf"),
                Season.Summer => Palette.Gold,
                Season.Fall => Palette.Named("amber"),
                Season.Winter => Palette.Named("ice"),
                _ => Palette.Paper
            };
            t.Draw(s.DateText, c.X + 18, c.Y + 6f, HudLayout.Small, dateColor);
        }
        t.Draw(HudFormat.Clock(s.Hour), c.Right - 5, c.Y + 4.5f, HudLayout.Title, Palette.Paper, TextAlign.Right);
        t.Draw(_locations.For(s.MapId), c.X + c.Width / 2f, c.Y + 20.5f, HudLayout.Tiny + 0.5f,
            Palette.Named("tan"), TextAlign.Center);
    }
}
