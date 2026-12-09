using FreeTown.Combat;
using FreeTown.Economy;

namespace FreeTown.Tests;

public class InventorySlotTests
{
    private static Inventory Inv(int max = 10) => new(_ => max);

    [Fact]
    public void Give_FillsHotbarFirstAndStacks()
    {
        var inv = Inv();
        Assert.Equal(0, inv.Give("bread", 12));
        Assert.Equal(new ItemStack("bread", 10), inv[0]);
        Assert.Equal(new ItemStack("bread", 2), inv[1]);
        inv.Give("bread", 3);
        Assert.Equal(new ItemStack("bread", 5), inv[1]);
        Assert.Equal(15, inv.GetCount("bread"));
    }

    [Fact]
    public void Give_ReturnsOverflowWhenFull()
    {
        var inv = Inv(1);
        for (var i = 0; i < Inventory.Size; i++)
            inv.Give($"item{i}");
        Assert.False(inv.CanFit("bread"));
        Assert.Equal(2, inv.Give("bread", 2));
    }

    [Fact]
    public void Give_RaisesItemAddedWithAmountAdded()
    {
        var inv = Inv();
        (string Id, int N)? seen = null;
        inv.ItemAdded += (id, n) => seen = (id, n);
        inv.Give("coin", 4);
        Assert.Equal(("coin", 4), seen);
        seen = null;
        inv.GiveSilently("coin", 1);
        Assert.Null(seen);
    }

    [Fact]
    public void TryTake_TakesFromBagBeforeHotbar()
    {
        var inv = Inv();
        inv.Set(0, new ItemStack("bread", 2));
        inv.Set(20, new ItemStack("bread", 2));
        Assert.True(inv.TryTake("bread", 3));
        Assert.Equal(new ItemStack("bread", 1), inv[0]);
        Assert.Null(inv[20]);
        Assert.False(inv.TryTake("bread", 5));
    }

    [Fact]
    public void CycleHotbar_Wraps()
    {
        var inv = Inv();
        inv.CycleHotbar(-1);
        Assert.Equal(8, inv.SelectedHotbar);
        inv.CycleHotbar(2);
        Assert.Equal(1, inv.SelectedHotbar);
    }

    [Fact]
    public void SortBag_MergesAndOrdersWithoutTouchingHotbar()
    {
        var inv = Inv();
        inv.Set(0, new ItemStack("wrench", 1));
        inv.Set(30, new ItemStack("crate", 3));
        inv.Set(12, new ItemStack("bread", 4));
        inv.Set(25, new ItemStack("crate", 2));
        inv.SortBag();
        Assert.Equal(new ItemStack("wrench", 1), inv[0]);
        Assert.Equal(new ItemStack("bread", 4), inv[9]);
        Assert.Equal(new ItemStack("crate", 5), inv[10]);
        Assert.Null(inv[11]);
    }

    [Fact]
    public void Cursor_LeftClick_PicksPlacesAndSwaps()
    {
        var inv = Inv();
        var cur = new InventoryCursor();
        inv.Set(0, new ItemStack("bread", 3));
        inv.Set(1, new ItemStack("wrench", 1));
        cur.LeftClick(inv, 0);
        Assert.Equal(new ItemStack("bread", 3), cur.Held);
        Assert.Null(inv[0]);
        cur.LeftClick(inv, 1);
        Assert.Equal(new ItemStack("bread", 3), inv[1]);
        Assert.Equal(new ItemStack("wrench", 1), cur.Held);
        cur.LeftClick(inv, 5);
        Assert.Null(cur.Held);
        Assert.Equal(new ItemStack("wrench", 1), inv[5]);
    }

    [Fact]
    public void Cursor_LeftClick_MergesUpToMaxAndKeepsRest()
    {
        var inv = Inv(10);
        var cur = new InventoryCursor();
        inv.Set(0, new ItemStack("bread", 6));
        inv.Set(1, new ItemStack("bread", 8));
        cur.LeftClick(inv, 0);
        cur.LeftClick(inv, 1);
        Assert.Equal(new ItemStack("bread", 10), inv[1]);
        Assert.Equal(new ItemStack("bread", 4), cur.Held);
    }

    [Fact]
    public void Cursor_RightClick_SplitsHalfThenDropsOne()
    {
        var inv = Inv();
        var cur = new InventoryCursor();
        inv.Set(0, new ItemStack("bread", 5));
        cur.RightClick(inv, 0);
        Assert.Equal(new ItemStack("bread", 3), cur.Held);
        Assert.Equal(new ItemStack("bread", 2), inv[0]);
        cur.RightClick(inv, 4);
        Assert.Equal(new ItemStack("bread", 1), inv[4]);
        Assert.Equal(new ItemStack("bread", 2), cur.Held);
    }

    [Fact]
    public void Cursor_Return_PutsStackBackAtOrigin()
    {
        var inv = Inv();
        var cur = new InventoryCursor();
        inv.Set(14, new ItemStack("crate", 2));
        cur.LeftClick(inv, 14);
        Assert.Null(cur.Return(inv));
        Assert.Equal(new ItemStack("crate", 2), inv[14]);
        Assert.False(cur.IsHolding);
    }

    [Fact]
    public void QuickMove_SendsHotbarStackToBagAndBack()
    {
        var inv = Inv();
        inv.Set(2, new ItemStack("wrench", 1));
        InventoryCursor.QuickMove(inv, 2);
        Assert.Null(inv[2]);
        Assert.Equal(new ItemStack("wrench", 1), inv[Inventory.HotbarSize]);
        InventoryCursor.QuickMove(inv, Inventory.HotbarSize);
        Assert.Equal(new ItemStack("wrench", 1), inv[0]);
    }

    [Fact]
    public void ItemUse_EatsSelectedFoodOnlyWhenHurt()
    {
        var items = new ItemCatalog(new[]
        {
            new ItemDef("bread", "", "Bread", ItemCategory.Consumable, heal: 1),
            new ItemDef("pistol", "", "Pistol", ItemCategory.Weapon, weaponId: "pistol")
        });
        var inv = new Inventory(id => items.GetOrFallback(id).MaxStack);
        var hp = new Health(5);
        inv.Give("bread", 2);
        Assert.Equal(ItemUseResult.AlreadyFull, ItemUse.TryUseSelected(inv, items, hp, out _));
        Assert.Equal(2, inv.GetCount("bread"));

        hp.Damage(2);
        Assert.Equal(ItemUseResult.Healed, ItemUse.TryUseSelected(inv, items, hp, out var used));
        Assert.Equal("bread", used!.Id);
        Assert.Equal(4, hp.Current);
        Assert.Equal(1, inv.GetCount("bread"));

        inv.Set(0, new ItemStack("pistol", 1));
        Assert.Equal(ItemUseResult.None, ItemUse.TryUseSelected(inv, items, hp, out _));
    }

    [Fact]
    public void ItemDef_DefaultsStackAndIconByCategory()
    {
        Assert.Equal(1, new ItemDef("pistol", "", "Pistol", ItemCategory.Weapon).MaxStack);
        Assert.Equal(9, new ItemDef("bed", "", "Bed", ItemCategory.Furniture).MaxStack);
        Assert.Equal("icon_bread", new ItemDef("bread", "", "Bread", ItemCategory.Consumable).Icon);
    }

    [Fact]
    public void ShopPurchase_RefusesWhenInventoryFull()
    {
        var inv = new Inventory(_ => 1);
        for (var i = 0; i < Inventory.Size; i++)
            inv.Give($"junk{i}");
        var wallet = new Wallet(500);
        var shop = new ShopDef("s", "m", "", "Shop", new[] { "crate" });
        var furniture = new FreeTown.Decor.FurnitureCatalog(new[]
        {
            new FreeTown.Decor.FurnitureDef("crate", "", "Crate", "crate", 1, 1, true, 25)
        });
        Assert.False(ShopPurchase.TryBuy(shop, furniture, wallet, inv, "crate"));
        Assert.Equal(500, wallet.Balance);
    }
}
