using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Rendering.Fx;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Tests;

public class GoreAndDamageTests
{
    [Fact]
    public void HitLocation_HorizontalShots_DistinguishHeadTorsoAndLegs()
    {
        var npc = new Npc("target", "", "Target", "m", 8, 4, 16, "", "fog", maxHealth: 100);
        var centerX = npc.X + Npc.BodyWidth / 2f;
        var footY = npc.Y + Npc.BodyHeight;
        var box = Hurtbox.ForNpc(npc, 9f);

        // Aim at head (spriteY ~ 5 => drawY = footY - 19 => groundY = footY - 10)
        var headHit = HitLocation.Resolve(
            centerX - 60f, footY - 19f + 9f, 1f, 0f, 9f,
            hasAimPoint: true, centerX, footY - 19f,
            centerX, footY, box, Facing.South, DismemberedParts.None);
        Assert.Equal(HitZone.Head, headHit.Zone);

        // Aim at torso (spriteY ~ 13 => drawY = footY - 11 => groundY = footY - 2)
        var torsoHit = HitLocation.Resolve(
            centerX - 60f, footY - 11f + 9f, 1f, 0f, 9f,
            hasAimPoint: true, centerX, footY - 11f,
            centerX, footY, box, Facing.South, DismemberedParts.None);
        Assert.Equal(HitZone.Torso, torsoHit.Zone);

        // Aim at legs (spriteY ~ 20 => drawY = footY - 4 => groundY = footY + 5)
        var legHit = HitLocation.Resolve(
            centerX - 60f, footY - 4f + 9f, 1f, 0f, 9f,
            hasAimPoint: true, centerX - 2f, footY - 4f,
            centerX, footY, box, Facing.South, DismemberedParts.None);
        Assert.True(legHit.Zone is HitZone.LeftLeg or HitZone.RightLeg);
    }

    [Fact]
    public void HitLocation_SteepVerticalShot_HonorsCrosshairAimForHeadAndArms()
    {
        var npc = new Npc("target", "", "Target", "m", 8, 4, 16, "", "fog", maxHealth: 100);
        var centerX = npc.X + Npc.BodyWidth / 2f;
        var footY = npc.Y + Npc.BodyHeight;
        var box = Hurtbox.ForNpc(npc, 9f);

        // Shooting straight north from below, aiming directly at the NPC's head
        var head = HitLocation.Resolve(
            centerX, footY + 80f, 0f, -1f, 9f,
            hasAimPoint: true, centerX, footY - 19f,
            centerX, footY, box, Facing.South, DismemberedParts.None);
        Assert.Equal(HitZone.Head, head.Zone);

        // Aiming at viewer-left arm while NPC faces south => anatomical RightArm
        var rightArm = HitLocation.Resolve(
            centerX - 5f, footY + 80f, 0f, -1f, 9f,
            hasAimPoint: true, centerX - 5f, footY - 11f,
            centerX, footY, box, Facing.South, DismemberedParts.None);
        Assert.Equal(HitZone.RightArm, rightArm.Zone);

        // Same viewer-left column while NPC faces north => anatomical LeftArm
        var leftArm = HitLocation.Resolve(
            centerX - 5f, footY + 80f, 0f, -1f, 9f,
            hasAimPoint: true, centerX - 5f, footY - 11f,
            centerX, footY, box, Facing.North, DismemberedParts.None);
        Assert.Equal(HitZone.LeftArm, leftArm.Zone);
    }

    [Fact]
    public void DamageModel_AppliesHeadMultiplierFalloffAndArmorPenetration()
    {
        var shotgun = new Weapon
        {
            Id = "shotgun", Damage = 20, Range = 175, FalloffStart = 70, MinDamageScale = 0.35f,
            ArmorPenetration = 0.10f, GorePower = 1.85f
        };
        var sniper = new Weapon
        {
            Id = "sniper", Damage = 92, Range = 520, FalloffStart = 450, MinDamageScale = 0.90f,
            ArmorPenetration = 0.85f, GorePower = 2.65f
        };

        var closeTorso = DamageModel.ComputeDamage(shotgun.Damage, HitZone.Torso, 40f, shotgun, 0f, false);
        var farTorso = DamageModel.ComputeDamage(shotgun.Damage, HitZone.Torso, 170f, shotgun, 0f, false);
        Assert.True(closeTorso > farTorso * 2, $"Expected strong shotgun falloff ({closeTorso} vs {farTorso}).");

        // Armor reduces shotgun torso hit, sniper mostly ignores armor, and headshots bypass torso armor entirely.
        var unarmoredShotgun = DamageModel.ComputeDamage(shotgun.Damage, HitZone.Torso, 40f, shotgun, 0f, false);
        var armoredShotgun = DamageModel.ComputeDamage(shotgun.Damage, HitZone.Torso, 40f, shotgun, 0.40f, false);
        Assert.True(armoredShotgun < unarmoredShotgun);

        var armoredSniper = DamageModel.ComputeDamage(sniper.Damage, HitZone.Torso, 200f, sniper, 0.40f, false);
        Assert.True(armoredSniper >= 85, $"Expected sniper AP to punch through armor, got {armoredSniper}.");

        var headshot = DamageModel.ComputeDamage(28, HitZone.Head, 50f, null, 0.50f, false);
        Assert.Equal((int)MathF.Round(28 * DamageModel.NpcHeadMultiplier), headshot);
    }

    [Fact]
    public void CombatSystem_HeadshotDecapitates_AndArmShotDisarms_AndLegShotCripples()
    {
        var map = EmptyMap(20, 10);
        var sniper = new Weapon
        {
            Id = "sniper", Damage = 92, FireInterval = 0.2f, MagazineSize = 5,
            ProjectileSpeed = 1200, Range = 500, GorePower = 2.6f, ArmorPenetration = 0.85f
        };
        var weapons = new Dictionary<string, Weapon> { ["sniper"] = sniper };

        // 1) Headshot kills & decapitates
        var headVictim = new Npc("h", "", "Target", "m", 10, 4, 16, "", "fog", maxHealth: 80);
        var player = new Player(0, 3 * 16, 4 * 16);
        var sys = new CombatSystem(new CombatConfig(), weapons, map.IsBlocked, seed: 1);
        sys.Equip(sniper);

        var headX = headVictim.X + Npc.BodyWidth / 2f;
        var headY = headVictim.Y + Npc.BodyHeight - 19f;
        sys.UpdatePlayerGun(player, map, headX, headY, true, false, 1 / 60f);
        for (var i = 0; i < 20 && !headVictim.IsDead; i++)
            sys.Step(1 / 60f, map, new[] { headVictim }, player);

        Assert.True(headVictim.IsDead);
        Assert.True(headVictim.BodyDamage.IsDecapitated);
        Assert.Contains(sys.Events, e => e.Kind == CombatEventKind.NpcKilled && e.Critical && (e.Severed & DismemberedParts.Head) != 0);

        // 2) Shooting right arm of a tough officer severs it: one-armed, still armed (only losing both arms disarms)
        var armVictim = new Npc("a", "", "Officer", "m", 10, 4, 16, "", "navy", PanicKind.Fight, maxHealth: 180);
        sys.ClearEvents();
        sys.Reset();
        var armX = armVictim.X + Npc.BodyWidth / 2f - 5f;
        var armY = armVictim.Y + Npc.BodyHeight - 11f;
        player.SetPosition(armX - Player.BodyWidth / 2f, armVictim.Y + 48f);
        sys.UpdatePlayerGun(player, map, armX, armY, true, false, 1 / 60f);
        for (var i = 0; i < 20; i++)
            sys.Step(1 / 60f, map, new[] { armVictim }, player);

        Assert.True((armVictim.BodyDamage.Severed & DismemberedParts.RightArm) != 0, "Expected sniper arm shot to sever right arm.");
        Assert.False(armVictim.BodyDamage.IsDisarmed);
        Assert.True(armVictim.BodyDamage.IsOneArmed);
        Assert.True(armVictim.BodyDamage.Wounds.Count > 0);

        // 3) Shooting leg cripples movement speed and severs leg
        var legVictim = new Npc("l", "", "Thug", "m", 10, 4, 16, "", "fog", maxHealth: 180);
        sys.ClearEvents();
        sys.Reset();
        var legX = legVictim.X + Npc.BodyWidth / 2f - 2f;
        var legY = legVictim.Y + Npc.BodyHeight - 3f;
        player.SetPosition(legX - Player.BodyWidth / 2f, legVictim.Y + 48f);
        sys.UpdatePlayerGun(player, map, legX, legY, true, false, 1 / 60f);
        for (var i = 0; i < 20; i++)
            sys.Step(1 / 60f, map, new[] { legVictim }, player);

        Assert.True(legVictim.BodyDamage.IsCrippled);
        Assert.True(legVictim.BodyDamage.MoveSpeedScale < 0.7f);
        Assert.True(legVictim.BodyDamage.HasMissingLeg);
    }

    [Fact]
    public void SawedOffShotgun_PointBlankHeadshot_ObliteratesHeadAndAllowsFollowUpPellets()
    {
        var map = EmptyMap(20, 10);
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "weapons.json"));
        var victim = new Npc("v", "", "Thug", "m", 8, 4, 16, "", "fog", maxHealth: 75);
        var player = new Player(0, victim.X - 36f, victim.Y);
        var sys = new CombatSystem(new CombatConfig(), weapons, map.IsBlocked, seed: 5);
        sys.Equip(weapons["sawed_off"]);

        var headX = victim.X + Npc.BodyWidth / 2f;
        var headY = victim.Y + Npc.BodyHeight - 19f;
        sys.UpdatePlayerGun(player, map, headX, headY, true, false, 1 / 60f);
        for (var i = 0; i < 20; i++)
            sys.Step(1 / 60f, map, new[] { victim }, player);

        Assert.True(victim.IsDead);
        Assert.True(victim.BodyDamage.IsDecapitated, "Point-blank sawed-off headshot should blow the head off.");
        Assert.Single(sys.Events, e => e.Kind == CombatEventKind.NpcKilled);
        Assert.True(victim.BodyDamage.Wounds.Count >= 2, "Multiple buckshot pellets should leave visible wounds.");
    }

    [Fact]
    public void ProtectedStoryCastNpc_NeverDismembers_AndClampsAtOneHp()
    {
        var map = EmptyMap(20, 10);
        var sniper = new Weapon
        {
            Id = "sniper", Damage = 120, FireInterval = 0.2f, MagazineSize = 5,
            ProjectileSpeed = 1200, Range = 500, GorePower = 3.0f
        };
        var nina = new Npc("babushka_nina", "", "Babushka Nina", "m", 10, 4, 16, "nina_intro", "pink", maxHealth: 60);
        var player = new Player(0, 3 * 16, 4 * 16);
        var sys = new CombatSystem(new CombatConfig(), new Dictionary<string, Weapon> { ["sniper"] = sniper }, map.IsBlocked);
        sys.Equip(sniper);

        var headX = nina.X + Npc.BodyWidth / 2f;
        var headY = nina.Y + Npc.BodyHeight - 19f;
        sys.UpdatePlayerGun(player, map, headX, headY, true, false, 1 / 60f);
        for (var i = 0; i < 20; i++)
            sys.Step(1 / 60f, map, new[] { nina }, player);

        Assert.False(nina.IsDead);
        Assert.Equal(1, nina.Health.Current);
        Assert.Equal(DismemberedParts.None, nina.BodyDamage.Severed);
    }

    [Fact]
    public void Bleeding_TicksDamageAndDrips_AndFieldDressingStopsIt_AndReviveResetsBody()
    {
        var map = EmptyMap(10, 10);
        var npc = new Npc("bleeder", "", "Bleeder", "m", 5, 5, 16, "", "fog", maxHealth: 20);
        var player = new Player(0, 16, 16, maxHealth: 100);
        var sys = new CombatSystem(new CombatConfig(), new Dictionary<string, Weapon>(), map.IsBlocked);

        npc.BodyDamage.RecordHit(HitZone.Torso, 10, 8, 12, 2, 1, bleedRate: 12f, bleedDuration: 5f);
        npc.Health.Damage(10);
        var sawDrip = false;
        for (var i = 0; i < 120 && !npc.IsDead; i++)
        {
            sys.Step(1 / 60f, map, new[] { npc }, player);
            if (sys.Events.Any(e => e.Kind == CombatEventKind.BleedDrip))
                sawDrip = true;
        }

        Assert.True(sawDrip, "Bleeding NPC should emit BleedDrip events.");
        Assert.True(npc.IsDead, "Severe bleeding should eventually kill a low-HP NPC.");

        // ReviveFull automatically clears all wounds, severed parts, and bleeding.
        npc.BodyDamage.Sever(DismemberedParts.Head);
        npc.Health.ReviveFull();
        Assert.False(npc.IsDead);
        Assert.Equal(DismemberedParts.None, npc.BodyDamage.Severed);
        Assert.Empty(npc.BodyDamage.Wounds);
        Assert.False(npc.BodyDamage.IsBleeding);

        // Field dressing stops player bleeding even at full HP and heals when hurt.
        var items = new ItemCatalog(new[]
        {
            new ItemDef("field_dressing", "", "Field dressing", ItemCategory.Consumable, heal: 65, stopsBleed: true)
        });
        var inv = new Inventory(id => items.GetOrFallback(id).MaxStack);
        inv.Give("field_dressing", 2);
        player.Health.Damage(40);
        player.BodyDamage.RecordHit(HitZone.Torso, 40, 8, 12, 2, 7, bleedRate: 5f, bleedDuration: 10f);
        Assert.True(player.BodyDamage.IsBleeding);

        var res = ItemUse.TryUseSelected(inv, items, player.Health, out _, player.BodyDamage);
        Assert.Equal(ItemUseResult.Healed, res);
        Assert.False(player.BodyDamage.IsBleeding);
        Assert.Equal(100, player.Health.Current);
        Assert.Empty(player.BodyDamage.Wounds);
    }

    [Fact]
    public void BodyGoreRaster_DecapitatesAndStampsWoundsOnlyOnOpaquePixels()
    {
        Palette.LoadDefaults();
        var root = RepoRoot();
        var sheet = CharacterDef.LoadFromFile(Path.Combine(root, "content", "sprites", "civilian_a.character.json"));
        var dmg = new BodyDamageState();
        dmg.RecordHit(HitZone.Torso, 30, 8, 12, 3, 5, 0f, 0f);
        dmg.Sever(DismemberedParts.Head);

        var baked = BodyGoreRaster.BakeDamagedSheet(sheet, dmg);
        Assert.Equal(sheet.Pixels.Length, baked.Length);

        // Head rows (0..8) in south frame 0 must be completely transparent after decapitation.
        for (var y = 0; y <= 8; y++)
        for (var x = 0; x < sheet.FrameWidth; x++)
            Assert.Equal(0, baked[y * sheet.SheetWidth + x].A);

        // Neck stump at row 9..10 must contain bloody/bone pixels.
        var neckBlood = 0;
        for (var x = 5; x <= 10; x++)
        {
            if (baked[9 * sheet.SheetWidth + x].A > 0)
                neckBlood++;
        }
        Assert.True(neckBlood >= 3, "Expected visible bloody neck stump pixels.");

        // Severed head extraction produces non-empty cropped pixel art from the character sheet.
        var headPixels = BodyGoreRaster.ExtractSeveredPart(sheet, DismemberedParts.Head, out var hw, out var hh);
        Assert.True(hw > 0 && hh > 0);
        Assert.True(headPixels.Count(c => c.A > 0) > 20);
    }

    [Fact]
    public void CombatFx_SeveredLimb_ArcsBouncesShedsBloodAndSettles()
    {
        Palette.LoadDefaults();
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "weapons.json"));
        var fx = new CombatFx(weapons, new CombatConfig(), sfx: null);
        var npc = new Npc("v", "", "Victim", "m", 5, 5, 16, "", "fog", maxHealth: 60, spriteId: "civilian_a");

        fx.Handle(new CombatEvent
        {
            Kind = CombatEventKind.NpcKilled,
            X = npc.X + 6,
            Y = npc.Y + 16,
            Height = 18,
            DirX = 1f,
            DirY = 0f,
            WeaponId = "revolver",
            Npc = npc,
            FromPlayer = true,
            Damage = 114,
            HitZone = HitZone.Head,
            Severed = DismemberedParts.Head,
            HeadPopped = false,
            Critical = true,
            WoundSeverity = 3
        });

        Assert.Single(fx.Limbs);
        for (var i = 0; i < 240; i++)
            fx.Update(1 / 60f);

        Assert.True(fx.Limbs[0].Resting, "Severed head should eventually come to rest on the ground.");
        Assert.True(fx.Limbs[0].Pool > 0.1f, "Resting severed head should grow a blood puddle.");
        Assert.True(fx.Splats.Count >= 5, "Tumbling head and arterial spray should leave ground blood splats.");
    }

    [Fact]
    public void AllEightWeapons_HaveValidSpritesIconsItemsAndSfx()
    {
        Palette.LoadDefaults();
        var root = RepoRoot();
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(root, "content", "data", "weapons.json"));
        var config = CombatConfig.LoadFromFile(Path.Combine(root, "content", "data", "combat.json"));
        var items = ItemCatalog.LoadFromFile(Path.Combine(root, "content", "data", "items.json"));
        var sfx = SfxRecipe.LoadFromFile(Path.Combine(root, "content", "data", "sfx.json"));

        var expected = new[] { "pistol", "shotgun", "rifle", "revolver", "smg", "sawed_off", "sniper", "lmg" };
        foreach (var id in expected)
        {
            Assert.Contains(id, config.Slots);
            Assert.True(weapons.TryGetValue(id, out var w), $"Missing weapon '{id}'");
            Assert.True(items.TryGet(id, out var item), $"Missing item '{id}'");
            Assert.Equal(ItemCategory.Weapon, item.Category);

            var spritePath = Path.Combine(root, "content", "sprites", $"{w.Sprite}.sprite.json");
            Assert.True(File.Exists(spritePath), $"Missing gun sprite {spritePath}");
            var sprite = SpriteDef.LoadFromFile(spritePath);
            Assert.True(w.MuzzleX > w.GripX && w.MuzzleX < sprite.Width, $"{id}: muzzle out of sprite bounds");

            var iconPath = Path.Combine(root, "content", "icons", $"{item.Icon}.sprite.json");
            Assert.True(File.Exists(iconPath), $"Missing weapon icon {iconPath}");
            _ = SpriteDef.LoadFromFile(iconPath);

            Assert.True(sfx.ContainsKey(w.Sound), $"Missing gunshot SFX '{w.Sound}' for '{id}'");
        }

        // Trauma & bandage SFX recipes exist too.
        foreach (var extra in new[] { "headshot", "dismember", "limb_thud", "bandage" })
            Assert.True(sfx.ContainsKey(extra), $"Missing SFX '{extra}'");
    }

    private static TileMap EmptyMap(int w, int h)
    {
        var tiles = new int[w * h];
        var col = new bool[w * h];
        Array.Fill(tiles, 1);
        return new TileMap("m", w, h, 16, tiles, col, 1, 1);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root");
    }
}
