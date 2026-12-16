using OpenSandbox2D.Decor;
using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Tests;

public class WalletShopTests
{
    private static FurnitureCatalog Catalog() => new(
        new[]
        {
            new FurnitureDef("crate", "Ящик", "Crate", "crate", 1, 1, true, 25),
            new FurnitureDef("bed", "Кровать", "Bed", "bed", 2, 2, true, 120)
        });

    private static ShopDef Shop() => new(
        "furniture_store",
        "interior_shop",
        "Мебель",
        "Furniture",
        new[] { "crate", "bed" });

    [Fact]
    public void Wallet_TrySpend_SucceedsWhenEnough()
    {
        var wallet = new Wallet(50);
        Assert.True(wallet.TrySpend(25));
        Assert.Equal(25, wallet.Balance);
    }

    [Fact]
    public void Wallet_TrySpend_FailsWhenShort()
    {
        var wallet = new Wallet(10);
        Assert.False(wallet.TrySpend(25));
        Assert.Equal(10, wallet.Balance);
    }

    [Fact]
    public void TryBuy_SpendsAndGrantsItem()
    {
        var wallet = new Wallet(100);
        var inv = new Inventory();
        Assert.True(ShopPurchase.TryBuy(Shop(), Catalog(), wallet, inv, "crate"));
        Assert.Equal(75, wallet.Balance);
        Assert.True(inv.Has("crate"));
    }

    [Fact]
    public void TryBuy_FailsWithoutFunds()
    {
        var wallet = new Wallet(10);
        var inv = new Inventory();
        Assert.False(ShopPurchase.TryBuy(Shop(), Catalog(), wallet, inv, "bed"));
        Assert.Equal(10, wallet.Balance);
        Assert.False(inv.Has("bed"));
    }

    [Fact]
    public void TryBuy_RejectsUnlistedStock()
    {
        var shop = new ShopDef("s", "m", "р", "e", new[] { "crate" });
        var wallet = new Wallet(500);
        var inv = new Inventory();
        Assert.False(ShopPurchase.TryBuy(shop, Catalog(), wallet, inv, "bed"));
        Assert.Equal(500, wallet.Balance);
    }

    [Fact]
    public void LoadFromFile_ReadsFurnitureStore()
    {
        var repo = FindRepoRoot();
        var path = Path.Combine(repo, "content", "data", "shops.json");
        var catalog = ShopCatalog.LoadFromFile(path);
        Assert.True(catalog.TryGetForMap("interior_shop", out var shop));
        Assert.Equal("furniture_store", shop.Id);
        Assert.Contains("bed", shop.Stock);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "shops.json")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root with shops.json not found.");
    }
}
