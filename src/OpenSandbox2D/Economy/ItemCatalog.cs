using System.Text.Json;
using OpenSandbox2D.Decor;

namespace OpenSandbox2D.Economy;

public sealed class ItemCatalog
{
    private readonly Dictionary<string, ItemDef> _items;
    private readonly List<ItemDef> _list;

    public IReadOnlyList<ItemDef> Items => _list;

    public ItemCatalog(IReadOnlyList<ItemDef> items)
    {
        _list = items.ToList();
        _items = new Dictionary<string, ItemDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
            _items[item.Id] = item;
    }

    /// <summary>
    /// Looks an item up. A tiered Battle Royale gun (<c>rifle@3</c>) resolves to its base gun's entry.
    /// </summary>
    public bool TryGet(string id, out ItemDef def) =>
        _items.TryGetValue(id, out def!) || (BaseId(id) is { } b && _items.TryGetValue(b, out def!));

    private static string? BaseId(string id)
    {
        int at = id.IndexOf('@');
        return at > 0 ? id[..at] : null;
    }

    /// <summary>
    /// Every furniture piece is also a bag item (icon <c>icon_&lt;id&gt;</c>). furniture.json is the
    /// source for name and description; an items.json entry with the same id wins.
    /// </summary>
    public void AddFurniture(FurnitureCatalog furniture)
    {
        foreach (var f in furniture.Items)
        {
            if (_items.ContainsKey(f.Id))
                continue;
            var item = new ItemDef(f.Id, f.NameRu, f.NameEn, ItemCategory.Furniture, descriptionEn: f.DescriptionEn);
            _items[f.Id] = item;
            _list.Add(item);
        }
    }

    public ItemDef GetOrFallback(string id)
    {
        if (TryGet(id, out var def))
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
                d.Heal,
                d.Heavy,
                d.Droppable,
                d.StopsBleed,
                d.RestoresLimbs));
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
        public bool StopsBleed { get; set; }
        public bool RestoresLimbs { get; set; }
        public float Heavy { get; set; }
        public bool? Droppable { get; set; }
    }

    private sealed class NameDto
    {
        public string? Ru { get; set; }
        public string? En { get; set; }
    }
}
