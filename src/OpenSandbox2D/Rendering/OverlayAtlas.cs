using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Bakes edge overlay defs (same pixel format as tiles/sprites) for adjacency blends.
/// </summary>
public sealed class OverlayAtlas : IDisposable
{
    private readonly Dictionary<string, Texture2D> _textures = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public TileEdgeRules Rules { get; }

    public IReadOnlyCollection<string> Ids => _textures.Keys;

    public OverlayAtlas(GraphicsDevice device, TileEdgeRules rules, IEnumerable<SpriteDef> overlays)
    {
        Rules = rules;
        foreach (var def in overlays)
        {
            var tex = new Texture2D(device, def.Width, def.Height);
            tex.SetData(def.Pixels);
            _textures[def.Id] = tex;
        }
    }

    public bool TryGet(string id, out Texture2D texture) =>
        _textures.TryGetValue(id, out texture!);

    public bool TryGetSize(string id, out int width, out int height)
    {
        if (_textures.TryGetValue(id, out var tex))
        {
            width = tex.Width;
            height = tex.Height;
            return true;
        }

        width = height = 0;
        return false;
    }

    public static OverlayAtlas Load(GraphicsDevice device, string dataDir, string overlaysDir)
    {
        var rules = TileEdgeRules.LoadFromFile(Path.Combine(dataDir, "tile_edges.json"));
        var defs = new List<SpriteDef>();
        if (Directory.Exists(overlaysDir))
        {
            foreach (var path in Directory.EnumerateFiles(overlaysDir, "*.overlay.json", SearchOption.TopDirectoryOnly)
                         .OrderBy(p => p, StringComparer.Ordinal))
            {
                // Overlay JSON uses SpriteDef shape (size or width/height).
                defs.Add(SpriteDef.LoadFromFile(path));
            }
        }

        // Facade window overlays live beside terrain edge overlays.
        var windowsDir = Path.Combine(Path.GetDirectoryName(overlaysDir) ?? overlaysDir, "windows");
        if (Directory.Exists(windowsDir))
        {
            foreach (var path in Directory.EnumerateFiles(windowsDir, "*.overlay.json", SearchOption.TopDirectoryOnly)
                         .OrderBy(p => p, StringComparer.Ordinal))
                defs.Add(SpriteDef.LoadFromFile(path));
        }

        return new OverlayAtlas(device, rules, defs);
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
