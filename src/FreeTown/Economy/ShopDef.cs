namespace FreeTown.Economy;

public sealed class ShopDef
{
    public string Id { get; }
    public string MapId { get; }
    public string NameRu { get; }
    public string NameEn { get; }
    public IReadOnlyList<string> Stock { get; }

    public ShopDef(
        string id,
        string mapId,
        string nameRu,
        string nameEn,
        IReadOnlyList<string> stock)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Shop id required.", nameof(id));
        if (string.IsNullOrWhiteSpace(mapId))
            throw new ArgumentException("Shop map id required.", nameof(mapId));
        if (string.IsNullOrWhiteSpace(nameRu) || string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Shop needs ru and en names.");

        Id = id;
        MapId = mapId;
        NameRu = nameRu;
        NameEn = nameEn;
        Stock = stock;
    }

    public bool Sells(string itemId) =>
        Stock.Any(s => string.Equals(s, itemId, StringComparison.OrdinalIgnoreCase));
}
