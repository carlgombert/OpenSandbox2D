using System.Text.Json;

namespace FreeTown.Art;

/// <summary>Loads tile defs + autotiles for studio map preview (mirrors game TileCatalog resolve).</summary>
public sealed class TilePreviewCatalog
{
    private readonly Dictionary<string, CharGrid> _grids = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _sizes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, AutotileSetData> _autotiles = new();
    private readonly Dictionary<int, string> _singles = new();
    private readonly PaletteTable _palette;

    public PaletteTable Palette => _palette;

    public TilePreviewCatalog(PaletteTable palette) => _palette = palette;

    public static TilePreviewCatalog Load(string contentRoot)
    {
        var palette = PaletteTable.Load(Path.Combine(contentRoot, "data", "palette.json"));
        var catalog = new TilePreviewCatalog(palette);
        var tilesDir = Path.Combine(contentRoot, "tiles");

        foreach (var path in Directory.EnumerateFiles(tilesDir, "*.tile.json"))
        {
            var doc = TileArtDocument.Load(path);
            catalog._grids[doc.Id] = doc.Grid;
            catalog._sizes[doc.Id] = doc.Size;
        }

        var setsDir = Path.Combine(tilesDir, "sets");
        if (Directory.Exists(setsDir))
        {
            foreach (var path in Directory.EnumerateFiles(setsDir, "*.autotile.json"))
            {
                var set = AutotileSetData.Load(path);
                catalog._autotiles[set.TileId] = set;
            }
        }

        var singlesPath = Path.Combine(tilesDir, "singles.json");
        if (File.Exists(singlesPath))
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(singlesPath),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
            foreach (var (k, v) in raw)
            {
                if (int.TryParse(k, out var id))
                    catalog._singles[id] = v.Trim();
            }
        }

        return catalog;
    }

    /// <summary>Terrains that draw a single fill; adjacency blends come from edge overlays.</summary>
    public static bool UsesFillOnly(int terrainId) =>
        terrainId is >= 1 and <= 3 or 5 or (>= 8 and <= 15) or (>= 25 and <= 27);

    public bool TryBakeAt(
        int terrainId,
        int tx,
        int ty,
        Func<int, int, int> tileAt,
        int width,
        int height,
        out Rgba[] pixels,
        out int size)
    {
        pixels = Array.Empty<Rgba>();
        size = 16;
        if (!TryResolveId(terrainId, tx, ty, tileAt, width, height, out var defId))
            return false;
        if (!_grids.TryGetValue(defId, out var grid))
            return false;
        pixels = grid.Bake(_palette);
        size = _sizes.TryGetValue(defId, out var s) ? s : grid.Width;
        return true;
    }

    public bool TryBakeDef(string defId, out Rgba[] pixels, out int size)
    {
        pixels = Array.Empty<Rgba>();
        size = 16;
        if (!_grids.TryGetValue(defId, out var grid))
            return false;
        pixels = grid.Bake(_palette);
        size = _sizes.TryGetValue(defId, out var s) ? s : grid.Width;
        return true;
    }

    private bool TryResolveId(
        int terrainId,
        int tx,
        int ty,
        Func<int, int, int> tileAt,
        int width,
        int height,
        out string defId)
    {
        if (terrainId == BuildingPerspective.BuildingId ||
            terrainId == BuildingPerspective.StationId)
        {
            defId = BuildingPerspective.PickBuildingDef(tileAt, width, height, tx, ty);
            if (_grids.ContainsKey(defId))
                return true;
            if (terrainId == BuildingPerspective.StationId && _grids.ContainsKey("station_roof"))
            {
                defId = "station_roof";
                return true;
            }

            if (_grids.ContainsKey("building_roof"))
            {
                defId = "building_roof";
                return true;
            }

            defId = "";
            return false;
        }

        if (terrainId == BuildingPerspective.DoorId)
        {
            defId = BuildingPerspective.PickDoorDef(tileAt, width, height, tx, ty);
            if (_grids.ContainsKey(defId))
                return true;
            if (_grids.ContainsKey("door_lower"))
            {
                defId = "door_lower";
                return true;
            }

            defId = "";
            return false;
        }

        // Ground terrains: fill only; adjacency blends come from edge overlays.
        if (UsesFillOnly(terrainId) && _autotiles.TryGetValue(terrainId, out var fillSet))
        {
            defId = fillSet.Fallback;
            return _grids.ContainsKey(defId);
        }

        if (_autotiles.TryGetValue(terrainId, out var set))
        {
            var mask = AutotileMask.Compute(tileAt, width, height, tx, ty, terrainId);
            defId = set.Resolve(mask);
            return _grids.ContainsKey(defId);
        }

        if (_singles.TryGetValue(terrainId, out defId!))
            return _grids.ContainsKey(defId);

        defId = "";
        return false;
    }
}
