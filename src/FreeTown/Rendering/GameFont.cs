using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Rendering;

public sealed class GameFont : IDisposable
{
    private readonly FontSystem _fontSystem;

    public GameFont(GraphicsDevice device, string ttfPath)
    {
        if (!File.Exists(ttfPath))
            throw new FileNotFoundException($"Font not found: {ttfPath}", ttfPath);

        // Higher atlas resolution keeps Cyrillic strokes clean when drawn at UI sizes.
        _fontSystem = new FontSystem(new FontSystemSettings
        {
            FontResolutionFactor = 2f,
            KernelWidth = 2,
            KernelHeight = 2
        });
        _fontSystem.AddFont(File.ReadAllBytes(ttfPath));
    }

    public void Draw(
        SpriteBatch spriteBatch,
        string text,
        Vector2 position,
        Color color,
        float size = 14f)
    {
        var font = _fontSystem.GetFont(size);
        spriteBatch.DrawString(font, text, position, color);
    }

    public Vector2 Measure(string text, float size = 14f)
    {
        var font = _fontSystem.GetFont(size);
        return font.MeasureString(text);
    }

    public void Dispose() => _fontSystem.Dispose();
}
