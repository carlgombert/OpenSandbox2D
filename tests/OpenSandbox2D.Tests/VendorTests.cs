using OpenSandbox2D.Economy;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;

namespace OpenSandbox2D.Tests;

public class VendorTests
{
    private static VendorDef BreadKiosk() => new(
        "bread_kiosk",
        "kiosk_bread",
        "Bread Kiosk",
        new[] { new VendorOffer("bread", 4) },
        noteEn: "Dusya's stall.",
        ownerId: "baker_dusya",
        openHour: 6f,
        closeHour: 19f);

    private static VendorDef KvassBarrel() => new(
        "kvass_barrel",
        "kvass_barrel",
        "Kvass",
        new[] { new VendorOffer("kvass", 2) },
        openHour: 9f,
        closeHour: 21f);

    private static Npc MakeOwner(string mapId, NpcActivity activity, bool dead = false)
    {
        var npc = new Npc("baker_dusya", "Дуся", "Dusya", mapId, 19, 48, 16, "baker_dusya", "pink");
        npc.Activity = activity;
        if (dead)
            npc.Health.Damage(999);
        return npc;
    }

    [Fact]
    public void IsOpen_UnattendedStall_FollowsHours()
    {
        var kvass = KvassBarrel();
        Assert.True(VendorPurchase.IsOpen(kvass, 12f, "town_center", owner: null));
        Assert.False(VendorPurchase.IsOpen(kvass, 7f, "town_center", owner: null));
        Assert.False(VendorPurchase.IsOpen(kvass, 22f, "town_center", owner: null));
    }

    [Fact]
    public void IsOpen_OwnedStall_RequiresLivingWorkingOwnerOnMap()
    {
        var kiosk = BreadKiosk();
        Assert.True(VendorPurchase.IsOpen(kiosk, 10f, "town_center", MakeOwner("town_center", NpcActivity.Work)));
        Assert.False(VendorPurchase.IsOpen(kiosk, 10f, "town_center", MakeOwner("town_center", NpcActivity.Wander)));
        Assert.False(VendorPurchase.IsOpen(kiosk, 10f, "town_center", MakeOwner("beach", NpcActivity.Work)));
        Assert.False(VendorPurchase.IsOpen(kiosk, 10f, "town_center", MakeOwner("town_center", NpcActivity.Work, dead: true)));
        Assert.False(VendorPurchase.IsOpen(kiosk, 21f, "town_center", MakeOwner("town_center", NpcActivity.Work)));
    }

    [Fact]
    public void TryBuy_HandlesSuccessAndFailures()
    {
        var kiosk = BreadKiosk();
        var wallet = new Wallet(5);
        var inv = new Inventory();

        Assert.Equal(VendorBuyResult.Closed, VendorPurchase.TryBuy(kiosk, open: false, wallet, inv, "bread"));
        Assert.Equal(VendorBuyResult.NotSold, VendorPurchase.TryBuy(kiosk, open: true, wallet, inv, "kvass"));

        Assert.Equal(VendorBuyResult.Bought, VendorPurchase.TryBuy(kiosk, open: true, wallet, inv, "bread"));
        Assert.Equal(1, wallet.Balance);
        Assert.Equal(1, inv.GetCount("bread"));

        Assert.Equal(VendorBuyResult.NoMoney, VendorPurchase.TryBuy(kiosk, open: true, wallet, inv, "bread"));
        Assert.Equal(1, wallet.Balance);
    }

    [Fact]
    public void TryBuy_ReturnsBagFull_WithoutCharging()
    {
        var kvass = KvassBarrel();
        var wallet = new Wallet(100);
        var inv = new Inventory(_ => 1);
        for (var i = 0; i < Inventory.Size; i++)
            inv.Set(i, new ItemStack("coin", 1));

        Assert.Equal(VendorBuyResult.BagFull, VendorPurchase.TryBuy(kvass, open: true, wallet, inv, "kvass"));
        Assert.Equal(100, wallet.Balance);
    }

    [Fact]
    public void RealVendorsJson_LoadsAndValidatesAgainstItemsJson()
    {
        var root = FindRepoRoot();
        var items = ItemCatalog.LoadFromFile(Path.Combine(root, "content", "data", "items.json"));
        var vendors = VendorCatalog.LoadFromFile(Path.Combine(root, "content", "data", "vendors.json"));

        vendors.Validate(items);

        Assert.True(vendors.TryGetForProp("kiosk_bread", out var bread));
        Assert.True(bread.TryGetOffer("bread", out _));
        Assert.True(vendors.TryGetForProp("kvass_barrel", out var kvass));
        Assert.True(kvass.TryGetOffer("kvass", out _));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not find OpenSandbox2D.sln above test output.");
    }
}
