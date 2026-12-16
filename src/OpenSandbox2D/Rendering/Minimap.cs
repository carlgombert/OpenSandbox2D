using OpenSandbox2D.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// The map tab's picture of the current map. The game renders the map once, in chunks, through the
/// world renderer (<see cref="Store"/>); shrunk copies are made the first time each zoom is asked for.
/// A new world scene (map change, furniture moved and re-entered) makes it stale.
/// </summary>
public sealed class Minimap : IMinimapSource, IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly Dictionary<int, Texture2D> _textures = new();
    private Color[]? _pixels;
    private object? _owner;

    public Minimap(GraphicsDevice device) => _device = device;

    public int PixelWidth { get; private set; }
    public int PixelHeight { get; private set; }

    /// <summary>True when <paramref name="owner"/> (the world scene) has not been baked yet.</summary>
    public bool NeedsBake(object owner) => !ReferenceEquals(owner, _owner);

    public void Store(object owner, Color[] pixels, int width, int height)
    {
        Clear();
        _owner = owner;
        _pixels = pixels;
        PixelWidth = width;
        PixelHeight = height;
    }

    public Texture2D? Get(int divisor)
    {
        if (_pixels is null)
            return null;
        divisor = Math.Max(1, divisor);
        if (_textures.TryGetValue(divisor, out var tex))
            return tex;

        var data = MinimapImage.Downsample(_pixels, PixelWidth, PixelHeight, divisor, Palette.All, out var w, out var h);
        tex = new Texture2D(_device, w, h);
        tex.SetData(data);
        _textures[divisor] = tex;
        return tex;
    }

    private void Clear()
    {
        foreach (var t in _textures.Values)
            t.Dispose();
        _textures.Clear();
        _pixels = null;
        _owner = null;
    }

    public void Dispose() => Clear();
}
