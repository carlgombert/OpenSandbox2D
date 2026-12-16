using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Draws <see cref="WaterSurface"/> over the baked ground. Repaints a window slightly larger
/// than the screen, only when the animation ticks (a stepped, pixel-art frame rate) or the
/// camera leaves the window.
/// </summary>
public sealed class WaterLayer : IDisposable
{
    private const int Margin = 32;
    private const float FramesPerSecond = 10f;

    private readonly GraphicsDevice _device;
    private readonly WaterSurface _surface;
    private Texture2D? _tex;
    private Color[] _buf = Array.Empty<Color>();
    private int _ox = int.MinValue;
    private int _oy = int.MinValue;
    private int _tick = -1;

    public WaterLayer(GraphicsDevice device, WaterSurface surface)
    {
        _device = device;
        _surface = surface;
    }

    /// <summary>Draws the surface for a snapped camera (top-left map pixel) and a view size.</summary>
    public void Draw(SpriteBatch sb, int camX, int camY, int viewW, int viewH, float time)
    {
        if (!_surface.Field.Intersects(camX, camY, viewW, viewH))
            return;

        var w = viewW + Margin;
        var h = viewH + Margin;
        if (_tex is null || _tex.Width != w || _tex.Height != h)
        {
            _tex?.Dispose();
            _tex = new Texture2D(_device, w, h);
            _buf = new Color[w * h];
            _tick = -1;
        }

        var ox = (int)MathF.Floor(camX / (float)Margin) * Margin;
        var oy = (int)MathF.Floor(camY / (float)Margin) * Margin;
        var tick = (int)(time * FramesPerSecond);
        if (ox != _ox || oy != _oy || tick != _tick)
        {
            _surface.Fill(_buf, ox, oy, w, h, tick / FramesPerSecond);
            _tex.SetData(_buf);
            _ox = ox;
            _oy = oy;
            _tick = tick;
        }

        sb.Draw(_tex, new Vector2(ox - camX, oy - camY), Color.White);
    }

    public void Dispose()
    {
        _tex?.Dispose();
        _tex = null;
    }
}
