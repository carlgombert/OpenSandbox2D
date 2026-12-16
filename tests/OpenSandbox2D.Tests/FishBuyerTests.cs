using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Tests;

public class FishBuyerTests
{
    private static ItemCatalog LoadItems()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var path = Path.Combine(dir.FullName, "content", "data", "items.json");
            if (File.Exists(path))
                return ItemCatalog.LoadFromFile(path);
            dir = dir.Parent;
        }

        throw new InvalidOperationException("items.json not found.");
    }

    [Fact]
    public void InventoryOffers_IncludesRiverFishAndExcludesJunkAndNonFish()
    {
        var items = LoadItems();
        var inv = new Inventory(id => items.GetOrFallback(id).MaxStack);
        inv.Give("sprat", 2);
        inv.Give("sea_bass", 1);
        inv.Give("old_boot", 1);
        inv.Give("seaweed", 3);
        inv.Give("bread", 2);

        var offers = FishBuyer.InventoryOffers(inv, items);
        Assert.Equal(2, offers.Count);
        Assert.Contains(offers, o => o.ItemId == "sprat" && o.Owned == 2 && o.UnitPrice == FishBuyer.PriceOf("sprat"));
        Assert.Contains(offers, o => o.ItemId == "sea_bass" && o.Owned == 1 && o.UnitPrice == FishBuyer.PriceOf("sea_bass"));
        Assert.False(FishBuyer.IsBuyableFish("old_boot"));
        Assert.False(FishBuyer.IsBuyableFish("seaweed"));
    }

    [Fact]
    public void TrySell_SingleAndSellAll_PayWalletAndLeaveJunkBehind()
    {
        var items = LoadItems();
        var inv = new Inventory(id => items.GetOrFallback(id).MaxStack);
        var wallet = new Wallet(0);
        inv.Give("sprat", 2);
        inv.Give("herring", 1);
        inv.Give("old_boot", 1);

        var (count1, paid1) = FishBuyer.TrySell(inv, wallet, "sprat");
        Assert.Equal(1, count1);
        Assert.Equal(FishBuyer.PriceOf("sprat"), paid1);
        Assert.Equal(paid1, wallet.Balance);
        Assert.Equal(1, inv.GetCount("sprat"));

        var (countAll, paidAll) = FishBuyer.TrySell(inv, wallet, FishBuyer.SellAllKey);
        Assert.Equal(2, countAll);
        Assert.Equal(FishBuyer.PriceOf("sprat") + FishBuyer.PriceOf("herring"), paidAll);
        Assert.Equal(paid1 + paidAll, wallet.Balance);
        Assert.Equal(0, inv.GetCount("sprat"));
        Assert.Equal(0, inv.GetCount("herring"));
        Assert.Equal(1, inv.GetCount("old_boot"));

        // Selling again when empty returns zero
        var (none, zero) = FishBuyer.TrySell(inv, wallet, FishBuyer.SellAllKey);
        Assert.Equal(0, none);
        Assert.Equal(0, zero);
    }
}
