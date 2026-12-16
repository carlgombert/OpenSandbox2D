using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Travel;

/// <summary>Host-authoritative ticket buy. Pure C#.</summary>
public static class TicketPurchase
{
    /// <summary>Charge the fare of the line linking the two stations; fails when no line links them.</summary>
    public static bool TryBuy(
        StationCatalog catalog,
        Wallet wallet,
        string fromId,
        string toId,
        out StationDef destination,
        int? fareOverride = null)
    {
        destination = null!;
        if (!catalog.TryGet(fromId, out var from))
            return false;
        if (!catalog.TryGet(toId, out destination))
            return false;
        if (string.Equals(fromId, toId, StringComparison.OrdinalIgnoreCase))
            return false;
        if (catalog.LineBetween(from, destination) is null)
            return false;
        var fare = fareOverride ?? catalog.FareBetween(from, destination);
        return wallet.TrySpend(fare);
    }
}
