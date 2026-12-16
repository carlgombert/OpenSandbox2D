using OpenSandbox2D.Casino;
using OpenSandbox2D.Core;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>Pinned paper note for signs and posters (Read mode). Click it, or its Close button, to put it away.</summary>
public sealed class ReadPanel
{
    private const int Width = 260;
    private const float Size = 7f;
    private const float Line = 9.5f;

    private readonly UiPainter _paint;
    private readonly UiText _measure;
    private UiInput _ui;

    public ReadPanel(UiPainter paint, UiText measure)
    {
        _paint = paint;
        _measure = measure;
    }

    private (Rectangle Rect, List<string> Lines) Layout(string text)
    {
        var lines = _measure.Wrap(text, Size, Width - 28);
        var h = Math.Max(64, 16 + (int)(lines.Count * Line) + 24);
        return (new Rectangle((HudLayout.W - Width) / 2, Math.Max(24, 120 - h / 2), Width, h), lines);
    }

    private static Rectangle CloseRect(Rectangle r) => new(r.Right - 56, r.Bottom - 19, 44, 13);

    public MenuResult Update(UiInput ui, HudState s)
    {
        _ui = ui;
        if (ui.Cancel)
            return MenuResult.Do(new MenuAction(MenuVerb.Close));
        var (r, _) = Layout(s.ReadTextEn ?? "");
        if (!ui.Over(r))
            return MenuResult.None;
        return ui.Click ? MenuResult.Do(new MenuAction(MenuVerb.Close)) : MenuResult.Eat;
    }

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        var (r, _) = Layout(s.ReadTextEn ?? "");
        _paint.Panel(sb, r, PanelStyle.Paper);
        _paint.Rect(sb, r.X + 12, r.Bottom - 23, r.Width - 24, 1, Palette.Named("tan"));
        var c = CloseRect(r);
        var hot = _ui.Over(r);
        _paint.Rect(sb, c, hot ? Palette.Named("tan") : Palette.Named("linen"));
        _paint.Outline(sb, c, Palette.Named("sepia"));
    }

    public void DrawText(in UiText t, HudState s)
    {
        var (r, lines) = Layout(s.ReadTextEn ?? "");
        var y = r.Y + 12f;
        foreach (var line in lines)
        {
            t.Draw(line, r.X + 14, y, Size, Palette.Named("ink"), shadow: false);
            y += Line;
        }

        var c = CloseRect(r);
        t.Draw("Close", c.Center.X, c.Y + 3f, HudLayout.Small, Palette.Named("ink"), TextAlign.Center, shadow: false);
        t.Draw("Click to put it away", r.X + 14, c.Y + 3f, HudLayout.Tiny, Palette.Named("sepia"), shadow: false);
    }
}
