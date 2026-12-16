using OpenSandbox2D.Decor;
using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Tests;

public class DecorEditorTests
{
    // 6x5 room: row 0 is wall (wall slots), rows 1-4 floor, door below (2,4) so exit is (2,4).
    private static DecorRoom Room(Func<int, int, bool>? reserved = null, (int, int)? start = null) => new(
        6, 5,
        isFloor: (x, y) => y >= 1,
        isWallSlot: (x, y) => y == 0,
        isReserved: reserved,
        exit: (2, 4),
        start: start ?? (2, 3));

    private static FurnitureCatalog Catalog() => new(new[]
    {
        new FurnitureDef("crate", "", "Crate", "crate", 1, 1, true, 25),
        new FurnitureDef("sofa", "", "Sofa", "sofa", 3, 1, true, 140, rotations: new[] { "sofa", "sofa_side" }),
        new FurnitureDef("rug", "", "Rug", "rug", 2, 2, false, 90, placement: FurniturePlacement.Rug),
        new FurnitureDef("clock", "", "Clock", "clock_wall", 1, 1, false, 35, placement: FurniturePlacement.Wall),
        new FurnitureDef("chair", "", "Chair", "chair", 1, 1, true, 20,
            rotations: new[] { "chair", "chair_side", "chair_back", "chair_side:flip" })
    });

    private static (DecorLayout, DecorEditor, Inventory) Setup(params string[] owned)
    {
        var cat = Catalog();
        var layout = new DecorLayout("home", cat);
        var inv = new Inventory();
        foreach (var id in owned)
            inv.Give(id, 1, notify: false);
        return (layout, new DecorEditor(layout, cat, inv), inv);
    }

    [Fact]
    public void Drop_FromBag_PlacesAndUsesOne()
    {
        var (layout, ed, inv) = Setup("crate");
        Assert.True(ed.PickFromBag("crate"));
        Assert.Equal(PlaceCheck.Ok, ed.Drop(4, 2, Room()));
        Assert.Single(layout.Placed);
        Assert.False(inv.Has("crate"));
        Assert.Null(ed.Held);
    }

    [Fact]
    public void Drop_KeepsHoldingWhileMoreInBag()
    {
        var (layout, ed, inv) = Setup("crate", "crate");
        ed.PickFromBag("crate");
        ed.Drop(4, 1, Room());
        Assert.NotNull(ed.Held);
        ed.Drop(5, 1, Room());
        Assert.Null(ed.Held);
        Assert.Equal(2, layout.Placed.Count);
    }

    [Fact]
    public void Rugs_UnderFurniture_ButNotOnRugs()
    {
        var (layout, ed, _) = Setup("rug", "crate", "rug");
        ed.PickFromBag("rug");
        Assert.Equal(PlaceCheck.Ok, ed.Drop(3, 1, Room()));
        ed.PickFromBag("crate");
        Assert.Equal(PlaceCheck.Ok, ed.Drop(3, 1, Room()));
        ed.PickFromBag("rug");
        Assert.Equal(PlaceCheck.Occupied, ed.Drop(4, 2, Room()));
    }

    [Fact]
    public void WallPieces_OnlyOnWallStrip()
    {
        var (_, ed, _) = Setup("clock");
        ed.PickFromBag("clock");
        Assert.Equal(PlaceCheck.NeedsWall, ed.Drop(1, 2, Room()));
        Assert.Equal(PlaceCheck.Ok, ed.Drop(1, 0, Room()));
    }

    [Fact]
    public void SolidPiece_CannotCutOffTheDoor()
    {
        var (_, ed, _) = Setup("sofa", "sofa");
        // Player in the top-left corner; a sofa across row 2 at x 0-2 plus one at 3-5 walls them in.
        var room = Room(start: (0, 1));
        ed.PickFromBag("sofa");
        Assert.Equal(PlaceCheck.Ok, ed.Drop(0, 2, room));
        Assert.Equal(PlaceCheck.BlocksWay, ed.Drop(3, 2, room));
    }

    [Fact]
    public void SolidPiece_KeepsReservedTilesClear()
    {
        var (_, ed, _) = Setup("crate");
        ed.PickFromBag("crate");
        Assert.Equal(PlaceCheck.BlocksWay, ed.Drop(4, 2, Room(reserved: (x, y) => x == 4 && y == 2)));
    }

    [Fact]
    public void Lift_Move_And_Cancel_RestoresOrigin()
    {
        var (layout, ed, _) = Setup("crate");
        ed.PickFromBag("crate");
        ed.Drop(4, 2, Room());
        Assert.True(ed.Lift(0));
        Assert.Empty(layout.Placed);
        ed.Cancel();
        Assert.Equal(4, layout.Placed[0].TileX);
        Assert.True(ed.Lift(0));
        Assert.Equal(PlaceCheck.Ok, ed.Drop(1, 1, Room()));
        Assert.Equal(1, layout.Placed[0].TileX);
    }

    [Fact]
    public void Store_LiftedPiece_GoesBackToBag()
    {
        var (layout, ed, inv) = Setup("crate");
        ed.PickFromBag("crate");
        ed.Drop(4, 2, Room());
        ed.Lift(0);
        Assert.True(ed.Store());
        Assert.Empty(layout.Placed);
        Assert.True(inv.Has("crate"));
    }

    [Fact]
    public void Rotate_CyclesViewsAndSwapsFootprint()
    {
        var (_, ed, _) = Setup("sofa", "chair");
        ed.PickFromBag("sofa");
        ed.Rotate();
        Assert.Equal(1, ed.Held!.Rotation);
        ed.HeldDef!.Footprint(1, out var w, out var h);
        Assert.Equal((1, 3), (w, h));
        ed.Rotate();
        Assert.Equal(0, ed.Held!.Rotation);

        var chair = Catalog().Get("chair");
        Assert.Equal(("chair_side", true), chair.ViewFor(3));
        Assert.Equal(("chair_back", false), chair.ViewFor(2));
    }

    [Fact]
    public void SingleViewPiece_DoesNotRotate()
    {
        var (_, ed, _) = Setup("crate");
        ed.PickFromBag("crate");
        ed.Rotate();
        Assert.Equal(0, ed.Held!.Rotation);
    }

    [Fact]
    public void FurnitureBecomesBagItems()
    {
        var items = new ItemCatalog(new[] { new ItemDef("bread", "", "Bread", ItemCategory.Consumable) });
        items.AddFurniture(Catalog());
        Assert.True(items.TryGet("sofa", out var sofa));
        Assert.Equal(ItemCategory.Furniture, sofa.Category);
        Assert.Equal("icon_sofa", sofa.Icon);
    }

    [Fact]
    public void ContentCatalog_EveryShopItemIsFurniture()
    {
        var root = FindRoot();
        var furniture = FurnitureCatalog.LoadFromFile(Path.Combine(root, "content", "data", "furniture.json"));
        var shops = ShopCatalog.LoadFromFile(Path.Combine(root, "content", "data", "shops.json"));
        Assert.True(furniture.Items.Count >= 30);
        foreach (var shop in shops.Shops)
        foreach (var id in shop.Stock)
            Assert.True(furniture.TryGet(id, out _), $"shop sells unknown furniture '{id}'");
        foreach (var f in furniture.Items)
        {
            Assert.False(string.IsNullOrWhiteSpace(f.DescriptionEn), $"{f.Id} needs a description");
            foreach (var view in f.Rotations)
            {
                var prop = view.Replace(":flip", "");
                Assert.True(
                    Directory.EnumerateFiles(Path.Combine(root, "content", "props"), $"{prop}.prop.json", SearchOption.AllDirectories).Any(),
                    $"{f.Id}: missing prop {prop}");
            }

            Assert.True(File.Exists(Path.Combine(root, "content", "icons", $"icon_{f.Id}.sprite.json")), $"{f.Id}: missing icon");
        }
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "content", "data", "furniture.json")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }
}
