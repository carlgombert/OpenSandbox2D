namespace FreeTown.Economy;

public sealed class ShopDef
{
    public string Id { get; }
    public string MapId { get; }
    public string NameRu { get; }
    public string NameEn { get; }
    public IReadOnlyList<string> Stock { get; }
    public string OwnerId { get; }
    public float OpenHour { get; }
    public float CloseHour { get; }
    public bool HasHours { get; }

    public ShopDef(
        string id,
        string mapId,
        string nameRu,
        string nameEn,
        IReadOnlyList<string> stock,
        string? ownerId = null,
        float? openHour = null,
        float? closeHour = null)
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
        OwnerId = ownerId?.Trim() ?? "";
        if (openHour is not null && closeHour is not null)
        {
            HasHours = true;
            OpenHour = openHour.Value;
            CloseHour = closeHour.Value;
        }
        else
        {
            HasHours = false;
            OpenHour = 0f;
            CloseHour = 24f;
        }
    }

    public bool Sells(string itemId) =>
        Stock.Any(s => string.Equals(s, itemId, StringComparison.OrdinalIgnoreCase));
}
