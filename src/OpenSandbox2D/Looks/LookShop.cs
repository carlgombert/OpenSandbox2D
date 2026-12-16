using System.Text.Json;

namespace OpenSandbox2D.Looks;

/// <summary>
/// A shop that changes how the player looks (look_shops.json): the barber sells haircuts and hair
/// colour, the clothes shop sells outfits. The player uses a spot on the shop's map (the chair,
/// the fitting booth) while the shop is open and its owner is at work.
/// </summary>
public sealed record LookShopDef(
    string Id,
    string MapId,
    string NameEn,
    IReadOnlyList<LookSlot> Slots,
    float SpotX,
    float SpotY,
    float Radius,
    string PromptEn,
    string? OwnerId,
    float? OpenHour,
    float? CloseHour,
    string ClosedEn,
    bool Free = false)
{
    public bool Sells(LookSlot slot) => Slots.Contains(slot);
}

/// <summary>Every look shop, by id and by map.</summary>
public sealed class LookShopCatalog
{
    private readonly Dictionary<string, LookShopDef> _byId = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<LookShopDef> Shops { get; }

    public LookShopCatalog(IReadOnlyList<LookShopDef> shops)
    {
        Shops = shops;
        foreach (var s in shops)
        {
            if (!_byId.TryAdd(s.Id, s))
                throw new InvalidDataException($"look_shops.json: '{s.Id}' listed twice.");
        }
    }

    public bool TryGet(string id, out LookShopDef shop) => _byId.TryGetValue(id, out shop!);

    public IEnumerable<LookShopDef> OnMap(string mapId) =>
        Shops.Where(s => string.Equals(s.MapId, mapId, StringComparison.OrdinalIgnoreCase));

    public static LookShopCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Look shops not found: {path}", path);
        return Parse(File.ReadAllText(path));
    }

    public static LookShopCatalog Parse(string json)
    {
        var dtos = JsonSerializer.Deserialize<List<ShopDto>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("look_shops.json null.");

        var list = new List<LookShopDef>(dtos.Count);
        foreach (var d in dtos)
        {
            if (string.IsNullOrWhiteSpace(d.Id) || string.IsNullOrWhiteSpace(d.Map))
                throw new InvalidDataException("look_shops.json: every shop needs an id and a map.");
            var slots = new List<LookSlot>();
            foreach (var name in d.Slots ?? new List<string>())
            {
                if (!Enum.TryParse<LookSlot>(name, ignoreCase: true, out var slot))
                    throw new InvalidDataException($"look_shops.json: '{d.Id}' sells unknown slot '{name}'.");
                slots.Add(slot);
            }

            if (slots.Count == 0)
                throw new InvalidDataException($"look_shops.json: '{d.Id}' sells nothing.");
            list.Add(new LookShopDef(
                d.Id, d.Map, d.Name?.En ?? d.Id, slots,
                d.Spot?.X ?? 0, d.Spot?.Y ?? 0, d.Spot?.Radius ?? 1f,
                d.Prompt?.En ?? d.Name?.En ?? d.Id,
                string.IsNullOrWhiteSpace(d.Owner) ? null : d.Owner,
                d.Hours?.Open, d.Hours?.Close,
                d.Closed?.En ?? "Closed.",
                d.Free));
        }

        return new LookShopCatalog(list);
    }

    private sealed class ShopDto
    {
        public string Id { get; set; } = "";
        public string? Map { get; set; }
        public TextDto? Name { get; set; }
        public List<string>? Slots { get; set; }
        public SpotDto? Spot { get; set; }
        public TextDto? Prompt { get; set; }
        public string? Owner { get; set; }
        public HoursDto? Hours { get; set; }
        public TextDto? Closed { get; set; }
        public bool Free { get; set; }
    }

    private sealed class SpotDto
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Radius { get; set; } = 1f;
    }

    private sealed class HoursDto
    {
        public float Open { get; set; }
        public float Close { get; set; }
    }

    private sealed class TextDto
    {
        public string? En { get; set; }
    }
}
