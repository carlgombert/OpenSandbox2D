using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Looks;
using Xunit;

namespace OpenSandbox2D.Tests;

public sealed class ArenaLoadoutTests
{
    private static string DataDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var data = Path.Combine(dir.FullName, "content", "data");
            if (File.Exists(Path.Combine(data, "weapons.json")))
                return data;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("content/data");
    }

    [Fact]
    public void Perks_HaveFiveDistinctEntriesWithExpectedModifiers()
    {
        Assert.Equal(5, ArenaPerks.All.Count);
        Assert.True(ArenaPerks.Get(ArenaPerks.SleightOfHand).ReloadSpeedScale > 1.2f);
        Assert.True(ArenaPerks.Get(ArenaPerks.Lightweight).MoveSpeedScale > 1.1f);
        Assert.True(ArenaPerks.Get(ArenaPerks.BallisticPlate).StartingArmor >= 40);
        Assert.True(ArenaPerks.Get(ArenaPerks.Ghost).HiddenFromUav);
        Assert.True(ArenaPerks.Get(ArenaPerks.FieldMedic).RegenDelayScale < 1f);
        Assert.Equal(ArenaPerks.Default.Id, ArenaPerks.Get("nonexistent").Id);
    }

    [Fact]
    public void StarterLoadouts_AreValidAgainstShippedWeaponsAndLooks()
    {
        var data = DataDir();
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(data, "weapons.json"));
        var looks = LookCatalog.LoadFromFile(Path.Combine(data, "player_looks.json"));

        var primaries = LoadoutCatalog.PrimaryWeapons(weapons);
        var secondaries = LoadoutCatalog.SecondaryWeapons(weapons);
        Assert.True(primaries.Count >= 11, $"Expected >=11 primaries, got {primaries.Count}");
        Assert.True(secondaries.Count >= 7, $"Expected >=7 secondaries, got {secondaries.Count}");

        var profile = LoadoutCatalog.CreateDefault(weapons, looks);
        Assert.Equal(LoadoutProfile.SlotCount, profile.Slots.Count);
        foreach (var slot in profile.Slots)
        {
            Assert.Contains(primaries, w => w.Id == slot.PrimaryWeaponId);
            Assert.Contains(secondaries, w => w.Id == slot.SecondaryWeaponId);
            Assert.True(ArenaPerks.Exists(slot.PerkId));
            if (slot.OutfitId is not null)
                Assert.Contains(looks.Options(LookSlot.Outfit), o => o.Id == slot.OutfitId);
            if (slot.HeadgearId is not null)
                Assert.Contains(looks.Options(LookSlot.Headgear), o => o.Id == slot.HeadgearId);
        }
    }

    [Fact]
    public void LoadoutStore_RoundTripsMultiplePlayersAndSanitizesInvalidEntries()
    {
        var data = DataDir();
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(data, "weapons.json"));
        var looks = LookCatalog.LoadFromFile(Path.Combine(data, "player_looks.json"));

        var tempFile = Path.Combine(Path.GetTempPath(), $"ft_loadouts_{Guid.NewGuid():N}.json");
        try
        {
            var p0 = LoadoutCatalog.CreateDefault(weapons, looks);
            p0.ActiveIndex = 2;
            p0.Slots[2] = p0.Slots[2] with
            {
                Name = "Night Ops",
                PrimaryWeaponId = "crossbow",
                SecondaryWeaponId = "rpg",
                PerkId = ArenaPerks.Ghost,
                OutfitId = "mil_spetsnaz",
                HeadgearId = "balaclava"
            };
            LoadoutStore.Save(tempFile, 0, p0);

            var p1 = LoadoutCatalog.CreateDefault(weapons, looks);
            p1.ActiveIndex = 4;
            p1.Slots[4] = new LoadoutDef("slot_5", "BadData", "fake_gun", "also_fake", "bad_perk", "bad_outfit", "bad_hat");
            LoadoutStore.Save(tempFile, 1, p1);

            var loaded0 = LoadoutStore.LoadOrDefault(tempFile, 0, weapons, looks);
            Assert.Equal(2, loaded0.ActiveIndex);
            Assert.Equal("Night Ops", loaded0.Active.Name);
            Assert.Equal("crossbow", loaded0.Active.PrimaryWeaponId);
            Assert.Equal("rpg", loaded0.Active.SecondaryWeaponId);
            Assert.Equal(ArenaPerks.Ghost, loaded0.Active.PerkId);
            Assert.Equal("mil_spetsnaz", loaded0.Active.OutfitId);
            Assert.Equal("balaclava", loaded0.Active.HeadgearId);

            var loaded1 = LoadoutStore.LoadOrDefault(tempFile, 1, weapons, looks);
            Assert.Equal(4, loaded1.ActiveIndex);
            Assert.True(weapons.ContainsKey(loaded1.Active.PrimaryWeaponId));
            Assert.True(weapons.ContainsKey(loaded1.Active.SecondaryWeaponId));
            Assert.True(ArenaPerks.Exists(loaded1.Active.PerkId));
            Assert.Null(loaded1.Active.OutfitId);
            Assert.Null(loaded1.Active.HeadgearId);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ApplyLookOverride_PreservesBaseHairAndSkin()
    {
        var looks = LookCatalog.LoadFromFile(Path.Combine(DataDir(), "player_looks.json"));
        var baseLook = looks.Default;
        var loadout = new LoadoutDef("slot_1", "VDV", "rifle", "pistol", ArenaPerks.Lightweight, "mil_vdv", "beret_vdv");

        var applied = LoadoutCatalog.ApplyLookOverride(baseLook, loadout, looks);
        Assert.Equal(baseLook.Haircut, applied.Haircut);
        Assert.Equal(baseLook.HairColor, applied.HairColor);
        Assert.Equal(baseLook.Skin, applied.Skin);
        Assert.Equal("mil_vdv", applied.Outfit);
        Assert.Equal("beret_vdv", applied.Headgear);
    }
}
