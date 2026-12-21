using System.Text.Json;
using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Economy;

/// <summary>vendors.json: street stalls keyed by the prop they live on.</summary>
public sealed class VendorCatalog
{
    private readonly Dictionary<string, VendorDef> _byProp;

    public IReadOnlyList<VendorDef> Vendors { get; }

    public VendorCatalog(IReadOnlyList<VendorDef> vendors)
    {
        Vendors = vendors;
        _byProp = new Dictionary<string, VendorDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in vendors)
        {
            if (!_byProp.TryAdd(v.PropId, v))
                throw new InvalidDataException($"vendors.json: prop '{v.PropId}' has two vendors.");
        }
    }

    public bool TryGetForProp(string propId, out VendorDef vendor) =>
        _byProp.TryGetValue(propId, out vendor!);

    /// <summary>Every offered item must exist in items.json; reports the first one that does not.</summary>
    public void Validate(ItemCatalog items)
    {
        foreach (var v in Vendors)
        foreach (var offer in v.Stock)
        {
            if (!items.TryGet(offer.ItemId, out _))
                throw new InvalidDataException($"vendors.json: '{v.Id}' sells unknown item '{offer.ItemId}'.");
        }
    }

    public static VendorCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Vendors not found: {path}", path);

        var dtos = JsonSerializer.Deserialize<List<VendorDto>>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("vendors.json null.");

        var list = new List<VendorDef>(dtos.Count);
        foreach (var d in dtos)
        {
            var stock = (d.Stock ?? new List<OfferDto>())
                .Select(o => new VendorOffer(o.Item ?? "", o.Price, ParseSeasons(o.Seasons)))
                .ToList();
            list.Add(new VendorDef(
                d.Id,
                d.Prop ?? "",
                d.Name?.En ?? "",
                stock,
                d.Note?.En,
                d.Owner,
                d.Hours?.Open,
                d.Hours?.Close));
        }

        return new VendorCatalog(list);
    }

    private sealed class VendorDto
    {
        public string Id { get; set; } = "";
        public string? Prop { get; set; }
        public TextDto? Name { get; set; }
        public TextDto? Note { get; set; }
        public string? Owner { get; set; }
        public HoursDto? Hours { get; set; }
        public List<OfferDto>? Stock { get; set; }
    }

    private sealed class TextDto
    {
        public string? En { get; set; }
    }

    private sealed class HoursDto
    {
        public float Open { get; set; }
        public float Close { get; set; }
    }

    private sealed class OfferDto
    {
        public string? Item { get; set; }
        public int Price { get; set; }
        public List<string>? Seasons { get; set; }
    }

    private static IReadOnlyList<Season>? ParseSeasons(List<string>? raw)
    {
        if (raw is null || raw.Count == 0)
            return null;
        var list = new List<Season>(raw.Count);
        foreach (var name in raw)
        {
            if (SeasonNames.TryParse(name, out var s) && !list.Contains(s))
                list.Add(s);
        }
        return list.Count == 0 ? null : list;
    }
}
