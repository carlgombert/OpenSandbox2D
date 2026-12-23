using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Ui;

/// <summary>Keycap + label ("[Space] Talk to Nina"), measured once for both passes.</summary>
public readonly struct KeyHint
{
    public const int CapH = 9;
    private const float KeySize = 5.5f;

    public string Key { get; }
    public string Label { get; }
    public float Size { get; }
    public int CapW { get; }
    public int Width { get; }
    /// <summary>What clicking the hint does (null: only a reminder of the key).</summary>
    public OpenSandbox2D.Core.MenuVerb? Action { get; init; }
    public bool Clickable => Action is not null;

    public KeyHint(UiText measure, string key, string label, float size = HudLayout.Small)
    {
        // Keyboard label in, bound controller button out while a pad is the device in use.
        Key = OpenSandbox2D.Core.Pad.PromptGlyphs.Show(key);
        Label = label;
        Size = size;
        CapW = Math.Max(CapH, (int)MathF.Ceiling(measure.Measure(Key, KeySize)) + 5);
        Width = CapW + (label.Length > 0 ? 3 + (int)MathF.Ceiling(measure.Measure(label, size)) : 0);
    }

    public void DrawPixels(SpriteBatch sb, UiPainter paint, int x, int y) =>
        paint.KeyCap(sb, new Rectangle(x, y, CapW, CapH));

    public void DrawText(in UiText t, int x, int y, Color labelColor, bool shadow = true)
    {
        t.Draw(Key, x + CapW / 2f, y + 1.2f, KeySize, Palette.Named("ink"), TextAlign.Center, shadow: false);
        if (Label.Length > 0)
            t.Draw(Label, x + CapW + 3, y + (CapH - Size) / 2f - 0.5f, Size, labelColor, shadow: shadow);
    }
}
