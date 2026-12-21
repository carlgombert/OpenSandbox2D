using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering;

/// <summary>Cached blob + per-prop silhouette textures. Baked at load.</summary>
public sealed class ShadowResources : IDisposable
{
    public const int BlobWidth = 24;
    public const int BlobHeight = 12;

    private readonly GraphicsDevice _device;
    private readonly Dictionary<string, SilhouetteCache> _silhouettes = new(StringComparer.OrdinalIgnoreCase);
    private Texture2D? _blob;
    private bool _disposed;

    public ShadowResources(GraphicsDevice device)
    {
        _device = device;
    }

    public Texture2D Blob
    {
        get
        {
            if (_blob is not null)
                return _blob;

            var alpha = BlobShadow.BakeEllipse(BlobWidth, BlobHeight);
            _blob = AlphaToTexture(BlobWidth, BlobHeight, alpha);
            return _blob;
        }
    }

    public void BakePropSilhouettes(
        IEnumerable<PropDef> props,
        float sunDirX,
        float sunDirY,
        float flatten,
        Func<string, Color[]>? pixelsOverride = null)
    {
        foreach (var tex in _silhouettes.Values)
            tex.Texture.Dispose();
        _silhouettes.Clear();

        foreach (var prop in props)
        {
            if (prop.Shadow.Mode != PropShadowMode.Silhouette)
                continue;

            var px = pixelsOverride is not null ? pixelsOverride(prop.Id) : prop.Pixels;
            var opaque = SilhouetteShadow.OpaqueFromRgba(
                prop.Width,
                prop.Height,
                (x, y) => px[y * prop.Width + x].A > 0);

            var baked = SilhouetteShadow.Bake(
                prop.Width,
                prop.Height,
                opaque,
                prop.AnchorX,
                prop.AnchorY,
                sunDirX,
                sunDirY,
                flatten);

            var tex = AlphaToTexture(baked.Width, baked.Height, baked.Alpha);
            _silhouettes[prop.Id] = new SilhouetteCache(tex, baked.OriginX, baked.OriginY);
        }
    }

    public bool TryGetSilhouette(string propId, out Texture2D texture, out int originX, out int originY)
    {
        if (_silhouettes.TryGetValue(propId, out var cache))
        {
            texture = cache.Texture;
            originX = cache.OriginX;
            originY = cache.OriginY;
            return true;
        }

        texture = null!;
        originX = originY = 0;
        return false;
    }

    public Texture2D CreateMapShadowTexture(byte[] alpha, int pixelWidth, int pixelHeight)
    {
        return AlphaToTexture(pixelWidth, pixelHeight, alpha);
    }

    private Texture2D AlphaToTexture(int width, int height, byte[] alpha)
    {
        var tex = new Texture2D(_device, width, height);
        var colors = new Color[width * height];
        // Premultiplied white mask for BlendState.AlphaBlend (RGB == A).
        for (var i = 0; i < colors.Length; i++)
        {
            var a = alpha[i];
            colors[i] = a == 0 ? Color.Transparent : new Color(a, a, a, a);
        }

        tex.SetData(colors);
        return tex;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _blob?.Dispose();
        foreach (var s in _silhouettes.Values)
            s.Texture.Dispose();
        _silhouettes.Clear();
    }

    private sealed class SilhouetteCache
    {
        public Texture2D Texture { get; }
        public int OriginX { get; }
        public int OriginY { get; }

        public SilhouetteCache(Texture2D texture, int originX, int originY)
        {
            Texture = texture;
            OriginX = originX;
            OriginY = originY;
        }
    }
}
