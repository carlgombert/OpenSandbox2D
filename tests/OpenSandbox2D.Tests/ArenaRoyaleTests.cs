using System.Text.Json;
using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Looks;
using OpenSandbox2D.Net;
using Xunit;

namespace OpenSandbox2D.Tests;

public sealed class ArenaRoyaleTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "weapons.json")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("repo root");
    }

    private static string Data => Path.Combine(RepoRoot(), "content", "data");

    private static (ArenaCatalog Catalog, IReadOnlyDictionary<string, Weapon> Weapons, LookCatalog Looks) LoadCatalogs() => (
        ArenaCatalog.LoadFromDataDir(Data),
        WeaponCatalog.LoadFromFile(Path.Combine(Data, "weapons.json")),
        LookCatalog.LoadFromFile(Path.Combine(Data, "player_looks.json")));

    private static RoyaleCatalog Cat() => LoadCatalogs().Catalog.Royale!;

    private static RoyaleKit NewKit(RoyaleCatalog cat) => new(new Inventory(cat.StackOf));

    // ------------------------------------------------------------------ tiers and catalog

    [Fact]
    public void Rarity_GoldIsListedDamage_AndEachTierBelowIsFivePercentLess()
    {
        Assert.Equal(0.80f, RoyaleRarities.DamageScale(RoyaleRarity.Common), 0.001f);
        Assert.Equal(0.85f, RoyaleRarities.DamageScale(RoyaleRarity.Uncommon), 0.001f);
        Assert.Equal(0.90f, RoyaleRarities.DamageScale(RoyaleRarity.Rare), 0.001f);
        Assert.Equal(0.95f, RoyaleRarities.DamageScale(RoyaleRarity.Epic), 0.001f);
        Assert.Equal(1.00f, RoyaleRarities.DamageScale(RoyaleRarity.Legendary), 0.001f);
    }

    [Fact]
    public void Catalog_WeaponsExist_AndItemStacksMatchRoyaleJson()
    {
        var (catalog, weapons, _) = LoadCatalogs();
        var cat = catalog.Royale!;
        Assert.Equal(3, cat.MaxWeapons);
        foreach (var w in cat.Weapons)
        {
            Assert.True(weapons.ContainsKey(w.WeaponId), w.WeaponId);
            Assert.NotNull(cat.AmmoForWeapon(w.WeaponId));
        }

        var items = ItemCatalog.LoadFromFile(Path.Combine(Data, "items.json"));
        foreach (var a in cat.Ammo)
            Assert.Equal(a.Stack, items.GetOrFallback(a.ItemId).MaxStack);
        foreach (var c in cat.Consumables)
            Assert.Equal(c.Stack, items.GetOrFallback(c.ItemId).MaxStack);
    }

    [Fact]
    public void MapCatalog_LoadsTheRoyaleMap_WithEnoughChestsAndLandings()
    {
        var (catalog, _, _) = LoadCatalogs();
        var map = catalog.GetMap("royale_ribnita");
        Assert.NotNull(map.Royale);
        Assert.True(map.Royale!.ChestSpots.Count >= 100);
        Assert.True(map.Royale.LandingSpots.Count >= 100);
        Assert.True(map.Royale.Pois.Count >= 6);
        Assert.True(ArenaMatchConfig.MapFitsMode(map, ArenaModeKind.BattleRoyale));
        Assert.False(ArenaMatchConfig.MapFitsMode(map, ArenaModeKind.FreeForAll));
        Assert.False(ArenaMatchConfig.MapFitsMode(catalog.GetMap("arena_killhouse"), ArenaModeKind.BattleRoyale));
    }

    // ------------------------------------------------------------------ loot

    [Fact]
    public void ChestLoot_IsTheSameForTheSameSeed()
    {
        var cat = Cat();
        var chest = cat.Chest("footlocker");
        var a = RoyaleLoot.RollChest(cat, chest, new Random(77));
        var b = RoyaleLoot.RollChest(cat, chest, new Random(77));
        Assert.Equal(a, b);
        Assert.Contains(a, s => cat.IsWeaponItem(s.Id));
    }

    [Fact]
    public void SupplyDrop_OnlyHoldsEpicOrLegendaryGuns()
    {
        var cat = Cat();
        var drop = cat.Chest("supply_drop");
        for (int seed = 0; seed < 40; seed++)
        {
            foreach (var s in RoyaleLoot.RollChest(cat, drop, new Random(seed)))
            {
                if (RoyaleCatalog.TryParseWeapon(s.Id, out _, out var r) && cat.IsWeaponItem(s.Id))
                    Assert.True(r >= RoyaleRarity.Epic, s.Id);
            }
        }
    }

    [Fact]
    public void Ammo_Balance_PickupAndCapCoverReasonableFights()
    {
        // Kills a single pickup or a full pouch of each ammo type is worth, at gold damage against 100 HP + 100 shield.
        var (catalog, weapons, _) = LoadCatalogs();
        var cat = catalog.Royale!;
        foreach (var w in cat.Weapons)
        {
            var weapon = weapons[w.WeaponId];
            var ammo = cat.AmmoForWeapon(w.WeaponId)!;
            float perShot = Math.Max(weapon.Damage * Math.Max(1, weapon.PelletCount), weapon.BlastDamage);
            const float hitRate = 0.55f;
            float killsPerPickup = ammo.Pickup * perShot * hitRate / 200f;
            float killsPerCap = ammo.Stack * perShot * hitRate / 200f;
            Assert.InRange(killsPerPickup, 0.25f, 6f);
            Assert.InRange(killsPerCap, 2f, 30f);
        }
    }

    // ------------------------------------------------------------------ storm

    [Fact]
    public void Storm_ShrinksThroughEveryPhaseAndCloses()
    {
        var cat = Cat();
        var storm = new RoyaleStorm(cat.Storm, 2400f, 2400f, seed: 5, outerDamage: cat.OuterStormDamage);
        Assert.False(storm.IsOutside(1200f, 1200f));
        float lastRadius = storm.Radius;
        int phases = 0;
        storm.ShrinkStarted += _ => phases++;
        for (int i = 0; i < 20000 && !storm.Closed; i++)
        {
            storm.Step(0.1f);
            Assert.True(storm.Radius <= lastRadius + 0.01f);
            lastRadius = storm.Radius;
        }
        Assert.True(storm.Closed);
        Assert.Equal(cat.Storm.Count, phases);
        Assert.True(storm.Radius < 100f);
        Assert.True(storm.IsOutside(storm.CenterX + storm.Radius + 50f, storm.CenterY));
        Assert.True(storm.DamagePerSecond >= cat.Storm[^1].DamagePerSecond);
    }

    // ------------------------------------------------------------------ inventory, ammo pouch, heals

    [Fact]
    public void Ammo_GoesToThePouch_AndTakesNoSlot()
    {
        var cat = Cat();
        var kit = NewKit(cat);
        var r = RoyaleInventory.TryTake(kit, cat, "br_ammo_light", 30, out int taken, out _, out _);
        Assert.Equal(RoyaleTakeResult.Taken, r);
        Assert.Equal(30, taken);
        Assert.Equal(30, kit.Ammo.Get("br_ammo_light"));
        for (int i = 0; i < Inventory.Size; i++)
            Assert.Null(kit.Inventory[i]);

        // Capped per type; the rest stays on the ground.
        int cap = kit.Ammo.Cap("br_ammo_light");
        r = RoyaleInventory.TryTake(kit, cat, "br_ammo_light", cap, out taken, out _, out _);
        Assert.Equal(RoyaleTakeResult.Partial, r);
        Assert.Equal(cap, kit.Ammo.Get("br_ammo_light"));
        Assert.False(RoyaleInventory.AutoPickup(kit, cat, "br_ammo_light"));
        Assert.True(RoyaleInventory.AutoPickup(kit, cat, "br_ammo_shells"));
    }

    [Fact]
    public void Reload_DrawsFromThePouch()
    {
        var cat = Cat();
        var kit = NewKit(cat);
        kit.Ammo.Add("br_ammo_medium", 20);
        Assert.Equal(20, RoyaleInventory.Reserve(kit, cat, "rifle"));
        Assert.Equal(20, RoyaleInventory.DrawAmmo(kit, cat, "rifle", 30));
        Assert.Equal(0, RoyaleInventory.Reserve(kit, cat, "rifle"));
    }

    [Fact]
    public void Guns_ThreeAtMost_SameKindReplaces_FourthSwapsTheOneInHand()
    {
        var cat = Cat();
        var kit = NewKit(cat);
        var inv = kit.Inventory;
        RoyaleInventory.TryTake(kit, cat, "rifle@1", 1, out _, out _, out _);
        RoyaleInventory.TryTake(kit, cat, "shotgun@2", 1, out _, out _, out _);
        RoyaleInventory.TryTake(kit, cat, "smg@0", 1, out _, out _, out _);
        Assert.Equal(3, RoyaleInventory.WeaponCount(inv, cat));

        var r = RoyaleInventory.TryTake(kit, cat, "rifle@4", 1, out _, out var swapped, out _);
        Assert.Equal(RoyaleTakeResult.Swapped, r);
        Assert.Equal("rifle@1", swapped?.Id);
        Assert.Equal(3, RoyaleInventory.WeaponCount(inv, cat));

        inv.SelectHotbar(1);   // the shotgun
        r = RoyaleInventory.TryTake(kit, cat, "sniper@3", 1, out _, out swapped, out _);
        Assert.Equal(RoyaleTakeResult.Swapped, r);
        Assert.Equal("shotgun@2", swapped?.Id);
        Assert.Equal("sniper@3", inv[1]?.Id);
    }

    [Fact]
    public void Heals_RespectTheirCaps()
    {
        var cat = Cat();
        var bandage = cat.Consumable("br_bandage")!;
        var plate = cat.Consumable("br_shield_plate")!;
        var vest = cat.Consumable("br_shield_vest")!;
        var medkit = cat.Consumable("br_medkit")!;

        Assert.Equal((75, 0), RoyaleConsumables.Apply(bandage, 70, 100, 0));
        Assert.False(RoyaleConsumables.CanUse(bandage, 75, 100, 0));
        Assert.Equal((100, 0), RoyaleConsumables.Apply(medkit, 10, 100, 0));
        Assert.Equal((100, 50), RoyaleConsumables.Apply(plate, 100, 100, 40));
        Assert.False(RoyaleConsumables.CanUse(plate, 100, 100, 50));
        Assert.Equal((100, 100), RoyaleConsumables.Apply(vest, 100, 100, 50));
    }

    [Fact]
    public void UsingAHeal_ConsumesOneOnlyWhenItFinishes()
    {
        var cat = Cat();
        var kit = NewKit(cat);
        kit.Inventory.Give("br_bandage", 2);
        Assert.True(RoyaleActions.BeginUse(cat, kit, "br_bandage", 40, 100, 0));
        Assert.False(RoyaleActions.StepUse(cat, kit, 0.5f, 40, 100, 0, out _, out _, out _));
        Assert.Equal(2, kit.Inventory.GetCount("br_bandage"));
        Assert.True(RoyaleActions.StepUse(cat, kit, 5f, 40, 100, 0, out int hp, out _, out _));
        Assert.Equal(55, hp);
        Assert.Equal(1, kit.Inventory.GetCount("br_bandage"));
    }

    [Fact]
    public void DropAll_SpillsAmmoToo()
    {
        var cat = Cat();
        var kit = NewKit(cat);
        kit.Ammo.Add("br_ammo_shells", 9);
        kit.Inventory.Give("rifle@2");
        var all = kit.DropAll();
        Assert.Contains(new ItemStack("br_ammo_shells", 9), all);
        Assert.Contains(new ItemStack("rifle@2", 1), all);
        Assert.Equal(0, kit.Ammo.Get("br_ammo_shells"));
    }

    // ------------------------------------------------------------------ gun reserve

    [Fact]
    public void GunState_ReloadsOnlyWhatTheReserveHolds_AndNotAtAllWithNone()
    {
        var w = new Weapon { Id = "t", MagazineSize = 10, ReloadTime = 0.5f, FireInterval = 0.05f };
        var gun = new GunState(w);
        gun.SetAmmo(2);
        gun.Update(0.01f, false, reloadPressed: true, reserve: 3);
        for (int i = 0; i < 20; i++) gun.Update(0.05f, false, false, reserve: 3);
        Assert.Equal(5, gun.Ammo);

        var dry = new GunState(w);
        dry.SetAmmo(0);
        dry.Update(0.01f, false, reloadPressed: true, reserve: 0);
        Assert.False(dry.IsReloading);
    }

    // ------------------------------------------------------------------ match flow

    private static ArenaMatchState NewRoyaleMatch(int bots, int seed = 3)
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var lobby = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(Mode: ArenaModeKind.BattleRoyale, MapId: "royale_ribnita", BotCount: bots)
                .Sanitize(catalog.Maps)
        };
        lobby.JoinOrUpdate(0, "Player", LoadoutCatalog.CreateDefault(weapons, looks).Active);
        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed) { LocalViewerSimId = 0 };
        match.InitializeFromLobby(lobby);
        return match;
    }

    [Fact]
    public void Match_DeploysEveryone_ThenEndsWithOneStanding_AndPlacesTheRest()
    {
        var match = NewRoyaleMatch(bots: 7);
        Assert.NotNull(match.Royale);
        Assert.Equal(8, match.RoyaleFieldSize);
        Assert.All(match.Combatants, c => Assert.NotNull(c.Royale));
        Assert.Equal(ArenaMatchPhase.Warmup, match.Phase);
        Assert.True(match.SetLandingPick("p:0", 1000f, 960f));

        for (int i = 0; i < 400 && match.Phase == ArenaMatchPhase.Warmup; i++)
            match.Step(0.1f, null);
        Assert.Equal(ArenaMatchPhase.Playing, match.Phase);
        Assert.All(match.Combatants, c => Assert.Equal(0, c.ArmorHp));
        Assert.All(match.Combatants, c => Assert.Equal(RoyaleConsumables.MaxShield, c.MaxArmorHp));

        var bots = match.Combatants.Where(c => c.IsBot).ToList();
        var winner = bots[0];
        winner.Health = 61;
        winner.ArmorHp = 25;
        foreach (var b in bots.Skip(1))
            match.RecordKill(winner.Key, b.Key, "rifle");
        Assert.Equal(ArenaMatchPhase.Playing, match.Phase);

        var player = match.FindPlayer(0)!;
        match.RecordKill(winner.Key, player.Key, "shotgun");
        Assert.Equal(ArenaMatchPhase.PostMatch, match.Phase);

        // Nobody respawns; places run from 2 (last out) to 8 (first out).
        Assert.All(match.Combatants.Where(c => c != winner), c => Assert.False(c.Alive));
        Assert.Equal(2, player.Royale!.Placement);
        Assert.Equal(8, bots[1].Royale!.Placement);
        Assert.Contains("LAST ONE STANDING", match.WinnerHeadline);

        // The death screen shows the killer's health at the moment of the kill.
        Assert.Equal(61, player.KillerHealthAtKill);
        Assert.Equal(25, player.KillerArmorAtKill);
    }

    [Fact]
    public void KillerHealth_IsSnapshotInEveryMode()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var lobby = new ArenaLobbyState { Config = new ArenaMatchConfig(Mode: ArenaModeKind.FreeForAll, MapId: "arena_killhouse", BotCount: 2) };
        lobby.JoinOrUpdate(0, "Player", LoadoutCatalog.CreateDefault(weapons, looks).Active);
        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, 9) { LocalViewerSimId = 0 };
        match.InitializeFromLobby(lobby);
        for (int i = 0; i < 400 && match.Phase == ArenaMatchPhase.Warmup; i++)
            match.Step(0.1f, null);
        var bot = match.Combatants.First(c => c.IsBot);
        bot.Health = 38;
        match.RecordKill(bot.Key, "p:0", "pistol");
        Assert.Equal(38, match.FindPlayer(0)!.KillerHealthAtKill);
    }

    [Fact]
    public void Config_BattleRoyaleAllowsUpTo24Fighters_AndPacksItsFlags()
    {
        var (catalog, _, _) = LoadCatalogs();
        var cfg = new ArenaMatchConfig(Mode: ArenaModeKind.BattleRoyale, MapId: "arena_killhouse", BotCount: 40).Sanitize(catalog.Maps);
        Assert.Equal("royale_ribnita", cfg.MapId);
        Assert.Equal(ArenaMatchConfig.MaxRoyaleBots, cfg.BotCount);
        Assert.False(cfg.ShowRadar);
        Assert.False(cfg.AllowsKillstreaks);
    }

    // ------------------------------------------------------------------ LAN

    [Fact]
    public void Codec_RoundTrips_RoyaleMessages()
    {
        var messages = new NetMessage[]
        {
            new RoyaleLandingMessage(2, 1000.5f, 960.25f),
            new RoyaleRequestMessage(1, RoyaleRequestKind.OpenChest, 42, "medium,shells"),
            new RoyaleGrantMessage(17, "rifle@3", 1, 22),
            new RoyaleWorldOpMessage(RoyaleWorldOpKind.LootSpawn, 5, "br_ammo_light", 30, 10f, 20f, -1, 1f, 2f, 3f),
            new RoyaleStormMessage(2, true, 31.5f, 1200f, 1100f, 640f, 1180f, 1050f, 320f),
            new ArenaKillNoticeMessage("b:arena_bot_1", "p:0", "storm", false, false, 61, 25, 100, 4)
        };
        foreach (var m in messages)
            Assert.Equal(m, NetCodec.Decode(NetCodec.Encode(m)));

        var drop = new RoyaleDropMessage(1, 5f, 6f, 0f, 1f, true,
            new[] { new RoyaleItemNet("smg@1", 1, 14), new RoyaleItemNet("br_bandage", 3, -1) });
        var back = (RoyaleDropMessage)NetCodec.Decode(NetCodec.Encode(drop));
        Assert.Equal(drop.Items, back.Items);
        Assert.True(back.Spill);
    }
}
