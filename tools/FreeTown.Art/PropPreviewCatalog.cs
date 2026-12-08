using System.Text.Json;

namespace FreeTown.Art;

/// <summary>Studio-side prop defs for map preview / placement (mirrors game PropDef art).</summary>
public sealed class PropPreviewCatalog
{
    private readonly Dictionary<string, PropPreviewDef> _defs = new(StringComparer.OrdinalIgnoreCase);
    private readonly PaletteTable _palette;

    public PropPreviewCatalog(PaletteTable palette) => _palette = palette;

    public IReadOnlyCollection<PropPreviewDef> All => _defs.Values;

    public static PropPreviewCatalog Load(string contentRoot, PaletteTable? palette = null)
    {
        palette ??= PaletteTable.Load(Path.Combine(contentRoot, "data", "palette.json"));
        var catalog = new PropPreviewCatalog(palette);
        var propsDir = Path.Combine(contentRoot, "props");
        if (!Directory.Exists(propsDir))
            return catalog;

        foreach (var path in Directory.EnumerateFiles(propsDir, "*.prop.json")
                     .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            var def = PropPreviewDef.Load(path);
            catalog._defs[def.Id] = def;
        }

        return catalog;
    }

    public bool TryGet(string id, out PropPreviewDef def) => _defs.TryGetValue(id, out def!);

    public bool TryBake(string id, out Rgba[] pixels, out PropPreviewDef def)
    {
        pixels = Array.Empty<Rgba>();
        if (!_defs.TryGetValue(id, out def!))
            return false;
        pixels = def.Grid.Bake(_palette);
        return true;
    }
}

public sealed class PropPreviewDef
{
    public PropPreviewDef(
        string id,
        int width,
        int height,
        int anchorX,
        int anchorY,
        CharGrid grid,
        HitboxRect hitbox)
    {
        Id = id;
        Width = width;
        Height = height;
        AnchorX = anchorX;
        AnchorY = anchorY;
        Grid = grid;
        Hitbox = hitbox;
    }

    public string Id { get; }
    public int Width { get; }
    public int Height { get; }
    public int AnchorX { get; }
    public int AnchorY { get; }
    public CharGrid Grid { get; }
    public HitboxRect Hitbox { get; }
    public string Display => Id;

    public static PropPreviewDef Load(string path)
    {
        var doc = PropArtDocument.Load(path);
        return new PropPreviewDef(
            doc.Id,
            doc.Width,
            doc.Height,
            doc.AnchorX,
            doc.AnchorY,
            doc.Grid,
            doc.Hitbox);
    }
}
