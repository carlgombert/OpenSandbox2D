using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Economy;

/// <summary>One thing a stall sells, at its own price. Optional <see cref="Seasons"/> restricts availability.</summary>
public readonly record struct VendorOffer(string ItemId, int Price, IReadOnlyList<Season>? Seasons = null)
{
    public bool AvailableIn(Season season) =>
        Seasons is null || Seasons.Count == 0 || Seasons.Contains(season);
}

/// <summary>
/// A street stall bound to a map prop (bread kiosk, kvass barrel). Every instance of
/// <see cref="PropId"/> on any map sells the same stock. Pure C#.
/// </summary>
public sealed class VendorDef
{
    public string Id { get; }
    public string PropId { get; }
    public string NameEn { get; }
    public string NoteEn { get; }
    public IReadOnlyList<VendorOffer> Stock { get; }
    /// <summary>NPC who must be at work on the same map for the stall to open; empty for unattended stalls.</summary>
    public string OwnerId { get; }
    public float OpenHour { get; }
    public float CloseHour { get; }
    public bool HasHours { get; }

    public VendorDef(
        string id,
        string propId,
        string nameEn,
        IReadOnlyList<VendorOffer> stock,
        string? noteEn = null,
        string? ownerId = null,
        float? openHour = null,
        float? closeHour = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Vendor id required.", nameof(id));
        if (string.IsNullOrWhiteSpace(propId))
            throw new ArgumentException($"Vendor '{id}' needs a prop.", nameof(propId));
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException($"Vendor '{id}' needs an English name.");
        if (stock.Count == 0)
            throw new ArgumentException($"Vendor '{id}' sells nothing.");
        foreach (var offer in stock)
        {
            if (string.IsNullOrWhiteSpace(offer.ItemId) || offer.Price < 0)
                throw new ArgumentException($"Vendor '{id}' has a bad offer '{offer.ItemId}'.");
        }

        Id = id;
        PropId = propId;
        NameEn = nameEn;
        NoteEn = noteEn ?? "";
        Stock = stock;
        OwnerId = ownerId?.Trim() ?? "";
        HasHours = openHour is not null && closeHour is not null;
        OpenHour = openHour ?? 0f;
        CloseHour = closeHour ?? 24f;
    }

    public IReadOnlyList<VendorOffer> StockFor(Season? season)
    {
        if (season is not { } s)
            return Stock;
        var filtered = new List<VendorOffer>(Stock.Count);
        foreach (var o in Stock)
        {
            if (o.AvailableIn(s))
                filtered.Add(o);
        }
        return filtered;
    }

    public bool TryGetOffer(string itemId, out VendorOffer offer) =>
        TryGetOffer(itemId, season: null, out offer);

    public bool TryGetOffer(string itemId, Season? season, out VendorOffer offer)
    {
        foreach (var o in Stock)
        {
            if (string.Equals(o.ItemId, itemId, StringComparison.OrdinalIgnoreCase) &&
                (season is null || o.AvailableIn(season.Value)))
            {
                offer = o;
                return true;
            }
        }

        offer = default;
        return false;
    }
}
