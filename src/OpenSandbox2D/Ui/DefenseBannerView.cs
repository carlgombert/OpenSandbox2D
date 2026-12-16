using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>
/// Top-center wave defense banner for Chapter 3A ("#PROTECTPETER"):
/// bold #PROTECTPETER header, wave progress bar, Peter's HP bar, and restart/incoming wave caption.
/// Uses only <see cref="Palette"/> colors and <see cref="UiPainter"/> primitives.
/// </summary>
public sealed class DefenseBannerView
{
    private const int Width = 166;
    private const int Height = 40;
    private const int TopY = 4;

    private readonly UiPainter _paint;
    private float _clock;

    public DefenseBannerView(UiPainter paint) => _paint = paint;

    public void Update(float dt) => _clock += MathF.Max(0f, dt);

    private static Rectangle PanelRect() => new((HudLayout.W - Width) / 2, TopY, Width, Height);

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        if (!s.DefenseActive)
            return;

        var r = PanelRect();
        _paint.Panel(sb, r, PanelStyle.Plaque);

        // Flash red border when Peter takes fire or dies!
        var hit = s.DefensePeterHitFlash > 0f || !string.IsNullOrEmpty(s.DefenseBannerNotice);
        if (hit && ((int)(_clock * 12f) & 1) == 0)
            _paint.Outline(sb, r, Palette.Named("signalred"));
        else
            _paint.Rect(sb, r.X + 2, r.Y + 1, r.Width - 4, 1, Palette.Named("signalyellow"));

        // Wave progress bar (directly below #PROTECTPETER)
        var waveBar = new Rectangle(r.X + 8, r.Y + 16, r.Width - 16, 5);
        _paint.Rect(sb, waveBar, Palette.Named("soot"));
        _paint.Outline(sb, UiPainter.Inset(waveBar, -1), Palette.Named("coal"));
        var waveFill = (int)MathF.Round(waveBar.Width * Math.Clamp(s.DefenseProgress01, 0f, 1f));
        if (waveFill > 0)
        {
            _paint.Rect(sb, waveBar.X, waveBar.Y, waveFill, waveBar.Height, Palette.Named("turquoise"));
            _paint.Rect(sb, waveBar.X, waveBar.Y, waveFill, 1, Palette.Named("waterlight"));
        }

        // Peter's health bar (bottom strip)
        var hpBar = new Rectangle(r.X + 42, r.Y + 29, r.Width - 50, 5);
        _paint.Rect(sb, hpBar, Palette.Named("soot"));
        _paint.Outline(sb, UiPainter.Inset(hpBar, -1), Palette.Named("coal"));
        var ratio = s.DefensePeterHpMax > 0 ? Math.Clamp((float)s.DefensePeterHp / s.DefensePeterHpMax, 0f, 1f) : 0f;
        var hpFill = (int)MathF.Round(hpBar.Width * ratio);
        if (hpFill > 0)
        {
            var col = ratio > 0.5f ? Palette.Named("emerald")
                : ratio > 0.25f ? Palette.Gold
                : Palette.Named("signalred");
            _paint.Rect(sb, hpBar.X, hpBar.Y, hpFill, hpBar.Height, col);
        }

        // Center-screen restart / wave alert banner when present
        if (!string.IsNullOrEmpty(s.DefenseBannerNotice))
        {
            var alert = new Rectangle(HudLayout.W / 2 - 86, 52, 172, 18);
            _paint.Panel(sb, alert, PanelStyle.Plaque);
            _paint.Outline(sb, alert, Palette.Named("signalred"));
        }
    }

    public void DrawText(in UiText t, HudState s)
    {
        if (!s.DefenseActive)
            return;

        var r = PanelRect();
        var titleCol = s.DefensePeterHitFlash > 0f && ((int)(_clock * 12f) & 1) == 0
            ? Palette.Named("coral")
            : Palette.Named("signalyellow");
        t.Draw(s.DefenseHeaderEn, r.Center.X, r.Y + 3.5f, 8.5f, titleCol, TextAlign.Center);

        var waveText = $"WAVE {s.DefenseWave}/{s.DefenseWaveCount} · {s.DefenseKilled}/{s.DefenseTotal}";
        t.Draw(waveText, r.Center.X, r.Y + 21.5f, HudLayout.Tiny, Palette.Named("ice"), TextAlign.Center);

        t.Draw("PETER", r.X + 8, r.Y + 27.5f, HudLayout.Tiny + 0.5f,
            s.DefensePeterHitFlash > 0f ? Palette.Named("coral") : Palette.Paper, TextAlign.Left);

        if (!string.IsNullOrEmpty(s.DefenseBannerNotice))
        {
            t.Draw(s.DefenseBannerNotice, HudLayout.W / 2f, 56f, 8f, Palette.Named("coral"), TextAlign.Center);
        }
    }
}
