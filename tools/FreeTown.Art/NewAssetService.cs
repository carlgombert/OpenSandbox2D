using System.Text.Json;

namespace FreeTown.Art;

public enum TerrainWiring
{
    /// <summary>One tile + singles.json entry (flowers, rail, furniture-as-terrain).</summary>
    Single,
    /// <summary>Fill tile + minimal autotile set (terrain that will grow edge variants).</summary>
    AutotileFill
}

public sealed record NewTerrainResult(
    TileKindInfo Kind,
    string TilePath,
    string TileId,
    string? AutotilePath,
    bool WiredAsSingle);

/// <summary>Creates palette-index assets under content/ and wires terrain characteristics.</summary>
public sealed class NewAssetService
{
    private readonly string _contentRoot;
    private readonly PaletteTable _palette;

    public NewAssetService(string contentRoot, PaletteTable palette)
    {
        _contentRoot = contentRoot;
        _palette = palette;
    }

    public string CreatePixelTile(string id, string fillPalette, int size = 16)
    {
        id = AssetId.Normalize(id);
        AssetId.EnsureValid(id, "tile id");
        EnsurePalette(fillPalette);
        var path = Path.Combine(_contentRoot, "tiles", $"{id}.tile.json");
        EnsureFileMissing(path);
        var doc = TileArtDocument.Create(id, size);
        doc.Grid.Chars['a'] = fillPalette.Trim().ToLowerInvariant();
        doc.Save(path);
        return path;
    }

    public NewTerrainResult CreateTerrain(
        string key,
        string palette,
        string nameEn,
        string nameRu,
        TerrainWiring wiring,
        int size = 16,
        bool solid = false)
    {
        key = AssetId.Normalize(key);
        AssetId.EnsureValid(key, "terrain key");
        EnsurePalette(palette);
        if (string.IsNullOrWhiteSpace(nameEn) || string.IsNullOrWhiteSpace(nameRu))
            throw new ArgumentException("Both English and Russian names are required");

        var kindsPath = Path.Combine(_contentRoot, "data", "tile_kinds.json");
        var kinds = TileKindDocument.Load(kindsPath);
        if (kinds.KeyExists(key))
            throw new InvalidOperationException($"Terrain key already exists: {key}");

        var kind = kinds.Add(key, palette, nameEn, nameRu, solid);
        string tileId;
        string tilePath;
        string? autotilePath = null;
        var wiredSingle = wiring == TerrainWiring.Single;

        if (wiring == TerrainWiring.Single)
        {
            tileId = key;
            tilePath = CreatePixelTile(tileId, palette, size);
            var singles = SinglesDocument.Load(Path.Combine(_contentRoot, "tiles", "singles.json"));
            singles.Set(kind.Id, tileId);
            singles.Save();
        }
        else
        {
            tileId = $"{key}_fill";
            tilePath = CreatePixelTile(tileId, palette, size);
            autotilePath = WriteMinimalAutotile(key, kind.Id, tileId);
        }

        kinds.Save();
        return new NewTerrainResult(kind, tilePath, tileId, autotilePath, wiredSingle);
    }

    /// <summary>
    /// Map-brush terrain + autotile set that points at an existing .tile.json (no new pixel art).
    /// </summary>
    public NewTerrainResult WireAutotileTerrain(
        string key,
        string palette,
        string nameEn,
        string nameRu,
        string fallbackTileId,
        bool solid = false)
    {
        key = AssetId.Normalize(key);
        AssetId.EnsureValid(key, "terrain key");
        fallbackTileId = AssetId.Normalize(fallbackTileId);
        AssetId.EnsureValid(fallbackTileId, "fallback tile id");
        EnsurePalette(palette);
        if (string.IsNullOrWhiteSpace(nameEn) || string.IsNullOrWhiteSpace(nameRu))
            throw new ArgumentException("Both English and Russian names are required");

        var tilePath = Path.Combine(_contentRoot, "tiles", $"{fallbackTileId}.tile.json");
        if (!File.Exists(tilePath))
            throw new FileNotFoundException($"Tile art not found: {fallbackTileId}.tile.json", tilePath);

        var kindsPath = Path.Combine(_contentRoot, "data", "tile_kinds.json");
        var kinds = TileKindDocument.Load(kindsPath);
        if (kinds.KeyExists(key))
            throw new InvalidOperationException($"Terrain key already exists: {key}");

        var autotilePath = Path.Combine(_contentRoot, "tiles", "sets", $"{key}.autotile.json");
        if (File.Exists(autotilePath))
            throw new InvalidOperationException($"Autotile set already exists: {key}.autotile.json");

        var kind = kinds.Add(key, palette, nameEn, nameRu, solid);
        WriteMinimalAutotile(key, kind.Id, fallbackTileId);
        kinds.Save();
        return new NewTerrainResult(kind, tilePath, fallbackTileId, autotilePath, WiredAsSingle: false);
    }

    public string CreateCharacter(string id, int frameWidth = 16, int frameHeight = 24, int frameCount = 4)
    {
        id = AssetId.Normalize(id);
        AssetId.EnsureValid(id, "character id");
        var path = Path.Combine(_contentRoot, "sprites", $"{id}.character.json");
        EnsureFileMissing(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var doc = CharacterArtDocument.Create(id, frameWidth, frameHeight, frameCount);
        doc.Save(path);
        return path;
    }

    public string CreatePortrait(string id, int size = 64)
    {
        id = AssetId.Normalize(id);
        AssetId.EnsureValid(id, "portrait id");
        var dir = Path.Combine(_contentRoot, "portraits");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{id}.portrait.json");
        EnsureFileMissing(path);
        var doc = PortraitArtDocument.Create(id, size);
        doc.Save(path);
        return path;
    }

    public string CreateProp(string id, int width = 16, int height = 24, string fillPalette = "bark")
    {
        id = AssetId.Normalize(id);
        AssetId.EnsureValid(id, "prop id");
        EnsurePalette(fillPalette);
        var dir = Path.Combine(_contentRoot, "props");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{id}.prop.json");
        EnsureFileMissing(path);
        var doc = PropArtDocument.Create(id, width, height, fillPalette);
        doc.Save(path);
        return path;
    }

    public string CreateMap(string id, int width, int height, int fillTileId = 1, bool fillSolid = false)
    {
        id = AssetId.Normalize(id);
        AssetId.EnsureValid(id, "map id");
        var dir = Path.Combine(_contentRoot, "maps");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{id}.json");
        EnsureFileMissing(path);
        var doc = MapDocument.Create(id, width, height, fillTileId, fillSolid);
        doc.Save(path);
        return path;
    }

    /// <summary>
    /// Facade window overlay under content/tiles/windows/. Size is in tiles (16px each by default).
    /// </summary>
    public string CreateWindow(string id, int widthTiles, int heightTiles, int tileSize = 16)
    {
        id = AssetId.Normalize(id);
        AssetId.EnsureValid(id, "window id");
        widthTiles = Math.Clamp(widthTiles, 1, 4);
        heightTiles = Math.Clamp(heightTiles, 1, 4);
        if (tileSize < 8 || tileSize > 64)
            throw new ArgumentOutOfRangeException(nameof(tileSize));

        var dir = Path.Combine(_contentRoot, "tiles", "windows");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{id}.overlay.json");
        EnsureFileMissing(path);
        var doc = OverlayArtDocument.Create(id, widthTiles * tileSize, heightTiles * tileSize);
        doc.Save(path);
        return path;
    }

    private string WriteMinimalAutotile(string key, int tileId, string fillTileId)
    {
        var dir = Path.Combine(_contentRoot, "tiles", "sets");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{key}.autotile.json");
        EnsureFileMissing(path);
        var dto = new
        {
            key,
            tileId,
            fallback = fillTileId,
            masks = new Dictionary<string, string>
            {
                ["0"] = fillTileId,
                ["15"] = fillTileId
            }
        };
        File.WriteAllText(path, JsonSerializer.Serialize(dto, CharGrid.JsonWrite) + Environment.NewLine);
        return path;
    }

    private void EnsurePalette(string name)
    {
        var key = name.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(key))
            throw new ArgumentException("palette required");
        if (!_palette.Names.Any(n => string.Equals(n, key, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"Unknown palette name: {key}");
    }

    private static void EnsureFileMissing(string path)
    {
        if (File.Exists(path))
            throw new InvalidOperationException($"File already exists: {path}");
    }
}
