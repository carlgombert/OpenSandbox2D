using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Economy;

public sealed class ShopDef
{
    public string Id { get; }
    public string MapId { get; }
    public string NameRu { get; }
    public string NameEn { get; }
    public IReadOnlyList<string> Stock { get; }
    /// <summary>Optional extra items stocked only in specific seasons.</summary>
    public IReadOnlyDictionary<Season, IReadOnlyList<string>> SeasonalStock { get; }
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
        float? closeHour = null,
        IReadOnlyDictionary<Season, IReadOnlyList<string>>? seasonalStock = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Shop id required.", nameof(id));
        if (string.IsNullOrWhiteSpace(mapId))
            throw new ArgumentException("Shop map id required.", nameof(mapId));
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Shop needs an English name.");

        Id = id;
        MapId = mapId;
        NameRu = nameRu ?? "";
        NameEn = nameEn;
        Stock = stock;
        SeasonalStock = seasonalStock ?? new Dictionary<Season, IReadOnlyList<string>>();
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

    public IReadOnlyList<string> StockFor(Season? season)
    {
        if (season is not { } s || !SeasonalStock.TryGetValue(s, out var extra) || extra.Count == 0)
            return Stock;
        var list = new List<string>(Stock.Count + extra.Count);
        list.AddRange(Stock);
        foreach (var id in extra)
        {
            if (!list.Any(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase)))
                list.Add(id);
        }
        return list;
    }

    public bool Sells(string itemId, Season? season = null) =>
        StockFor(season).Any(s => string.Equals(s, itemId, StringComparison.OrdinalIgnoreCase));
}
