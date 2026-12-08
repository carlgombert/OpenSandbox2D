using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui.Casino;

public enum TextAlign
{
    Left,
    Center,
    Right
}

/// <summary>
/// Draws crisp TTF text in screen space, positioned in virtual (480×270) pixels so it lines up
/// with the pixel art underneath. Sizes are virtual pixels too.
/// </summary>
public readonly struct CasinoTextPainter
{
    private readonly SpriteBatch _batch;
    private readonly GameFont _font;
    private readonly Rectangle _dest;
    private readonly float _scale;

    public CasinoTextPainter(SpriteBatch batch, GameFont font, Rectangle dest)
    {
        _batch = batch;
        _font = font;
        _dest = dest;
        _scale = dest.Height / (float)Game1.VirtualHeight;
    }

    public float Measure(string text, float size) => _font.Measure(text, size * _scale).X / _scale;

    public void Draw(
        string text,
        float vx,
        float vy,
        float size,
        Color color,
        TextAlign align = TextAlign.Left,
        bool shadow = true)
    {
        if (string.IsNullOrEmpty(text))
            return;

        var px = size * _scale;
        var width = _font.Measure(text, px).X;
        var sx = _dest.X + vx * _scale;
        if (align == TextAlign.Center)
            sx -= width / 2f;
        else if (align == TextAlign.Right)
            sx -= width;
        var sy = _dest.Y + vy * _scale;
        var pos = new Vector2(MathF.Round(sx), MathF.Round(sy));

        if (shadow)
        {
            var off = MathF.Max(1f, MathF.Round(_scale * 0.5f));
            _font.Draw(_batch, text, pos + new Vector2(off, off), Palette.Black * 0.75f, px);
        }

        _font.Draw(_batch, text, pos, color, px);
    }
}
