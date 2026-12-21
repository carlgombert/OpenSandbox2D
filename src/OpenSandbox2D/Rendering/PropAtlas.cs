using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Rendering;

public sealed class PropAtlas : IDisposable
{
    private readonly Dictionary<string, PropDef> _defs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D> _textures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Color[]> _seasonPixels = new(StringComparer.OrdinalIgnoreCase);
    private SeasonStage? _appliedStage;
    private bool _disposed;

    public IReadOnlyDictionary<string, PropDef> Defs => _defs;
    public SeasonStage? AppliedStage => _appliedStage;

    public Color[] CurrentPixels(string id) =>
        _seasonPixels.TryGetValue(id, out var px) ? px : _defs[id].Pixels;

    /// <summary>Re-uploads outdoor prop textures with palette-only seasonal pixel transforms.</summary>
    public void ApplySeason(SeasonStage stage)
    {
        if (_disposed || _appliedStage == stage)
            return;
        _appliedStage = stage;
        _seasonPixels.Clear();

        foreach (var (id, def) in _defs)
        {
            if (!_textures.TryGetValue(id, out var tex))
                continue;
            var transformed = SeasonArt.TransformProp(def, stage);
            if (transformed is not null)
            {
                _seasonPixels[id] = transformed;
                tex.SetData(transformed);
            }
            else
            {
                tex.SetData(def.Pixels);
            }
        }
    }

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

    public static PropAtlas LoadFromDirectory(GraphicsDevice device, string propsDir) =>
        new(device, LoadDefs(propsDir));

    /// <summary>Every prop definition under <paramref name="propsDir"/>, in a stable order. No GPU needed.</summary>
    public static IReadOnlyList<PropDef> LoadDefs(string propsDir)
    {
        var defs = new List<PropDef>();
        if (Directory.Exists(propsDir))
        {
            foreach (var path in Directory.EnumerateFiles(propsDir, "*.prop.json", SearchOption.AllDirectories)
                         .OrderBy(p => p, StringComparer.Ordinal))
                defs.Add(PropDef.LoadFromFile(path));
        }
        return defs;
    }

    /// <summary>
    /// Prop definitions by id, as the game's atlas holds them. Pass this to <see cref="World.MapLoader"/> wherever
    /// a map is loaded without graphics (training, tools, tests): without it every solid prop gets a 16-px stub
    /// hitbox instead of its real size.
    /// </summary>
    public static IReadOnlyDictionary<string, PropDef> LoadDefMap(string propsDir)
    {
        var map = new Dictionary<string, PropDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in LoadDefs(propsDir))
            map[def.Id] = def;
        return map;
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
