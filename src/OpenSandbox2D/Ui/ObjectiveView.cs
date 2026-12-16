using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>Top-left plaque under the hearts: the tracked mission and what to do next.</summary>
public sealed class ObjectiveView
{
    private const int X = 4;
    private const int Y = 38;
    private const int Width = 150;
    private const float LineH = 8.5f;

    private readonly UiPainter _paint;
    private readonly UiText _measure;

    public ObjectiveView(UiPainter paint, UiText measure)
    {
        _paint = paint;
        _measure = measure;
    }

    private bool Has(HudState s) => !string.IsNullOrWhiteSpace(s.TrackerTitleEn) && !string.IsNullOrWhiteSpace(s.TrackerObjectiveEn);

    private (Rectangle Box, List<string> Lines) Layout(HudState s)
    {
        var lines = _measure.Wrap(s.TrackerObjectiveEn!, HudLayout.Small, Width - 14);
        var h = 14 + (int)MathF.Ceiling(lines.Count * LineH) + 4;
        return (new Rectangle(X, Y, Width, h), lines);
    }

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        if (!Has(s))
            return;
        var (box, _) = Layout(s);
        _paint.Panel(sb, box, PanelStyle.Plaque);
        _paint.Divider(sb, box.X + 4, box.Y + 12, box.Width - 8);
        // Small diamond, like a dialogue choice: "this is what you are doing".
        _paint.Rect(sb, box.X + 6, box.Y + 15, 1, 3, Palette.Gold);
        _paint.Rect(sb, box.X + 5, box.Y + 16, 3, 1, Palette.Gold);
    }

    public void DrawText(in UiText t, HudState s)
    {
        if (!Has(s))
            return;
        var (box, lines) = Layout(s);
        t.Draw(s.TrackerTitleEn!.ToUpperInvariant(), box.X + 5, box.Y + 3.5f, HudLayout.Tiny + 0.5f, Palette.Gold);
        var y = box.Y + 14f;
        foreach (var line in lines)
        {
            t.Draw(line, box.X + 11, y, HudLayout.Small, Palette.Paper);
            y += LineH;
        }
    }
}
