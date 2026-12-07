using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Rendering;

public sealed class SpriteFactory
{
    private readonly GraphicsDevice _device;
    private readonly Dictionary<string, Texture2D> _cache = new();
    private Texture2D? _white;

    public SpriteFactory(GraphicsDevice device)
    {
        _device = device;
    }

    public Texture2D WhitePixel
    {
        get
        {
            if (_white is not null)
                return _white;

            _white = new Texture2D(_device, 1, 1);
            _white.SetData(new[] { Color.White });
            _cache["__white"] = _white;
            return _white;
        }
    }

    public Texture2D Get(string name)
    {
        if (_cache.TryGetValue(name, out var tex))
            return tex;

        // Placeholder until PNGs exist: flat palette-colored block.
        tex = CreatePlaceholder(name);
        _cache[name] = tex;
        return tex;
    }

    private Texture2D CreatePlaceholder(string name)
    {
        var color = PlaceholderColor(name);
        var tex = new Texture2D(_device, 16, 16);
        var data = new Color[16 * 16];
        for (var i = 0; i < data.Length; i++)
            data[i] = color;
        tex.SetData(data);
        return tex;
    }

    private static Color PlaceholderColor(string name)
    {
        var hash = name.GetHashCode();
        var colors = Palette.All;
        var index = Math.Abs(hash) % colors.Count;
        return colors[index];
    }
}
