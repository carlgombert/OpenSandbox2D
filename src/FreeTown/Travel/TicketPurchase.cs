using FreeTown.Economy;

namespace FreeTown.Travel;

/// <summary>Host-authoritative ticket buy. Pure C#.</summary>
public static class TicketPurchase
{
    public static bool TryBuy(
        StationCatalog catalog,
        Wallet wallet,
        string fromId,
        string toId,
        out StationDef destination)
    {
        destination = null!;
        if (!catalog.TryGet(fromId, out _))
            return false;
        if (!catalog.TryGet(toId, out destination))
            return false;
        if (string.Equals(fromId, toId, StringComparison.OrdinalIgnoreCase))
            return false;
        return wallet.TrySpend(catalog.TicketPrice);
    }
}
