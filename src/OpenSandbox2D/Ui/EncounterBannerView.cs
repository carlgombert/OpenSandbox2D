using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>
/// Top-centre plaque during a story fight: the job's name, how many are still up, and, in the vault corridor,
/// the drill's progress and heat (the bar goes red and shakes before the bit snaps).
/// </summary>
public sealed class EncounterBannerView
{
    private const int Width = 150;
    private const int TopY = 4;

    private readonly UiPainter _paint;
    private float _clock;

    public EncounterBannerView(UiPainter paint) => _paint = paint;

    public void Update(float dt) => _clock += MathF.Max(0f, dt);

    private static Rectangle PanelRect(HudState s) => new((HudLayout.W - Width) / 2, TopY, Width, s.DrillShown ? 44 : 22);

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        if (!s.EncounterActive)
            return;
        var r = PanelRect(s);
        _paint.Panel(sb, r, PanelStyle.Plaque);
        _paint.Rect(sb, r.X + 2, r.Y + 1, r.Width - 4, 1, Palette.Named("signalred"));

        if (s.DrillShown)
        {
            var bar = new Rectangle(r.X + 36, r.Y + 22, r.Width - 44, 5);
            Bar(sb, bar, s.DrillProgress01, Palette.Named("steelight"), Palette.Named("chrome"));

            var heat = new Rectangle(r.X + 36, r.Y + 32, r.Width - 44, 5);
            var hot = s.DrillHeat01 > 0.75f;
            var shake = hot && !s.DrillSnapped ? (((int)(_clock * 30f) & 1) == 0 ? 1 : 0) : 0;
            heat.X += shake;
            var col = s.DrillSnapped ? Palette.Named("ash")
                : s.DrillHeat01 > 0.75f ? Palette.Named("signalred")
                : s.DrillHeat01 > 0.5f ? Palette.Named("amber")
                : Palette.Named("neoncyan");
            Bar(sb, heat, s.DrillSnapped ? s.DrillRefit01 : s.DrillHeat01, col, Palette.Named("white"));
            if (hot && !s.DrillSnapped && ((int)(_clock * 8f) & 1) == 0)
                _paint.Outline(sb, UiPainter.Inset(heat, -2), Palette.Named("signalred"));
        }

        if (!string.IsNullOrEmpty(s.EncounterNotice))
        {
            var alert = new Rectangle(HudLayout.W / 2 - 90, r.Bottom + 6, 180, 16);
            _paint.Panel(sb, alert, PanelStyle.Plaque);
            _paint.Outline(sb, alert, Palette.Named("signalred"));
        }
    }

    private void Bar(SpriteBatch sb, Rectangle bar, float v, Color fill, Color top)
    {
        _paint.Rect(sb, bar, Palette.Named("soot"));
        _paint.Outline(sb, UiPainter.Inset(bar, -1), Palette.Named("coal"));
        var w = (int)MathF.Round(bar.Width * Math.Clamp(v, 0f, 1f));
        if (w <= 0)
            return;
        _paint.Rect(sb, bar.X, bar.Y, w, bar.Height, fill);
        _paint.Rect(sb, bar.X, bar.Y, w, 1, top);
    }

    public void DrawText(in UiText t, HudState s)
    {
        if (!s.EncounterActive)
            return;
        var r = PanelRect(s);
        t.Draw(s.EncounterTitleEn, r.Center.X, r.Y + 4f, 8f, Palette.Named("signalyellow"), TextAlign.Center);
        var left = s.EncounterLeft == 1 ? "1 still up" : $"{s.EncounterLeft} still up";
        if (!s.DrillShown)
            t.Draw(left, r.Center.X, r.Y + 13f, HudLayout.Tiny, Palette.Named("ice"), TextAlign.Center);
        else
        {
            t.Draw($"{left}", r.Center.X, r.Y + 12.5f, HudLayout.Tiny, Palette.Named("ice"), TextAlign.Center);
            t.Draw("DRILL", r.X + 7, r.Y + 20.5f, HudLayout.Tiny + 0.5f, Palette.Paper);
            t.Draw(s.DrillSnapped ? "NEW BIT" : "HEAT", r.X + 7, r.Y + 30.5f, HudLayout.Tiny + 0.5f,
                s.DrillSnapped ? Palette.Named("coral") : s.DrillHeat01 > 0.75f ? Palette.Named("coral") : Palette.Paper);
        }

        if (!string.IsNullOrEmpty(s.EncounterNotice))
            t.Draw(s.EncounterNotice, HudLayout.W / 2f, r.Bottom + 9.5f, 8f, Palette.Named("coral"), TextAlign.Center);
    }
}
