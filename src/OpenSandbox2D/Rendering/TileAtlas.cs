using OpenSandbox2D.World;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Bakes <see cref="TileDef"/> pixel grids into GPU textures once at load.
/// </summary>
public sealed class TileAtlas : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly TileCatalog _catalog;
    private readonly Dictionary<string, Texture2D> _textures = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public TileCatalog Catalog => _catalog;

    public TileAtlas(GraphicsDevice device, TileCatalog catalog)
    {
        _device = device;
        _catalog = catalog;
        foreach (var def in catalog.Defs.Values)
            _textures[def.Id] = Bake(def);
    }

    public bool TryGet(int terrainId, int mask, out Texture2D texture)
    {
        if (_catalog.TryResolve(terrainId, mask, out var def))
        {
            texture = _textures[def.Id];
            return true;
        }

        texture = null!;
        return false;
    }

    public bool TryGetAt(
        int terrainId,
        int tx,
        int ty,
        Func<int, int, int> tileAt,
        int width,
        int height,
        out Texture2D texture)
    {
        if (_catalog.TryResolveAt(
                terrainId, tx, ty, tileAt, width, height, out var def, TileColors.KeyForId))
        {
            texture = _textures[def.Id];
            return true;
        }

        texture = null!;
        return false;
    }

    public bool TryGetFill(int terrainId, int variantIndex, out Texture2D texture)
    {
        if (_catalog.TryResolveFill(terrainId, variantIndex, out var def) &&
            _textures.TryGetValue(def.Id, out texture!))
            return true;

        texture = null!;
        return false;
    }

    public Texture2D GetDef(string defId) => _textures[defId];

    public IReadOnlyCollection<string> DefIds => _textures.Keys;

    private Texture2D Bake(TileDef def)
    {
        var tex = new Texture2D(_device, def.Size, def.Size);
        tex.SetData(def.Pixels);
        return tex;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        foreach (var tex in _textures.Values)
            tex.Dispose();
        _textures.Clear();
    }
}
