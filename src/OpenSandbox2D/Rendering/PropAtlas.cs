using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering;

public sealed class PropAtlas : IDisposable
{
    private readonly Dictionary<string, PropDef> _defs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D> _textures = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public IReadOnlyDictionary<string, PropDef> Defs => _defs;

    public PropAtlas(GraphicsDevice device, IEnumerable<PropDef> defs)
    {
        foreach (var def in defs)
        {
            _defs[def.Id] = def;
            var tex = new Texture2D(device, def.Width, def.Height);
            tex.SetData(def.Pixels);
            _textures[def.Id] = tex;
        }
    }

    public bool TryGet(string id, out PropDef def, out Texture2D texture)
    {
        if (_defs.TryGetValue(id, out def!) && _textures.TryGetValue(id, out texture!))
            return true;
        def = null!;
        texture = null!;
        return false;
    }

    public static PropAtlas LoadFromDirectory(GraphicsDevice device, string propsDir)
    {
        var defs = new List<PropDef>();
        if (Directory.Exists(propsDir))
        {
            foreach (var path in Directory.EnumerateFiles(propsDir, "*.prop.json", SearchOption.AllDirectories)
                         .OrderBy(p => p, StringComparer.Ordinal))
                defs.Add(PropDef.LoadFromFile(path));
        }

        return new PropAtlas(device, defs);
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
