using System.Text.Json;

namespace FreeTown.Economy;

public sealed class ItemCatalog
{
    private readonly Dictionary<string, ItemDef> _items;

    public IReadOnlyList<ItemDef> Items { get; }

    public ItemCatalog(IReadOnlyList<ItemDef> items)
    {
        Items = items;
        _items = new Dictionary<string, ItemDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
            _items[item.Id] = item;
    }

    public bool TryGet(string id, out ItemDef def) => _items.TryGetValue(id, out def!);

    public ItemDef GetOrFallback(string id)
    {
        if (_items.TryGetValue(id, out var def))
            return def;
        return new ItemDef(id, id, id, ItemCategory.Misc, icon: "icon_unknown");
    }

    public static ItemCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Items not found: {path}", path);

        var json = File.ReadAllText(path);
        var dtos = JsonSerializer.Deserialize<List<ItemDto>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("items.json null.");

        var list = new List<ItemDef>(dtos.Count);
        foreach (var d in dtos)
        {
            if (d.Name is null)
                throw new InvalidDataException($"Item '{d.Id}' missing name.");
            list.Add(new ItemDef(
                d.Id,
                d.Name.Ru ?? "",
                d.Name.En ?? "",
                ParseCategory(d.Category),
                d.Icon,
                d.Description?.En,
                d.MaxStack,
                d.Weapon,
                d.Heal));
        }

        return new ItemCatalog(list);
    }

    private static ItemCategory ParseCategory(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "consumable" => ItemCategory.Consumable,
            "furniture" => ItemCategory.Furniture,
            "weapon" => ItemCategory.Weapon,
            _ => ItemCategory.Misc
        };

    private sealed class ItemDto
    {
        public string Id { get; set; } = "";
        public NameDto? Name { get; set; }
        public string? Category { get; set; }
        public string? Icon { get; set; }
        public NameDto? Description { get; set; }
        public int MaxStack { get; set; }
        public string? Weapon { get; set; }
        public int Heal { get; set; }
    }

    private sealed class NameDto
    {
        public string? Ru { get; set; }
        public string? En { get; set; }
    }
}
