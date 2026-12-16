using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering.Backdrop;

/// <summary>A painted pixel buffer (palette colors or transparent), ready for a texture.</summary>
public sealed record PaintedStrip(int Width, int Height, Color[] Pixels)
{
    public Color At(int x, int y) => Pixels[y * Width + x];
}
