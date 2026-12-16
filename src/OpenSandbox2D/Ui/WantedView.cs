using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>
/// Top-right Militsiya wanted plaque (under the clock): 5 Soviet militia stars with siren flash,
/// evasion progress bar, civilian witness call-in warning, and center-bottom detention meter.
/// Uses only <see cref="Palette"/> colors and <see cref="UiPainter"/> primitives.
/// </summary>
public sealed class WantedView
{
    private const int PlaqueW = 86;
    private const int StarStep = 13;
    private const int TopY = 38;

    private readonly UiPainter _paint;
    private float _clock;

    public WantedView(UiPainter paint) => _paint = paint;

    public void Update(float dt) => _clock += MathF.Max(0f, dt);

    private static Rectangle WantedRect(HudState s)
    {
        var h = s.WantedPhase == WantedPhase.Evading ? 34 : 29;
        return new Rectangle(HudLayout.W - 4 - PlaqueW, TopY, PlaqueW, h);
    }

    private static Rectangle WitnessRect() =>
        new(HudLayout.W - 4 - PlaqueW, TopY, PlaqueW, 21);

    private static Rectangle ArrestRect() =>
        new(HudLayout.W / 2 - 58, HudLayout.PromptY - 24, 116, 19);

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        if (s.WantedStars > 0)
            DrawWantedPlaquePixels(sb, s);
        else if (s.WitnessReporting)
            DrawWitnessPixels(sb, s);

        if (s.ArrestProgress > 0.01f)
            DrawArrestPixels(sb, s);
    }

    public void DrawText(in UiText t, HudState s)
    {
        if (s.WantedStars > 0)
        {
            var r = WantedRect(s);
            if (s.WantedPhase == WantedPhase.Evading)
            {
                t.Draw("EVADING MILITIA", r.Center.X, r.Y + 17.5f, HudLayout.Tiny + 0.5f,
                    Palette.Named("ice"), TextAlign.Center);
            }
            else if (s.WantedArmedStandoff)
            {
                var blink = ((int)(_clock * 5f) & 1) == 0;
                t.Draw("DROP WEAPON", r.Center.X, r.Y + 18f, HudLayout.Tiny + 0.5f,
                    blink ? Palette.Named("coral") : Palette.Gold, TextAlign.Center);
            }
            else
            {
                var label = string.IsNullOrWhiteSpace(s.WantedTitleEn) ? "WANTED" : s.WantedTitleEn;
                var col = s.WantedLethal ? Palette.Named("coral") : Palette.Gold;
                t.Draw(label, r.Center.X, r.Y + 18f, HudLayout.Tiny + 0.5f, col, TextAlign.Center);
            }
        }
        else if (s.WitnessReporting)
        {
            var r = WitnessRect();
            var blink = ((int)(_clock * 7f) & 1) == 0;
            t.Draw("WITNESS CALLING", r.Center.X, r.Y + 3.5f, HudLayout.Tiny + 0.5f,
                blink ? Palette.Named("signalyellow") : Palette.Named("coral"), TextAlign.Center);
        }

        if (s.ArrestProgress > 0.01f)
        {
            var r = ArrestRect();
            var blink = ((int)(_clock * 9f) & 1) == 0;
            t.Draw("DETAINING — MOVE OR [E] SURRENDER", r.Center.X, r.Y + 3f, HudLayout.Tiny + 0.2f,
                blink ? Palette.White : Palette.Named("coral"), TextAlign.Center);
        }
    }

    private void DrawWantedPlaquePixels(SpriteBatch sb, HudState s)
    {
        var r = WantedRect(s);
        _paint.Panel(sb, r, PanelStyle.Plaque);

        var active = s.WantedPhase == WantedPhase.Active;
        var sirenFlip = ((int)(_clock * 4.2f) & 1) == 0;
        var red = Palette.Named("signalred");
        var blue = Palette.Named("neonblue");

        // Top siren trim strip (alternating red/blue lightbar during active pursuit)
        if (active)
        {
            var half = (r.Width - 4) / 2;
            _paint.Rect(sb, r.X + 2, r.Y + 1, half, 1, sirenFlip ? red : blue);
            _paint.Rect(sb, r.X + 2 + half, r.Y + 1, r.Width - 4 - half, 1, sirenFlip ? blue : red);
            if (s.WantedStarFlash > 0f && ((int)(_clock * 14f) & 1) == 0)
                _paint.Outline(sb, r, Palette.Gold);
        }
        else
        {
            _paint.Rect(sb, r.X + 2, r.Y + 1, r.Width - 4, 1, Palette.Named("sky") * 0.75f);
        }

        // 5 Militia Stars
        var totalStarW = (PoliceConfig.MaxStars - 1) * StarStep + 11;
        var startX = r.X + (r.Width - totalStarW) / 2;
        var starY = r.Y + 5;
        var evadeDim = !active && ((int)(_clock * 2.2f) & 1) == 1;

        for (var i = 0; i < PoliceConfig.MaxStars; i++)
        {
            var sx = startX + i * StarStep;
            if (i >= s.WantedStars)
            {
                _paint.Sprite(sb, "ui_star_empty", sx, starY);
                continue;
            }

            string icon;
            if (s.WantedStarFlash > 0.4f && i == s.WantedStars - 1)
            {
                icon = ((int)(_clock * 12f) & 1) == 0 ? "ui_star_full" : "ui_star_red";
            }
            else if (active && s.WantedStars >= 3)
            {
                // High-heat siren flash across stars (left/right alternating red & blue, gold pulse)
                var phase = ((int)(_clock * 5.0f) + i) % 3;
                icon = phase switch
                {
                    0 => "ui_star_red",
                    1 => "ui_star_blue",
                    _ => "ui_star_full"
                };
            }
            else if (active)
            {
                var phase = ((int)(_clock * 3.4f) + i) % 4;
                icon = phase == 0 ? "ui_star_red" : phase == 2 ? "ui_star_blue" : "ui_star_full";
            }
            else
            {
                icon = evadeDim ? "ui_star_empty" : "ui_star_full";
            }

            _paint.Sprite(sb, icon, sx, starY, alpha: evadeDim ? 0.65f : 1f);
        }

        // Evasion bar (fills smoothly from 0 → 100% until wanted clears)
        if (!active)
        {
            var bar = new Rectangle(r.X + 6, r.Bottom - 6, r.Width - 12, 3);
            _paint.Rect(sb, bar, Palette.Named("soot"));
            _paint.Outline(sb, UiPainter.Inset(bar, -1), Palette.Named("coal"));
            var fillW = (int)MathF.Round(bar.Width * Math.Clamp(s.WantedEvadeProgress, 0f, 1f));
            if (fillW > 0)
                _paint.Rect(sb, bar.X, bar.Y, fillW, bar.Height, Palette.Named("neoncyan"));
        }
    }

    private void DrawWitnessPixels(SpriteBatch sb, HudState s)
    {
        var r = WitnessRect();
        _paint.Panel(sb, r, PanelStyle.Plaque);
        var pulse = ((int)(_clock * 7f) & 1) == 0;
        _paint.Rect(sb, r.X + 2, r.Y + 1, r.Width - 4, 1, pulse ? Palette.Named("signalyellow") : Palette.Named("burntorange"));

        var bar = new Rectangle(r.X + 6, r.Bottom - 6, r.Width - 12, 3);
        _paint.Rect(sb, bar, Palette.Named("soot"));
        var fillW = (int)MathF.Round(bar.Width * Math.Clamp(s.WitnessProgress, 0f, 1f));
        if (fillW > 0)
            _paint.Rect(sb, bar.X, bar.Y, fillW, bar.Height, Palette.Named("signalred"));
    }

    private void DrawArrestPixels(SpriteBatch sb, HudState s)
    {
        var r = ArrestRect();
        _paint.Panel(sb, r, PanelStyle.Plaque);
        var flip = ((int)(_clock * 9f) & 1) == 0;
        _paint.Outline(sb, r, flip ? Palette.Named("signalred") : Palette.Named("neonblue"));

        var bar = new Rectangle(r.X + 6, r.Bottom - 6, r.Width - 12, 3);
        _paint.Rect(sb, bar, Palette.Named("soot"));
        var fillW = (int)MathF.Round(bar.Width * Math.Clamp(s.ArrestProgress, 0f, 1f));
        if (fillW > 0)
            _paint.Rect(sb, bar.X, bar.Y, fillW, bar.Height, flip ? Palette.Named("signalred") : Palette.Gold);
    }
}
