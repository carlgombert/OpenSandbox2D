using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering;

public sealed class DecalAtlas : IDisposable
{
    private readonly Dictionary<string, SpriteDef> _defs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D> _textures = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public IReadOnlyDictionary<string, SpriteDef> Defs => _defs;

    public DecalAtlas(GraphicsDevice device, IEnumerable<SpriteDef> defs)
    {
        foreach (var def in defs)
        {
            _defs[def.Id] = def;
            var tex = new Texture2D(device, def.Width, def.Height);
            tex.SetData(def.Pixels);
            _textures[def.Id] = tex;
        }
    }

    public bool TryGet(string id, out SpriteDef def, out Texture2D texture)
    {
        if (_defs.TryGetValue(id, out def!) && _textures.TryGetValue(id, out texture!))
            return true;
        def = null!;
        texture = null!;
        return false;
    }

    public static DecalAtlas LoadFromDirectory(GraphicsDevice device, string decalsDir)
    {
        var defs = new List<SpriteDef>();
        if (Directory.Exists(decalsDir))
        {
            foreach (var path in Directory.EnumerateFiles(decalsDir, "*.decal.json", SearchOption.TopDirectoryOnly)
                         .OrderBy(p => p, StringComparer.Ordinal))
                defs.Add(SpriteDef.LoadFromFile(path));
        }

        return new DecalAtlas(device, defs);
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
