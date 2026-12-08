using System.Text.Json;

namespace FreeTown.Economy;

public sealed class ShopCatalog
{
    private readonly Dictionary<string, ShopDef> _byId;
    private readonly Dictionary<string, ShopDef> _byMap;

    public IReadOnlyList<ShopDef> Shops { get; }

    public ShopCatalog(IReadOnlyList<ShopDef> shops)
    {
        Shops = shops;
        _byId = new Dictionary<string, ShopDef>(StringComparer.OrdinalIgnoreCase);
        _byMap = new Dictionary<string, ShopDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var shop in shops)
        {
            _byId[shop.Id] = shop;
            _byMap[shop.MapId] = shop;
        }
    }

    public bool TryGet(string id, out ShopDef shop) => _byId.TryGetValue(id, out shop!);

    public bool TryGetForMap(string mapId, out ShopDef shop) =>
        _byMap.TryGetValue(mapId, out shop!);

    public static ShopCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Shops not found: {path}", path);

        var json = File.ReadAllText(path);
        var dtos = JsonSerializer.Deserialize<List<ShopDto>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("shops.json null.");

        var list = new List<ShopDef>(dtos.Count);
        foreach (var d in dtos)
        {
            if (d.Name is null)
                throw new InvalidDataException($"Shop '{d.Id}' missing name.");
            list.Add(new ShopDef(
                d.Id,
                d.Map ?? "",
                d.Name.Ru ?? "",
                d.Name.En ?? "",
                d.Stock ?? new List<string>()));
        }

        return new ShopCatalog(list);
    }

    private sealed class ShopDto
    {
        public string Id { get; set; } = "";
        public string? Map { get; set; }
        public NameDto? Name { get; set; }
        public List<string>? Stock { get; set; }
    }

    private sealed class NameDto
    {
        public string? Ru { get; set; }
        public string? En { get; set; }
    }
}
