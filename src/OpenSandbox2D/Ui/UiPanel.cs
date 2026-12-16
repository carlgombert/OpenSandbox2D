using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

public static class UiPanel
{
    public static void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        Rectangle bounds,
        float inkAlpha = 0.92f,
        int border = 2)
    {
        spriteBatch.Draw(pixel, bounds, Palette.Ink * inkAlpha);
        var b = Math.Max(1, border);
        spriteBatch.Draw(pixel, new Rectangle(bounds.X, bounds.Y, bounds.Width, b), Palette.Gold);
        spriteBatch.Draw(pixel, new Rectangle(bounds.X, bounds.Bottom - b, bounds.Width, b), Palette.Gold);
        spriteBatch.Draw(pixel, new Rectangle(bounds.X, bounds.Y, b, bounds.Height), Palette.Gold);
        spriteBatch.Draw(pixel, new Rectangle(bounds.Right - b, bounds.Y, b, bounds.Height), Palette.Gold);
    }
}
