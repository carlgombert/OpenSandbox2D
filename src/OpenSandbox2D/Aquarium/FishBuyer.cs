using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Aquarium;

public readonly record struct FishOffer(string ItemId, string NameEn, int UnitPrice, int Owned);

/// <summary>
/// Pure C# fish-buying counter at the Town Aquarium desk (unlocked once Peter is saved).
/// Buys live river fish from the player's inventory; refuses junk (old boots, seaweed).
/// </summary>
public static class FishBuyer
{
    public const string DeskPropId = "aq_ticket_desk";
    public const string SellAllKey = "__all__";

    private static readonly IReadOnlyDictionary<string, int> Prices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["sprat"] = 6,
        ["herring"] = 10,
        ["flounder"] = 14,
        ["mullet"] = 16,
        ["mackerel"] = 20,
        ["sea_bass"] = 24,
        ["eel"] = 30,
        ["sturgeon"] = 55
    };

    public static bool IsBuyableFish(string itemId) => Prices.ContainsKey(itemId);

    public static int PriceOf(string itemId) => Prices.TryGetValue(itemId, out var p) ? p : 0;

    /// <summary>Every buyable fish species currently carried by the player (plus total count & payout).</summary>
    public static List<FishOffer> InventoryOffers(Inventory inventory, ItemCatalog items)
    {
        var list = new List<FishOffer>();
        foreach (var (id, price) in Prices)
        {
            var owned = inventory.GetCount(id);
            if (owned <= 0)
                continue;
            list.Add(new FishOffer(id, items.GetOrFallback(id).NameEn, price, owned));
        }

        return list;
    }

    /// <summary>Sell one fish of <paramref name="key"/>, or every buyable fish when <paramref name="key"/> is <see cref="SellAllKey"/>.</summary>
    public static (int SoldCount, int Paid) TrySell(Inventory inventory, Wallet wallet, string key)
    {
        if (string.Equals(key, SellAllKey, StringComparison.OrdinalIgnoreCase))
        {
            var count = 0;
            var total = 0;
            foreach (var (id, price) in Prices)
            {
                var owned = inventory.GetCount(id);
                if (owned <= 0)
                    continue;
                if (inventory.TryTake(id, owned))
                {
                    count += owned;
                    total += owned * price;
                }
            }

            if (total > 0)
                wallet.Add(total);
            return (count, total);
        }

        if (!Prices.TryGetValue(key, out var unitPrice))
            return (0, 0);
        if (!inventory.TryTake(key, 1))
            return (0, 0);
        wallet.Add(unitPrice);
        return (1, unitPrice);
    }
}
