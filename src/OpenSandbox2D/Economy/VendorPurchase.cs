using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Economy;

public enum VendorBuyResult
{
    Bought,
    Closed,
    NotSold,
    NoMoney,
    BagFull
}

/// <summary>Host-authoritative stall purchase: hours, owner, wallet, bag room. Pure C#.</summary>
public static class VendorPurchase
{
    /// <summary>
    /// Open when inside its hours and, if it has an owner, that owner is alive and at work
    /// on the stall's map. A dead or absent owner shuts the stall.
    /// </summary>
    public static bool IsOpen(VendorDef vendor, float hour, string mapId, Npc? owner)
    {
        if (vendor.HasHours && !ShopHours.HourInRange(hour, vendor.OpenHour, vendor.CloseHour))
            return false;
        if (string.IsNullOrWhiteSpace(vendor.OwnerId))
            return true;
        return owner is not null &&
               !owner.IsDead &&
               owner.Activity == NpcActivity.Work &&
               string.Equals(owner.MapId, mapId, StringComparison.OrdinalIgnoreCase);
    }

    public static VendorBuyResult TryBuy(
        VendorDef vendor,
        bool open,
        Wallet wallet,
        Inventory inventory,
        string itemId,
        Season? season = null)
    {
        if (!open)
            return VendorBuyResult.Closed;
        if (!vendor.TryGetOffer(itemId, season, out var offer))
            return VendorBuyResult.NotSold;
        if (!inventory.CanFit(offer.ItemId))
            return VendorBuyResult.BagFull;
        if (!wallet.TrySpend(offer.Price))
            return VendorBuyResult.NoMoney;

        inventory.Give(offer.ItemId);
        return VendorBuyResult.Bought;
    }
}
