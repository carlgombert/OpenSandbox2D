using System.Text.Json;

namespace OpenSandbox2D.Decor;

public sealed class FurnitureCatalog
{
    private readonly Dictionary<string, FurnitureDef> _items;
    private readonly Dictionary<string, IReadOnlyList<PlacedFurniture>> _defaults;

    public IReadOnlyList<FurnitureDef> Items { get; }

    public FurnitureCatalog(
        IReadOnlyList<FurnitureDef> items,
        IReadOnlyDictionary<string, IReadOnlyList<PlacedFurniture>>? defaults = null)
    {
        Items = items;
        _items = new Dictionary<string, FurnitureDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
            _items[item.Id] = item;

        _defaults = new Dictionary<string, IReadOnlyList<PlacedFurniture>>(StringComparer.OrdinalIgnoreCase);
        if (defaults is null)
            return;

        foreach (var (mapId, list) in defaults)
            _defaults[mapId] = list;
    }

    public bool TryGet(string id, out FurnitureDef def) => _items.TryGetValue(id, out def!);

    public FurnitureDef Get(string id) =>
        _items.TryGetValue(id, out var def)
            ? def
            : throw new KeyNotFoundException($"Unknown furniture '{id}'.");

    public IReadOnlyList<PlacedFurniture> DefaultsFor(string mapId) =>
        _defaults.TryGetValue(mapId, out var list) ? list : Array.Empty<PlacedFurniture>();

    public static FurnitureCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Furniture catalog not found: {path}", path);

        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<CatalogDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("furniture.json null.");

        if (dto.Items is null || dto.Items.Count == 0)
            throw new InvalidDataException("furniture.json needs at least one item.");

        var items = new List<FurnitureDef>(dto.Items.Count);
        foreach (var d in dto.Items)
        {
            if (d.Name is null)
                throw new InvalidDataException($"Furniture '{d.Id}' missing name.");
            items.Add(new FurnitureDef(
                d.Id,
                d.Name.Ru ?? "",
                d.Name.En ?? "",
                d.Prop ?? d.Id,
                d.Width <= 0 ? 1 : d.Width,
                d.Height <= 0 ? 1 : d.Height,
                d.Solid,
                d.Price,
                d.Use,
                d.Category,
                d.Description?.En,
                ParsePlacement(d.Placement),
                d.Rotations));
        }

        var defaults = new Dictionary<string, IReadOnlyList<PlacedFurniture>>(StringComparer.OrdinalIgnoreCase);
        if (dto.Defaults is not null)
        {
            foreach (var (mapId, placements) in dto.Defaults)
            {
                var list = new List<PlacedFurniture>();
                if (placements is not null)
                {
                    foreach (var p in placements)
                        list.Add(new PlacedFurniture(p.Id ?? "", p.X, p.Y, p.R));
                }

                defaults[mapId] = list;
            }
        }

        return new FurnitureCatalog(items, defaults);
    }

    private static FurniturePlacement ParsePlacement(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "wall" => FurniturePlacement.Wall,
            "rug" => FurniturePlacement.Rug,
            _ => FurniturePlacement.Floor
        };

    private sealed class CatalogDto
    {
        public List<ItemDto>? Items { get; set; }
        public Dictionary<string, List<PlacementDto>>? Defaults { get; set; }
    }

    private sealed class ItemDto
    {
        public string Id { get; set; } = "";
        public NameDto? Name { get; set; }
        public string? Prop { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Solid { get; set; } = true;
        public int Price { get; set; }
        public string? Use { get; set; }
        public string? Category { get; set; }
        public NameDto? Description { get; set; }
        public string? Placement { get; set; }
        public List<string>? Rotations { get; set; }
    }

    private sealed class NameDto
    {
        public string? Ru { get; set; }
        public string? En { get; set; }
    }

    private sealed class PlacementDto
    {
        public string? Id { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int R { get; set; }
    }
}
