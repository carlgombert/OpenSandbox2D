using OpenSandbox2D.Core.Pad;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Factory;

/// <summary>
/// Rows of keycaps for the sorting line's hints. Cap widths come from the key's length so the pixel
/// pass and the text pass agree without measuring the font.
/// </summary>
public static class FactoryKeys
{
    public const int CapH = 9;
    private const int Gap = 2;
    private const float KeySize = 5.5f;

    public static int CapW(string key)
    {
        var shown = PromptGlyphs.Show(key);
        return shown.Length <= 1 ? CapH : shown.Length * 4 + 5;
    }

    /// <summary>Draws the caps from x; returns the x after the last one.</summary>
    public static int Caps(SpriteBatch sb, UiPainter paint, int x, int y, params string[] keys)
    {
        foreach (var k in keys)
        {
            paint.KeyCap(sb, new Rectangle(x, y, CapW(k), CapH));
            x += CapW(k) + Gap;
        }

        return x;
    }

    /// <summary>Text pass for <see cref="Caps(SpriteBatch, UiPainter, int, int, string[])"/>; returns the same x.</summary>
    public static int Caps(in UiText t, int x, int y, params string[] keys)
    {
        foreach (var k in keys)
        {
            t.Draw(PromptGlyphs.Show(k), x + CapW(k) / 2f, y + 1.2f, KeySize, Palette.Named("ink"), TextAlign.Center, shadow: false);
            x += CapW(k) + Gap;
        }

        return x;
    }
}
