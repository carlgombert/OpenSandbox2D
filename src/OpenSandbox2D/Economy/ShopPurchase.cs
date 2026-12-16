using OpenSandbox2D.Decor;

namespace OpenSandbox2D.Economy;

/// <summary>Host-authoritative buy: spend wallet, grant inventory. Pure C#.</summary>
public static class ShopPurchase
{
    public static bool TryBuy(
        ShopDef shop,
        FurnitureCatalog catalog,
        Wallet wallet,
        Inventory inventory,
        string furnitureId)
    {
        if (!shop.Sells(furnitureId))
            return false;
        if (!catalog.TryGet(furnitureId, out var item))
            return false;
        if (!inventory.CanFit(item.Id))
            return false;
        if (!wallet.TrySpend(item.Price))
            return false;

        inventory.Give(item.Id);
        return true;
    }
}
