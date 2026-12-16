using System.Text.Json;

namespace OpenSandbox2D.Art;

/// <summary>Studio preview for edge + window overlays (mirrors game OverlayAtlas content).</summary>
public sealed class OverlayPreviewCatalog
{
    private readonly Dictionary<string, CharGrid> _grids = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (int W, int H)> _sizes = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _windowIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly PaletteTable _palette;
    private readonly Dictionary<int, string> _terrainKeys;
    private readonly List<TileEdgeRule> _rules;

    public OverlayPreviewCatalog(
        PaletteTable palette,
        IEnumerable<TileEdgeRule> rules,
        IReadOnlyDictionary<int, string> terrainKeys)
    {
        _palette = palette;
        _rules = rules.ToList();
        _terrainKeys = new Dictionary<int, string>(terrainKeys);
    }

    public IReadOnlyCollection<string> WindowIds => _windowIds;

    public static OverlayPreviewCatalog Load(string contentRoot, PaletteTable palette)
    {
        var rulesPath = Path.Combine(contentRoot, "data", "tile_edges.json");
        var rules = TileEdgeRule.LoadAll(rulesPath);

        var keys = new Dictionary<int, string>();
        var kindsPath = Path.Combine(contentRoot, "data", "tile_kinds.json");
        if (File.Exists(kindsPath))
        {
            foreach (var kind in TileKindInfo.Load(kindsPath))
                keys[kind.Id] = kind.Key;
        }

        var catalog = new OverlayPreviewCatalog(palette, rules, keys);
        var tilesDir = Path.Combine(contentRoot, "tiles");
        LoadOverlayDir(catalog, Path.Combine(tilesDir, "overlays"), windows: false);
        LoadOverlayDir(catalog, Path.Combine(tilesDir, "windows"), windows: true);
        return catalog;
    }

    private static void LoadOverlayDir(OverlayPreviewCatalog catalog, string dir, bool windows)
    {
        if (!Directory.Exists(dir))
            return;
        foreach (var path in Directory.EnumerateFiles(dir, "*.overlay.json"))
        {
            var doc = OverlayArtDocument.Load(path);
            catalog._grids[doc.Id] = doc.Grid;
            catalog._sizes[doc.Id] = (doc.Width, doc.Height);
            if (windows)
                catalog._windowIds.Add(doc.Id);
        }
    }

    public bool TryBake(string id, out Rgba[] pixels, out int width, out int height)
    {
        pixels = Array.Empty<Rgba>();
        width = height = 0;
        if (!_grids.TryGetValue(id, out var grid))
            return false;
        pixels = grid.Bake(_palette);
        if (_sizes.TryGetValue(id, out var size))
        {
            width = size.W;
            height = size.H;
        }
        else
        {
            width = grid.Width;
            height = grid.Height;
        }

        return true;
    }

    public IReadOnlyList<string> CollectEdgeOverlayIds(
        Func<int, int, int> tileAt,
        int mapWidth,
        int mapHeight,
        int tx,
        int ty,
        int selfTerrainId)
    {
        var result = new List<string>(8);
        if (SkipTerrain(selfTerrainId))
            return result;
        if (!_terrainKeys.TryGetValue(selfTerrainId, out var selfKey) || string.IsNullOrEmpty(selfKey))
            return result;

        var nId = NeighborId(tileAt, mapWidth, mapHeight, tx, ty - 1);
        var eId = NeighborId(tileAt, mapWidth, mapHeight, tx + 1, ty);
        var sId = NeighborId(tileAt, mapWidth, mapHeight, tx, ty + 1);
        var wId = NeighborId(tileAt, mapWidth, mapHeight, tx - 1, ty);

        TrySide(selfKey, nId, out var nPrefix);
        TrySide(selfKey, eId, out var ePrefix);
        TrySide(selfKey, sId, out var sPrefix);
        TrySide(selfKey, wId, out var wPrefix);

        if (nPrefix is not null) result.Add(nPrefix + "_n");
        if (ePrefix is not null) result.Add(ePrefix + "_e");
        if (sPrefix is not null) result.Add(sPrefix + "_s");
        if (wPrefix is not null) result.Add(wPrefix + "_w");

        if (nPrefix is not null && ePrefix is not null &&
            string.Equals(nPrefix, ePrefix, StringComparison.OrdinalIgnoreCase))
            result.Add(nPrefix + "_ne");
        if (nPrefix is not null && wPrefix is not null &&
            string.Equals(nPrefix, wPrefix, StringComparison.OrdinalIgnoreCase))
            result.Add(nPrefix + "_nw");
        if (sPrefix is not null && ePrefix is not null &&
            string.Equals(sPrefix, ePrefix, StringComparison.OrdinalIgnoreCase))
            result.Add(sPrefix + "_se");
        if (sPrefix is not null && wPrefix is not null &&
            string.Equals(sPrefix, wPrefix, StringComparison.OrdinalIgnoreCase))
            result.Add(sPrefix + "_sw");

        return result;
    }

    private void TrySide(string selfKey, int neighborId, out string? prefix)
    {
        prefix = null;
        if (neighborId <= 0 || SkipTerrain(neighborId))
            return;
        if (!_terrainKeys.TryGetValue(neighborId, out var nKey) || string.IsNullOrEmpty(nKey))
            return;
        if (string.Equals(nKey, selfKey, StringComparison.OrdinalIgnoreCase))
            return;
        foreach (var rule in _rules)
        {
            if (string.Equals(rule.SelfKey, selfKey, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(rule.NeighborKey, nKey, StringComparison.OrdinalIgnoreCase))
            {
                prefix = rule.OverlayPrefix;
                return;
            }
        }
    }

    private static bool SkipTerrain(int id) =>
        BuildingPerspective.IsStructure(id) || id == 6 ||
        id is >= 16 and <= 24 or (>= 28 and <= 32);

    private static int NeighborId(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        if (tx < 0 || ty < 0 || tx >= width || ty >= height)
            return 0;
        return tileAt(tx, ty);
    }
}

public readonly record struct TileEdgeRule(string SelfKey, string NeighborKey, string OverlayPrefix)
{
    public static List<TileEdgeRule> LoadAll(string path)
    {
        var list = new List<TileEdgeRule>();
        if (!File.Exists(path))
            return list;

        var dto = JsonSerializer.Deserialize<Dto>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        if (dto?.Rules is null)
            return list;

        foreach (var r in dto.Rules)
        {
            if (string.IsNullOrWhiteSpace(r.Self) || string.IsNullOrWhiteSpace(r.Neighbor) ||
                string.IsNullOrWhiteSpace(r.Overlay))
                continue;
            list.Add(new TileEdgeRule(r.Self.Trim(), r.Neighbor.Trim(), r.Overlay.Trim()));
        }

        return list;
    }

    private sealed class Dto
    {
        public List<RuleDto>? Rules { get; set; }
    }

    private sealed class RuleDto
    {
        public string Self { get; set; } = "";
        public string Neighbor { get; set; } = "";
        public string Overlay { get; set; } = "";
    }
}

public sealed class OverlayArtDocument
{
    public string Id { get; set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public CharGrid Grid { get; private set; }
    public string? SourcePath { get; set; }

    public OverlayArtDocument(string id, int width, int height, CharGrid grid)
    {
        Id = id;
        Width = width;
        Height = height;
        Grid = grid;
    }

    /// <summary>Blank facade window canvas with common glass/frame char map and a 1px ink border.</summary>
    public static OverlayArtDocument Create(string id, int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));

        var grid = new CharGrid(width, height);
        grid.Chars.Clear();
        grid.Chars['.'] = "";
        grid.Chars['e'] = "ink";
        grid.Chars['f'] = "windowdark";
        grid.Chars['g'] = "window";
        grid.Chars['h'] = "windowlight";
        grid.Chars['w'] = "warmgrey";

        if (width >= 3 && height >= 3)
        {
            for (var x = 1; x < width - 1; x++)
            {
                grid.SetPixel(x, 1, 'e');
                grid.SetPixel(x, height - 2, 'e');
            }

            for (var y = 1; y < height - 1; y++)
            {
                grid.SetPixel(1, y, 'e');
                grid.SetPixel(width - 2, y, 'e');
            }
        }

        return new OverlayArtDocument(id, width, height, grid);
    }

    public static OverlayArtDocument Load(string path)
    {
        var dto = JsonSerializer.Deserialize<Dto>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException($"overlay null: {path}");

        if (string.IsNullOrWhiteSpace(dto.Id))
            throw new InvalidDataException($"overlay id required: {path}");

        var width = dto.Width > 0 ? dto.Width : dto.Size > 0 ? dto.Size : 16;
        var height = dto.Height > 0 ? dto.Height : dto.Size > 0 ? dto.Size : 16;
        if (dto.Pixels is null)
            throw new InvalidDataException($"overlay pixels required: {path}");

        var grid = new CharGrid(width, height);
        grid.Chars.Clear();
        foreach (var (ch, name) in CharGrid.CharsFromDto(dto.Chars))
            grid.Chars[ch] = name;
        if (!grid.Chars.ContainsKey('.'))
            grid.Chars['.'] = "";
        grid.LoadPixels(dto.Pixels);
        return new OverlayArtDocument(dto.Id.Trim(), width, height, grid) { SourcePath = path };
    }

    public void Save(string path)
    {
        var dto = new
        {
            id = Id,
            width = Width,
            height = Height,
            chars = CharGrid.CharsToDto(Grid.Chars),
            pixels = Grid.ToPixelRows()
        };
        File.WriteAllText(path, JsonSerializer.Serialize(dto, CharGrid.JsonWrite) + Environment.NewLine);
        SourcePath = path;
    }

    private sealed class Dto
    {
        public string Id { get; set; } = "";
        public int Size { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public Dictionary<string, string?>? Chars { get; set; }
        public List<string>? Pixels { get; set; }
    }
}
