using OpenSandbox2D.Economy;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Looks;
using OpenSandbox2D.NpcAi;

namespace OpenSandbox2D.Tests;

public class LookShopTests
{
    private const string Looks = """
        {
          "haircuts": [
            { "id": "short", "name": { "en": "Short" }, "price": 12, "sprite": "h_short" },
            { "id": "mohawk", "name": { "en": "Mohawk" }, "price": 40, "sprite": "h_mohawk" }
          ],
          "hairColors": [
            { "id": "brown", "name": { "en": "Brown" }, "price": 20 },
            { "id": "violet", "name": { "en": "Violet" }, "price": 40 }
          ],
          "outfits": [
            { "id": "jacket", "name": { "en": "Jacket" }, "price": 60, "sprite": "b_jacket" },
            { "id": "furcoat", "name": { "en": "Fur coat" }, "price": 300, "sprite": "b_fur" }
          ],
          "skins": [
            { "id": "light", "name": { "en": "Light" } },
            { "id": "tan", "name": { "en": "Tan" } }
          ]
        }
        """;

    private const string Shops = """
        [
          { "id": "barber", "map": "interior_barber", "name": { "en": "Barber" }, "slots": ["haircut", "hairColor"],
            "spot": { "x": 4, "y": 5, "radius": 1.2 }, "prompt": { "en": "Chair" }, "owner": "barber_arkady",
            "hours": { "open": 8, "close": 17 }, "closed": { "en": "Shut." } },
          { "id": "clothes", "map": "interior_clothes", "name": { "en": "Clothes" }, "slots": ["outfit"] }
        ]
        """;

    private static readonly PlayerAppearance Start = new("short", "brown", "jacket", "light");

    [Fact]
    public void Catalog_ReadsPricesWithZeroDefault()
    {
        var c = LookCatalog.Parse(Looks);
        Assert.Equal(40, c.Options(LookSlot.Haircut)[1].Price);
        Assert.Equal(300, c.Options(LookSlot.Outfit)[1].Price);
        Assert.Equal(0, c.Options(LookSlot.Skin)[0].Price);
    }

    [Fact]
    public void Shops_ParseSlotsSpotHoursAndOwner()
    {
        var shops = LookShopCatalog.Parse(Shops);
        Assert.True(shops.TryGet("BARBER", out var barber));
        Assert.Equal(new[] { LookSlot.Haircut, LookSlot.HairColor }, barber.Slots);
        Assert.True(barber.Sells(LookSlot.HairColor));
        Assert.False(barber.Sells(LookSlot.Outfit));
        Assert.Equal((4f, 5f, 1.2f), (barber.SpotX, barber.SpotY, barber.Radius));
        Assert.Equal(("barber_arkady", 8f, 17f), (barber.OwnerId, barber.OpenHour!.Value, barber.CloseHour!.Value));
        Assert.Equal("Shut.", barber.ClosedEn);
        Assert.Single(shops.OnMap("interior_clothes"));

        Assert.True(shops.TryGet("clothes", out var clothes));
        Assert.Null(clothes.OwnerId);
        Assert.Null(clothes.OpenHour);
        Assert.Equal("Clothes", clothes.PromptEn);
    }

    [Theory]
    [InlineData("""[{ "id": "x", "map": "m", "slots": [] }]""")]
    [InlineData("""[{ "id": "x", "map": "m", "slots": ["hat"] }]""")]
    [InlineData("""[{ "id": "x", "slots": ["outfit"] }]""")]
    [InlineData("""[{ "id": "x", "map": "m", "slots": ["outfit"] }, { "id": "X", "map": "n", "slots": ["skin"] }]""")]
    public void Shops_RejectBadEntries(string json) =>
        Assert.Throws<InvalidDataException>(() => LookShopCatalog.Parse(json));

    [Fact]
    public void Bill_ChargesOnlyChangedSoldSlots()
    {
        var c = LookCatalog.Parse(Looks);
        var barber = new[] { LookSlot.Haircut, LookSlot.HairColor };
        Assert.Equal(0, LookBill.Total(c, Start, Start, barber));
        Assert.Equal(40, LookBill.Total(c, Start, Start with { Haircut = "mohawk" }, barber));
        Assert.Equal(80, LookBill.Total(c, Start, Start with { Haircut = "mohawk", HairColor = "violet" }, barber));
        // a change in a slot the shop does not sell is not on the bill
        Assert.Equal(0, LookBill.Total(c, Start, Start with { Outfit = "furcoat" }, barber));
        // going back to what you came in with is free
        Assert.Equal(0, LookBill.Total(c, Start with { Haircut = "mohawk" }, Start with { Haircut = "mohawk" }, barber));
    }

    [Fact]
    public void Restrict_KeepsUnsoldSlots()
    {
        var wanted = new PlayerAppearance("mohawk", "violet", "furcoat", "tan");
        var got = LookBill.Restrict(Start, wanted, new[] { LookSlot.Outfit });
        Assert.Equal(Start with { Outfit = "furcoat" }, got);
    }

    [Fact]
    public void Hours_NeedOpenTimeAndOwnerAtWorkInTheShop()
    {
        var barber = LookShopCatalog.Parse(Shops).Shops[0];
        var arkady = new Npc("barber_arkady", "Arkady", "Arkady", "interior_barber", 8, 6, 16, "", "navy")
        {
            Activity = NpcActivity.Work
        };
        Assert.True(ShopHours.IsOpen(barber, 10f, arkady));
        Assert.False(ShopHours.IsOpen(barber, 18f, arkady));
        Assert.False(ShopHours.IsOpen(barber, 10f, null));

        arkady.Activity = NpcActivity.Idle;
        Assert.False(ShopHours.IsOpen(barber, 10f, arkady));

        arkady.Activity = NpcActivity.Work;
        arkady.Health.Damage(arkady.Health.Max);
        Assert.False(ShopHours.IsOpen(barber, 10f, arkady));
    }

    [Fact]
    public void ShippedShops_PointAtRealMapsOwnersAndPricedOptions()
    {
        var repo = FindRepoRoot();
        var data = Path.Combine(repo, "content", "data");
        var shops = LookShopCatalog.LoadFromFile(Path.Combine(data, "look_shops.json"));
        var looks = LookCatalog.LoadFromFile(Path.Combine(data, "player_looks.json"));
        var npcIds = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "npcs.json")))
            .RootElement.EnumerateArray().Select(e => e.GetProperty("id").GetString()).ToHashSet();

        Assert.Contains(shops.Shops, s => s.Sells(LookSlot.Haircut));
        Assert.Contains(shops.Shops, s => s.Sells(LookSlot.Outfit));
        foreach (var s in shops.Shops)
        {
            Assert.True(File.Exists(Path.Combine(repo, "content", "maps", s.MapId + ".json")), $"{s.Id}: no map {s.MapId}");
            if (s.OwnerId is not null)
                Assert.Contains(s.OwnerId, npcIds);
            if (!s.Free)
            {
                foreach (var slot in s.Slots)
                    Assert.All(looks.Options(slot), o =>
                        Assert.True(o.Price > 0 || (slot == LookSlot.Headgear && o.Id == "none"), $"{slot} {o.Id} has no price"));
            }
        }

        Assert.Contains(shops.Shops, s => s.Id == "arena_locker" && s.Free && s.MapId == "interior_arena_lobby");

        // nobody sells skin: it is picked once, at the start of a game
        Assert.DoesNotContain(shops.Shops, s => s.Sells(LookSlot.Skin));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "items.json")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("repo root");
    }
}
