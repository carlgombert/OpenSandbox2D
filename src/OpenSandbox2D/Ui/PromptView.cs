using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>"[Space] Talk to Nina" above the hotbar, and a notice strip at the top ("Closed").</summary>
public sealed class PromptView
{
    private readonly UiPainter _paint;
    private readonly LocationNames _locations;
    private readonly UiText _measure;

    public PromptView(UiPainter paint, LocationNames locations, UiText measure)
    {
        _paint = paint;
        _locations = locations;
        _measure = measure;
    }

    private KeyHint? Prompt(HudState s)
    {
        if (s.Prompt == HudPrompt.None)
            return null;
        var target = s.Prompt == HudPrompt.Enter && s.PromptTarget is { } map
            ? _locations.For(map)
            : s.PromptTarget;
        var verb = HudFormat.PromptVerb(s.Prompt);
        var label = string.IsNullOrEmpty(target) ? verb : verb.Length == 0 ? target : $"{verb} {target}";
        return new KeyHint(_measure, "Space", label, HudLayout.Body);
    }

    /// <summary>Where the interact prompt sits this frame (clicking it interacts), or null.</summary>
    public Rectangle? PlateRect(HudState s) => Prompt(s) is { } h ? Plate(h) : null;

    private static Rectangle Plate(KeyHint h) =>
        new(HudLayout.W / 2 - (h.Width + 12) / 2, HudLayout.PromptY, h.Width + 12, KeyHint.CapH + 8);

    private Rectangle NoticePlate(string text)
    {
        var w = (int)_measure.Measure(text, HudLayout.Small) + 14;
        return new Rectangle(HudLayout.W / 2 - w / 2, 6, w, 13);
    }

    public void DrawPixels(SpriteBatch sb, HudState s, UiInput pointer = default)
    {
        if (Prompt(s) is { } h)
        {
            var r = Plate(h);
            _paint.Panel(sb, r, PanelStyle.Plaque);
            if (pointer.Over(r))
                _paint.Outline(sb, r, Palette.Named("lamplight"));
            h.DrawPixels(sb, _paint, r.X + 6, r.Y + 4);
        }

        if (s.Notice is { } notice)
            _paint.Panel(sb, NoticePlate(notice), PanelStyle.Plaque);
    }

    public void DrawText(in UiText t, HudState s)
    {
        if (Prompt(s) is { } h)
        {
            var r = Plate(h);
            h.DrawText(t, r.X + 6, r.Y + 4, s.Prompt == HudPrompt.Talk ? Palette.Named("pinklight") : Palette.Paper);
        }

        if (s.Notice is { } notice)
        {
            var r = NoticePlate(notice);
            t.Draw(notice, r.Center.X, r.Y + 3f, HudLayout.Small, Palette.Named("salmon"), TextAlign.Center);
        }
    }
}
