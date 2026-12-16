using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Dialogue;

/// <summary>
/// Dialogue box along the bottom of the screen: framed portrait, name tab, wrapped line and
/// numbered choices. Pixel chrome goes into the render target (<see cref="DrawPixels"/>),
/// text on top in screen space (<see cref="DrawText"/>). English only.
/// </summary>
public sealed class DialogueUi
{
    private const int Margin = 8;
    private const int PortraitBox = 70;
    private const float BodySize = 7.5f;
    private const float BodyLine = 10f;
    private const float ChoiceSize = 7f;
    private const float ChoiceLine = 9f;
    private const int ChoiceGap = 3;

    private readonly UiPainter _paint;
    private readonly UiText _measure;
    private int _selected;

    public string SpeakerEn { get; set; } = "";
    public string ColorKey { get; set; } = "pink";
    public string PortraitStem { get; set; } = "";

    public DialogueUi(GameFont font, UiPainter paint)
    {
        _paint = paint;
        _measure = UiText.Measurer(font);
    }

    public void ResetSelection() => _selected = 0;

    public void MoveSelection(int delta, int choiceCount)
    {
        if (choiceCount <= 0)
            return;
        _selected = ((_selected + delta) % choiceCount + choiceCount) % choiceCount;
    }

    public void SetSelection(int index, int choiceCount)
    {
        if (choiceCount <= 0)
            return;
        _selected = Math.Clamp(index, 0, choiceCount - 1);
    }

    public int SelectedIndex => _selected;

    private sealed record Layout(Rectangle Box, List<string> Body, List<(Rectangle Rect, List<string> Lines)> Choices);

    private static int TextX => Margin + 8 + PortraitBox + 8;
    private static int TextRight => Game1.VirtualWidth - Margin - 10;

    private Layout Measure(DialogueRunner runner)
    {
        var node = runner.CurrentNode!;
        var width = TextRight - TextX;
        var body = _measure.Wrap(node.En, BodySize, width);
        var choices = new List<(Rectangle, List<string>)>();
        var y = 0;
        foreach (var c in runner.VisibleChoices)
        {
            var lines = _measure.Wrap(c.En, ChoiceSize, width - 18);
            var h = (int)MathF.Ceiling(lines.Count * ChoiceLine) + 3;
            choices.Add((new Rectangle(TextX - 2, y, width + 4, h), lines));
            y += h + ChoiceGap;
        }

        var bodyH = (int)MathF.Ceiling(body.Count * BodyLine);
        var height = Math.Max(PortraitBox + 16, 10 + bodyH + 8 + y + 6);
        var box = new Rectangle(Margin, Game1.VirtualHeight - Margin - height, Game1.VirtualWidth - Margin * 2, height);
        var top = box.Y + 10 + bodyH + 8;
        for (var i = 0; i < choices.Count; i++)
        {
            var (r, lines) = choices[i];
            choices[i] = (new Rectangle(r.X, top + r.Y, r.Width, r.Height), lines);
        }

        return new Layout(box, body, choices);
    }

    /// <summary>Choice under a virtual-pixel point, or -1.</summary>
    public int ChoiceAt(DialogueRunner runner, float x, float y)
    {
        if (!runner.IsActive || runner.CurrentNode is null)
            return -1;
        var layout = Measure(runner);
        for (var i = 0; i < layout.Choices.Count; i++)
        {
            if (layout.Choices[i].Rect.Contains((int)x, (int)y))
                return i;
        }

        return -1;
    }

    public void DrawPixels(SpriteBatch sb, DialogueRunner runner)
    {
        if (!runner.IsActive || runner.CurrentNode is null)
            return;
        var layout = Measure(runner);
        var box = layout.Box;
        _paint.Panel(sb, box);

        // name tab sits on the top edge
        var nameW = (int)_measure.Measure(SpeakerEn, 7.5f) + 16;
        var tab = new Rectangle(box.X + 10, box.Y - 9, nameW, 12);
        _paint.Tab(sb, tab, Palette.Named("maroon"), Palette.Named("crimson"), Palette.Named("oxblood"));
        _paint.Rect(sb, tab.X, tab.Bottom, tab.Width, 1, Palette.Named("brassdark"));

        // portrait in a brass frame
        var frame = new Rectangle(box.X + 8, box.Y + 9, PortraitBox, PortraitBox);
        _paint.Rect(sb, frame, Palette.Named("coal"));
        _paint.Outline(sb, UiPainter.Inset(frame, 1), Palette.Named("brass"));
        _paint.Rect(sb, frame.X + 1, frame.Y + 1, frame.Width - 2, 1, Palette.Named("gold"));
        var pic = UiPainter.Inset(frame, 3);
        var id = SpriteDef.ResolvePortraitId(PortraitStem, runner.CurrentNode.Portrait, _paint.Sprites.HasDef);
        if (id is not null && _paint.Sprites.TryGet(id, out var tex))
            sb.Draw(tex, pic, Color.White);
        else
            _paint.Rect(sb, pic, Palette.Named(ColorKey));

        for (var i = 0; i < layout.Choices.Count; i++)
        {
            var r = layout.Choices[i].Rect;
            if (i == _selected)
            {
                _paint.Rect(sb, r, Palette.Named("wine") * 0.6f);
                _paint.Rect(sb, r.X, r.Y, 2, r.Height, Palette.Gold);
            }

            // Small diamond bullet: choices are picked by clicking, not by number.
            var bullet = i == _selected ? Palette.Gold : Palette.Named("brass");
            var bx = r.X + 8;
            var by = r.Y + 5;
            _paint.Rect(sb, bx, by - 1, 1, 3, bullet);
            _paint.Rect(sb, bx - 1, by, 3, 1, bullet);
        }

        if (layout.Choices.Count == 0)
        {
            // "continue" chevron
            var cx = box.Right - 14;
            var cy = box.Bottom - 10;
            _paint.Rect(sb, cx, cy, 5, 1, Palette.Gold);
            _paint.Rect(sb, cx + 1, cy + 1, 3, 1, Palette.Gold);
            _paint.Rect(sb, cx + 2, cy + 2, 1, 1, Palette.Gold);
        }
    }

    public void DrawText(in UiText t, DialogueRunner runner)
    {
        if (!runner.IsActive || runner.CurrentNode is null)
            return;
        var layout = Measure(runner);
        var box = layout.Box;
        if (_selected >= layout.Choices.Count)
            _selected = Math.Max(0, layout.Choices.Count - 1);

        t.Draw(SpeakerEn, box.X + 18, box.Y - 7.5f, 7.5f, Palette.Gold);

        var y = box.Y + 10f;
        foreach (var line in layout.Body)
        {
            t.Draw(line, TextX, y, BodySize, Palette.Paper);
            y += BodyLine;
        }

        var choices = runner.VisibleChoices;
        for (var i = 0; i < layout.Choices.Count; i++)
        {
            var (r, lines) = layout.Choices[i];
            var color = i == _selected ? Palette.Gold : choices[i].Requires is null ? Palette.Named("fog") : Palette.Named("sage");
            var ly = r.Y + 1.5f;
            foreach (var line in lines)
            {
                t.Draw(line, r.X + 18, ly, ChoiceSize, i == _selected ? Palette.Gold : color);
                ly += ChoiceLine;
            }
        }
    }
}
