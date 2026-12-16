using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>
/// Top-centre plaque while casing a place: notes taken, and an eye with a suspicion bar that goes amber then red
/// while a guard is looking at you (it blinks when you are in a cone).
/// </summary>
public sealed class CasingBannerView
{
    private const int Width = 150;
    private const int TopY = 4;

    private readonly UiPainter _paint;
    private float _clock;

    public CasingBannerView(UiPainter paint) => _paint = paint;

    public void Update(float dt) => _clock += MathF.Max(0f, dt);

    private static Rectangle PanelRect => new((HudLayout.W - Width) / 2, TopY, Width, 32);

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        if (s.CasingActive && !s.EncounterActive)
        {
            var r = PanelRect;
            _paint.Panel(sb, r, PanelStyle.Plaque);
            // the eye
            var ex = r.X + 12;
            var ey = r.Y + 22;
            var open = s.CasingSeen && ((int)(_clock * 6f) & 1) == 0 ? 3 : s.CasingSeen ? 2 : 1;
            _paint.Rect(sb, ex - 5, ey - open, 11, open * 2 + 1, Palette.Named("ivory"));
            _paint.Rect(sb, ex - 1, ey - 1, 3, 3, s.CasingSeen ? Palette.Named("signalred") : Palette.Named("ink"));
            _paint.Rect(sb, ex - 6, ey - open - 1, 13, 1, Palette.Named("soot"));
            _paint.Rect(sb, ex - 6, ey + open + 1, 13, 1, Palette.Named("soot"));
            var bar = new Rectangle(r.X + 24, r.Y + 20, r.Width - 32, 5);
            _paint.Rect(sb, bar, Palette.Named("soot"));
            var v = Math.Clamp(s.CasingSuspicion01, 0f, 1f);
            var col = v > 0.66f ? Palette.Named("signalred") : v > 0.33f ? Palette.Named("amber") : Palette.Named("sage");
            _paint.Rect(sb, bar.X, bar.Y, (int)(bar.Width * v), bar.Height, col);
            _paint.Outline(sb, UiPainter.Inset(bar, -1), Palette.Named("coal"));
        }

        if (!string.IsNullOrEmpty(s.CasingNotice))
        {
            var top = s.CasingActive && !s.EncounterActive ? PanelRect.Bottom + 4 : 40;
            var alert = new Rectangle(HudLayout.W / 2 - 130, top, 260, 16);
            _paint.Panel(sb, alert, PanelStyle.Plaque);
        }
    }

    public void DrawText(in UiText t, HudState s)
    {
        if (s.CasingActive && !s.EncounterActive)
        {
            var r = PanelRect;
            t.Draw(s.CasingTitleEn, r.Center.X, r.Y + 4f, 8f, Palette.Named("signalyellow"), TextAlign.Center);
            var notes = $"{s.CasingCounterEn} {s.CasingNotesDone}/{s.CasingNotesTotal}";
            if (s.CasingNoteProgress01 >= 0f)
                notes = s.CasingProgressEn;
            t.Draw(notes, r.Center.X, r.Y + 12.5f, HudLayout.Tiny, Palette.Named("ice"), TextAlign.Center);
        }

        if (!string.IsNullOrEmpty(s.CasingNotice))
        {
            var top = s.CasingActive && !s.EncounterActive ? PanelRect.Bottom + 4 : 40;
            var lines = t.Wrap(s.CasingNotice, HudLayout.Tiny + 0.5f, 250f);
            t.Draw(lines.Count > 0 ? lines[0] : s.CasingNotice, HudLayout.W / 2f, top + 5f, HudLayout.Tiny + 0.5f,
                Palette.Named("cream"), TextAlign.Center);
        }
    }
}
