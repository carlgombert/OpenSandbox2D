using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering.Fx;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class GunplayTests
{
    private static readonly Weapon Semi = new()
    {
        Id = "semi", FireInterval = 0.2f, MagazineSize = 3, ReloadTime = 1f,
        SpreadMin = 2f, SpreadPerShot = 4f, SpreadMax = 10f, SpreadRecovery = 20f
    };

    private static readonly Weapon Auto = new()
    {
        Id = "auto", FireInterval = 0.1f, Automatic = true, MagazineSize = 30, ReloadTime = 1f
    };

    [Fact]
    public void GunState_SemiAuto_NeedsReleaseBetweenShots()
    {
        var gun = new GunState(Semi);
        Assert.True(gun.Update(1 / 60f, true, false).HasFlag(GunTick.Fired));
        var fired = 0;
        for (var i = 0; i < 60; i++)
            if (gun.Update(1 / 60f, true, false).HasFlag(GunTick.Fired))
                fired++;
        Assert.Equal(0, fired);
    }

    [Fact]
    public void GunState_SemiAuto_BuffersTapDuringCooldown()
    {
        var gun = new GunState(Semi);
        gun.Update(1 / 60f, true, false);
        gun.Update(1 / 60f, false, false);
        // Tap again early (still cooling down), then release: the shot must still come out.
        gun.Update(0.05f, true, false);
        gun.Update(0.05f, false, false);
        var fired = false;
        for (var i = 0; i < 10 && !fired; i++)
            fired = gun.Update(0.02f, false, false).HasFlag(GunTick.Fired);
        Assert.True(fired);
    }

    [Fact]
    public void GunState_Automatic_HoldsCadence()
    {
        var gun = new GunState(Auto);
        var fired = 0;
        for (var i = 0; i < 60; i++) // one second at 60 fps
            if (gun.Update(1 / 60f, true, false).HasFlag(GunTick.Fired))
                fired++;
        Assert.InRange(fired, 10, 11);
    }

    [Fact]
    public void GunState_EmptyMagazine_AutoReloadsAndRefills()
    {
        var gun = new GunState(Semi);
        GunTick last = GunTick.None;
        for (var i = 0; i < 3; i++)
        {
            last = gun.Update(0.3f, true, false);
            gun.Update(0.01f, false, false);
        }

        Assert.True(last.HasFlag(GunTick.ReloadStarted));
        Assert.Equal(0, gun.Ammo);
        Assert.True(gun.IsReloading);
        Assert.False(gun.Update(0.5f, true, false).HasFlag(GunTick.Fired));
        Assert.True(gun.Update(0.6f, false, false).HasFlag(GunTick.ReloadFinished));
        Assert.Equal(3, gun.Ammo);
    }

    [Fact]
    public void GunState_Bloom_GrowsWithFireAndRecovers()
    {
        var gun = new GunState(Semi);
        Assert.Equal(2f, gun.SpreadDegrees);
        gun.Update(0.01f, true, false);
        Assert.Equal(6f, gun.SpreadDegrees, 0.01f);
        gun.Update(1f, false, false);
        Assert.Equal(2f, gun.SpreadDegrees, 0.01f);
    }

    [Fact]
    public void ShotSpread_PelletsStayInsideCone()
    {
        var rng = new Random(1);
        var angles = new List<float>();
        for (var i = 0; i < 200; i++)
            ShotSpread.Angles(0.5f, 4f, 7, 24f, rng, angles);
        Assert.Equal(1400, angles.Count);
        var max = ShotSpread.MaxDeviation(4f, 24f, 7);
        Assert.All(angles, a => Assert.InRange(a, 0.5f - max - 1e-4f, 0.5f + max + 1e-4f));
    }

    [Fact]
    public void BulletSweep_Tiles_FindsThinWallAtHighSpeed()
    {
        var map = Map(10, 3, wallColumn: 5);
        // One frame of a 2000 px/s bullet jumps far past the 16 px wall tile.
        Assert.True(BulletSweep.SegmentTiles(map, map.IsBlocked, 8, 24, 150, 24, out var t, out var nx, out var ny, out var tx, out _));
        Assert.Equal(5, tx);
        Assert.Equal(-1, nx);
        Assert.Equal(0, ny);
        Assert.Equal((80f - 8f) / (150f - 8f), t, 0.01f);
    }

    [Fact]
    public void CombatSystem_PlayerShot_KillsNpc_AndEmitsEvents()
    {
        var map = Map(20, 8);
        var npc = new Npc("t", "T", "T", "m", 8, 3, 16, "", "fog", maxHealth: 1);
        var player = new Player(0, 2 * 16 + 2, 3 * 16 + 2);
        var sys = System(map);
        sys.Equip(new Weapon { Id = "p", FireInterval = 0.1f, MagazineSize = 5, ProjectileSpeed = 900, Range = 400, Knockback = 50 });

        var aimX = npc.X + Npc.BodyWidth / 2f;
        var aimY = npc.Y + Npc.BodyHeight - 10f;
        sys.UpdatePlayerGun(player, map, aimX, aimY, true, false, 1 / 60f);
        Assert.Contains(sys.Events, e => e.Kind == CombatEventKind.Shot && e.FromPlayer);
        for (var i = 0; i < 30 && !npc.IsDead; i++)
            sys.Step(1 / 60f, map, new[] { npc }, player);

        Assert.True(npc.IsDead);
        Assert.Contains(sys.Events, e => e.Kind == CombatEventKind.NpcKilled && e.Npc == npc);
        Assert.Empty(sys.Projectiles);
    }

    [Fact]
    public void CombatSystem_PlayerShot_HitsTalkableCharacter_WithoutKilling()
    {
        var map = Map(20, 8);
        var character = new Npc("babushka_nina", "", "Babushka Nina", "m", 8, 3, 16, "nina_intro", "pink", maxHealth: 2);
        var randomNpc = new Npc("bg_courtyard_a", "", "Local", "m", 10, 3, 16, "", "fog", isBackground: true, maxHealth: 1);
        Assert.False(character.CanBeKilled);
        Assert.True(randomNpc.CanBeKilled);

        var player = new Player(0, 2 * 16 + 2, 3 * 16 + 2);
        var sys = System(map);
        sys.Equip(new Weapon { Id = "p", Damage = 5, FireInterval = 0.05f, MagazineSize = 10, ProjectileSpeed = 900, Range = 400, Knockback = 50 });

        // Shoot the talkable character multiple times with overkill damage
        for (var shot = 0; shot < 3; shot++)
        {
            var aimX = character.X + Npc.BodyWidth / 2f;
            var aimY = character.Y + Npc.BodyHeight - 10f;
            sys.UpdatePlayerGun(player, map, aimX, aimY, true, false, 0.1f);
            sys.UpdatePlayerGun(player, map, aimX, aimY, false, false, 0.1f);
            for (var i = 0; i < 30; i++)
                sys.Step(1 / 60f, map, new[] { character }, player);
        }

        Assert.False(character.IsDead);
        Assert.Equal(1, character.Health.Current);
        Assert.True(character.CanTalk);
        Assert.Contains(sys.Events, e => e.Kind == CombatEventKind.NpcHit && e.Npc == character);
        Assert.DoesNotContain(sys.Events, e => e.Kind == CombatEventKind.NpcKilled && e.Npc == character);

        // Shoot the random non-talkable NPC — should die normally
        sys.ClearEvents();
        var rAimX = randomNpc.X + Npc.BodyWidth / 2f;
        var rAimY = randomNpc.Y + Npc.BodyHeight - 10f;
        sys.UpdatePlayerGun(player, map, rAimX, rAimY, true, false, 0.1f);
        for (var i = 0; i < 30 && !randomNpc.IsDead; i++)
            sys.Step(1 / 60f, map, new[] { randomNpc }, player);

        Assert.True(randomNpc.IsDead);
        Assert.Contains(sys.Events, e => e.Kind == CombatEventKind.NpcKilled && e.Npc == randomNpc);
    }

    [Fact]
    public void CombatSystem_Wall_StopsBullet_BeforeNpc()
    {
        var map = Map(20, 8, wallColumn: 6);
        var npc = new Npc("t", "T", "T", "m", 10, 3, 16, "", "fog", maxHealth: 1);
        var player = new Player(0, 2 * 16 + 2, 3 * 16 + 2);
        var sys = System(map);
        sys.Equip(new Weapon { Id = "p", MagazineSize = 5, ProjectileSpeed = 2000, Range = 600 });
        sys.UpdatePlayerGun(player, map, npc.X + 6, npc.Y + 6, true, false, 1 / 60f);
        for (var i = 0; i < 30; i++)
            sys.Step(1 / 60f, map, new[] { npc }, player);

        Assert.False(npc.IsDead);
        var impact = Assert.Single(sys.Events, e => e.Kind == CombatEventKind.WallImpact);
        Assert.InRange(impact.X, 6 * 16 - 1f, 6 * 16 + 0.5f);
    }

    [Theory]
    [InlineData(1f, 0f)]   // along the wall
    [InlineData(0f, -1f)]  // straight away from it
    public void CombatSystem_PressedAgainstWallBelow_ShotsAreNotStoppedByIt(float dirX, float dirY)
    {
        // Row 4 is a wall; the player stands on row 3 with their feet exactly on the wall's top edge,
        // where movement leaves a body that walks into it.
        var map = WallRowMap(20, 8, wallRow: 4);
        var player = new Player(0, 4 * 16 + 2, 4 * 16 - Player.BodyHeight);
        float footX = player.X + Player.BodyWidth / 2f, footY = player.Y + Player.BodyHeight;
        Assert.Equal(4 * 16f, footY);
        var sys = System(map);
        sys.Equip(new Weapon { Id = "p", MagazineSize = 5, ProjectileSpeed = 2000, Range = 600 });
        sys.UpdatePlayerGun(player, map, footX + dirX * 120f, footY - sys.BulletHeight + dirY * 120f, true, false, 1 / 60f);
        for (var i = 0; i < 10; i++)
            sys.Step(1 / 60f, map, Array.Empty<Npc>(), player);

        foreach (var e in sys.Events.Where(e => e.Kind == CombatEventKind.WallImpact))
        {
            float d = MathF.Sqrt((e.X - footX) * (e.X - footX) + (e.Y - footY) * (e.Y - footY));
            Assert.True(d > 40f, $"shot stopped {d:0.0} px from the shooter at ({e.X:0.0}, {e.Y:0.0})");
        }

        // Bots see along the same foot line: the wall below does not blind them either.
        Assert.True(new OpenSandbox2D.NpcAi.NavGrid(map).HasClearSight(footX, footY, footX + dirX * 120f, footY + dirY * 40f));
    }

    private static TileMap WallRowMap(int w, int h, int wallRow)
    {
        var tiles = new int[w * h];
        var collision = new bool[w * h];
        Array.Fill(tiles, 1);
        for (var x = 0; x < w; x++)
            collision[wallRow * w + x] = true;
        return new TileMap("m", w, h, 16, tiles, collision, 1, 1);
    }

    [Fact]
    public void CombatSystem_Bullets_FlyOverWater()
    {
        var map = Map(20, 8, wallColumn: 6);
        var sys = new CombatSystem(new CombatConfig(), new Dictionary<string, Weapon>(), (x, y) => false);
        var npc = new Npc("t", "T", "T", "m", 10, 3, 16, "", "fog", maxHealth: 1);
        var player = new Player(0, 2 * 16 + 2, 3 * 16 + 2);
        sys.Equip(new Weapon { Id = "p", MagazineSize = 5, ProjectileSpeed = 900, Range = 600 });
        sys.UpdatePlayerGun(player, map, npc.X + 6, npc.Y + 6, true, false, 1 / 60f);
        for (var i = 0; i < 30 && !npc.IsDead; i++)
            sys.Step(1 / 60f, map, new[] { npc }, player);
        Assert.True(npc.IsDead);
    }

    [Fact]
    public void CombatSystem_NpcShot_HurtsPlayer_ThenInvulnerable()
    {
        var map = Map(20, 8);
        var weapons = new Dictionary<string, Weapon>
        {
            ["npc_pistol"] = new() { Id = "npc_pistol", ProjectileSpeed = 600, Range = 400 }
        };
        var sys = new CombatSystem(new CombatConfig(), weapons, map.IsBlocked);
        var npc = new Npc("s", "S", "S", "m", 10, 3, 16, "", "fog");
        var player = new Player(0, 4 * 16 + 2, 3 * 16 + 2, maxHealth: 5);
        for (var shot = 0; shot < 2; shot++)
        {
            sys.FireNpc(npc, player.X + 6, player.Y + 6, map);
            for (var i = 0; i < 20; i++)
                sys.Step(1 / 60f, map, new[] { npc }, player);
        }

        // Second bullet arrives inside the invulnerability window.
        Assert.Equal(4, player.Health.Current);
        Assert.Single(sys.Events, e => e.Kind == CombatEventKind.PlayerHit);
    }

    [Fact]
    public void CombatSystem_Equip_KeepsEachMagazine()
    {
        var map = Map(10, 4);
        var player = new Player(0, 20, 20);
        var sys = System(map);
        var a = new Weapon { Id = "a", MagazineSize = 5 };
        var b = new Weapon { Id = "b", MagazineSize = 8 };
        sys.Equip(a);
        sys.UpdatePlayerGun(player, map, 100, 20, true, false, 0.1f);
        Assert.True(sys.Equip(b));
        Assert.Equal(8, sys.Gun!.Ammo);
        sys.Equip(a);
        Assert.Equal(4, sys.Gun!.Ammo);
        Assert.True(sys.Equip(null));
        Assert.Null(sys.Gun);
    }

    [Fact]
    public void CombatConfig_And_Weapons_LoadFromContent()
    {
        var root = RepoRoot();
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(root, "content", "data", "weapons.json"));
        var config = CombatConfig.LoadFromFile(Path.Combine(root, "content", "data", "combat.json"));
        Assert.All(config.Slots, id => Assert.True(weapons.ContainsKey(id), id));
        Assert.True(weapons.ContainsKey(config.NpcWeapon));
        Assert.True(weapons["rifle"].Automatic);
        Assert.All(weapons.Values, w => Assert.True(w.MuzzleX > w.GripX, w.Id));
    }

    [Fact]
    public void SfxSynth_RendersEveryRecipe_WithoutClipping()
    {
        var recipes = SfxRecipe.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "sfx.json"));
        Assert.NotEmpty(recipes);
        foreach (var r in recipes.Values)
        {
            var pcm = SfxSynth.Render(r);
            Assert.True(pcm.Length > SfxSynth.SampleRate * 0.04, r.Id);
            var peak = pcm.Max(v => Math.Abs((int)v));
            Assert.True(peak >= (int)(short.MaxValue * r.Volume * 0.9f) && peak <= short.MaxValue, $"{r.Id} peak {peak}");
            Assert.True(Math.Abs((int)pcm[^1]) < 200, $"{r.Id} ends with a click");
        }
    }

    [Fact]
    public void SfxSynth_IsDeterministic()
    {
        var r = new SfxRecipe { Id = "x", NoiseAmp = 1, ToneAmp = 0.5f, Seed = 4 };
        Assert.Equal(SfxSynth.Render(r), SfxSynth.Render(r));
    }

    [Fact]
    public void CameraFeel_KickSpringsBack_ShakeDecays()
    {
        var cam = new CameraFeel();
        cam.Kick(1, 0, 4);
        cam.AddTrauma(1f);
        var peak = 0f;
        for (var i = 0; i < 6; i++)
        {
            cam.Update(1 / 60f, 0, 0);
            peak = MathF.Max(peak, MathF.Abs(cam.OffsetX));
        }

        Assert.True(peak > 1.5f);
        for (var i = 0; i < 120; i++)
            cam.Update(1 / 60f, 0, 0);
        Assert.Equal(0f, cam.Trauma);
        Assert.InRange(cam.OffsetX, -0.1f, 0.1f);
    }

    [Fact]
    public void ParticleField_CasingBouncesThenRests()
    {
        var field = new ParticleField(8);
        var landings = 0;
        field.Landed += _ => landings++;
        field.Spawn(new Particle { Kind = ParticleKind.Casing, Z = 9, Vz = 80, Vx = 30, Gravity = 380, Life = 30, MaxLife = 30 });
        for (var i = 0; i < 120; i++)
            field.Update(1 / 60f);
        Assert.Equal(1, field.Count);
        Assert.True(field.Items[0].Resting);
        Assert.Equal(1, landings);
    }

    [Fact]
    public void ParticleField_BloodLands_AndBecomesSplat()
    {
        var field = new ParticleField(8);
        var splats = 0;
        field.Landed += p => { if (p.Kind == ParticleKind.Blood) splats++; };
        field.Spawn(new Particle { Kind = ParticleKind.Blood, Z = 9, Vz = 10, Gravity = 300, Life = 2, MaxLife = 2 });
        for (var i = 0; i < 60; i++)
            field.Update(1 / 60f);
        Assert.Equal(0, field.Count);
        Assert.Equal(1, splats);
    }

    [Fact]
    public void GunState_BurstFire_FiresThreeRoundsPerTap_ThenWaitsFireInterval()
    {
        var burst = new Weapon
        {
            Id = "burst", FireInterval = 0.34f, BurstCount = 3, BurstInterval = 0.055f,
            MagazineSize = 30, ReloadTime = 1.5f
        };
        var gun = new GunState(burst);
        var fired = 0;

        // Single tap & immediate release must still complete all 3 shots of the burst.
        if (gun.Update(0.016f, true, false).HasFlag(GunTick.Fired))
            fired++;
        for (var i = 0; i < 15; i++)
        {
            if (gun.Update(0.016f, false, false).HasFlag(GunTick.Fired))
                fired++;
        }

        Assert.Equal(3, fired);
        Assert.Equal(27, gun.Ammo);
        Assert.Equal(0, gun.BurstRemaining);

        // Next tap right after burst ends is still gated by inter-burst FireInterval.
        Assert.False(gun.Update(0.05f, true, false).HasFlag(GunTick.Fired));
        gun.Update(0.35f, false, false);
        // After waiting past FireInterval, a fresh tap starts a second 3-round burst.
        Assert.True(gun.Update(0.016f, true, false).HasFlag(GunTick.Fired));
        Assert.Equal(2, gun.BurstRemaining);
    }

    [Fact]
    public void GunState_BurstFire_CancelReloadAbortsRemainingBurst()
    {
        var burst = new Weapon
        {
            Id = "burst", FireInterval = 0.34f, BurstCount = 3, BurstInterval = 0.06f,
            MagazineSize = 30, ReloadTime = 1.5f
        };
        var gun = new GunState(burst);
        Assert.True(gun.Update(0.016f, true, false).HasFlag(GunTick.Fired));
        Assert.Equal(2, gun.BurstRemaining);
        gun.CancelReload();
        Assert.Equal(0, gun.BurstRemaining);
        for (var i = 0; i < 10; i++)
            Assert.False(gun.Update(0.02f, false, false).HasFlag(GunTick.Fired));
        Assert.Equal(29, gun.Ammo);
    }

    [Fact]
    public void GunState_ReloadSpeedScale_SpeedsUpReload()
    {
        var gun = new GunState(Semi);
        gun.Update(0.016f, true, false);
        Assert.True(gun.Update(0.016f, false, true, reloadSpeedScale: 0.7f).HasFlag(GunTick.ReloadStarted));
        Assert.True(gun.IsReloading);
        // Should finish by 0.72s (faster than base 1.0s).
        Assert.True(gun.Update(0.72f, false, false, reloadSpeedScale: 0.7f).HasFlag(GunTick.ReloadFinished));
        Assert.Equal(Semi.MagazineSize, gun.Ammo);
    }

    [Fact]
    public void GunState_MeleeWeapon_NeverConsumesAmmoOrReloads()
    {
        var knife = new Weapon { Id = "combat_knife", IsMelee = true, FireInterval = 0.35f, MagazineSize = 1 };
        var gun = new GunState(knife);
        for (var i = 0; i < 5; i++)
        {
            var t = gun.Update(0.4f, true, false);
            Assert.True(t.HasFlag(GunTick.Fired));
            Assert.False(t.HasFlag(GunTick.ReloadStarted));
            Assert.False(gun.IsReloading);
            gun.Update(0.02f, false, false);
        }
    }

    [Fact]
    public void CombatSystem_MeleeWeapon_HitsEnemyInArc_AndBlockedByWall()
    {
        var map = Map(12, 6);
        var player = new Player(0, 3 * 16 + 2, 3 * 16 + 2);
        var nearNpc = new Npc("near", "N", "Near", "m", 4, 3, 16, "", "fog", maxHealth: 60);
        var behindNpc = new Npc("back", "B", "Back", "m", 2, 3, 16, "", "fog", maxHealth: 60);
        var sys = System(map);
        sys.Equip(new Weapon
        {
            Id = "combat_knife", IsMelee = true, MeleeArcDegrees = 95f,
            Damage = 100, Range = 26f, FireInterval = 0.35f
        });

        // Swing east: hits nearNpc, misses behindNpc.
        sys.UpdatePlayerGun(player, map, player.X + 40f, player.Y + 6f, true, false, 1 / 60f);
        sys.Step(1 / 60f, map, new[] { nearNpc, behindNpc }, player);

        Assert.Contains(sys.Events, e => e.Kind == CombatEventKind.MeleeSlash && e.FromPlayer);
        Assert.True(nearNpc.IsDead);
        Assert.False(behindNpc.IsDead);

        // Wall between player and target blocks melee cleave.
        var walled = Map(12, 6, wallColumn: 4);
        var blockedNpc = new Npc("wall", "W", "Wall", "m", 5, 3, 16, "", "fog", maxHealth: 60);
        var wsys = System(walled);
        wsys.Equip(new Weapon
        {
            Id = "combat_knife", IsMelee = true, MeleeArcDegrees = 95f,
            Damage = 100, Range = 40f, FireInterval = 0.35f
        });
        wsys.UpdatePlayerGun(player, walled, player.X + 40f, player.Y + 6f, true, false, 1 / 60f);
        wsys.Step(1 / 60f, walled, new[] { blockedNpc }, player);
        Assert.False(blockedNpc.IsDead);
    }

    [Fact]
    public void CombatSystem_ExplosiveRocket_DamagesRadius_AndWallsShieldTargets()
    {
        var map = Map(20, 10, wallColumn: 10);
        var player = new Player(0, 2 * 16 + 2, 4 * 16 + 2);
        var exposed = new Npc("exp", "E", "Exposed", "m", 9, 4, 16, "", "fog", maxHealth: 80);
        var shielded = new Npc("shd", "S", "Shielded", "m", 11, 4, 16, "", "fog", maxHealth: 80);
        var sys = System(map);
        sys.Equip(new Weapon
        {
            Id = "rpg", Damage = 120, FireInterval = 0.9f, MagazineSize = 1, ReloadTime = 2f,
            ProjectileKind = ProjectileKind.Rocket, BlastRadius = 48f, BlastDamage = 120,
            ProjectileSpeed = 320f, Range = 420f
        });

        // Fire east toward the wall at col 10 (exposed sits just west of wall at col 9, shielded east at col 11).
        sys.UpdatePlayerGun(player, map, 10 * 16f, 4 * 16f + 6f, true, false, 1 / 60f);
        for (var i = 0; i < 40; i++)
            sys.Step(1 / 60f, map, new[] { exposed, shielded }, player);

        Assert.Contains(sys.Events, e => e.Kind == CombatEventKind.Explosion);
        Assert.True(exposed.IsDead);
        Assert.False(shielded.IsDead);
        Assert.Equal(80, shielded.Health.Current);
    }

    [Fact]
    public void WeaponsJson_NewArsenal_AllSpritesIconsAndSfxValid()
    {
        OpenSandbox2D.Rendering.Palette.LoadDefaults();
        var root = RepoRoot();
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(root, "content", "data", "weapons.json"));
        var items = OpenSandbox2D.Economy.ItemCatalog.LoadFromFile(Path.Combine(root, "content", "data", "items.json"));
        var sfx = SfxRecipe.LoadFromFile(Path.Combine(root, "content", "data", "sfx.json"));

        var expectedNew = new[]
        {
            "burst_rifle", "battle_rifle", "as_val", "auto_shotgun", "bolt_sniper",
            "crossbow", "stechkin", "pb_pistol", "rpg", "ballistic_knife", "combat_knife"
        };

        foreach (var id in expectedNew)
        {
            Assert.True(weapons.TryGetValue(id, out var w), $"Missing weapon {id}");
            Assert.True(w!.LoadoutSlot is "primary" or "secondary", $"Bad loadoutSlot on {id}: {w.LoadoutSlot}");
            Assert.True(items.TryGet(id, out _), $"Missing item {id}");
            Assert.True(sfx.ContainsKey(w.Sound), $"Missing SFX '{w.Sound}' for {id}");

            var spritePath = Path.Combine(root, "content", "sprites", $"{w.Sprite}.sprite.json");
            Assert.True(File.Exists(spritePath), $"Missing weapon sprite {spritePath}");
            var sprite = OpenSandbox2D.Rendering.SpriteDef.Parse(File.ReadAllText(spritePath));
            Assert.Equal(w.Sprite, sprite.Id);

            var iconPath = Path.Combine(root, "content", "icons", $"icon_{id}.sprite.json");
            Assert.True(File.Exists(iconPath), $"Missing weapon icon {iconPath}");
            var icon = OpenSandbox2D.Rendering.SpriteDef.Parse(File.ReadAllText(iconPath));
            Assert.Equal($"icon_{id}", icon.Id);
        }

        Assert.Equal(3, weapons["burst_rifle"].BurstCount);
        Assert.True(weapons["as_val"].IsSuppressed);
        Assert.True(weapons["pb_pistol"].IsSuppressed);
        Assert.True(weapons["crossbow"].IsSuppressed);
        Assert.Equal(ProjectileKind.Bolt, weapons["crossbow"].ProjectileKind);
        Assert.True(weapons["rpg"].IsExplosive);
        Assert.Equal(ProjectileKind.Rocket, weapons["rpg"].ProjectileKind);
        Assert.Equal(ProjectileKind.Blade, weapons["ballistic_knife"].ProjectileKind);
        Assert.True(weapons["combat_knife"].IsMelee);
        Assert.True(sfx.ContainsKey("explosion"));
        Assert.True(sfx.ContainsKey("gore_gib"));
    }

    [Fact]
    public void ExplosiveGore_CloseBlastObliteratesAndPostMortemBlastGibsExistingCorpse()
    {
        var map = Map(20, 12);
        var player = new Player(0, 2 * 16f, 5 * 16f);
        var closeNpc = new Npc("close", "C", "Close", "m", 8, 5, 16, "", "fog", maxHealth: 80);
        var corpseNpc = new Npc("dead", "D", "Dead", "m", 9, 5, 16, "", "fog", maxHealth: 80);
        corpseNpc.Health.Damage(80); // Already dead intact corpse!
        Assert.False(corpseNpc.BodyDamage.IsObliterated);

        var sys = System(map);
        sys.ResolveExplosion(
            ex: closeNpc.X + Npc.BodyWidth * 0.5f,
            ey: closeNpc.Y + Npc.BodyHeight,
            radius: 56f,
            blastDamage: 145,
            selfDamageScale: 0.65f,
            weaponId: "rpg",
            ownerPlayerId: 0,
            isRemote: false,
            fromAlly: false,
            map: map,
            npcs: new[] { closeNpc, corpseNpc },
            player: player,
            directNpc: closeNpc);

        // Living close victim is completely obliterated with all limbs + torso shredded
        Assert.True(closeNpc.IsDead);
        Assert.True(closeNpc.BodyDamage.IsObliterated);
        Assert.True(closeNpc.BodyDamage.IsDecapitated);
        Assert.True(closeNpc.BodyDamage.IsTorsoShredded);
        Assert.True((closeNpc.BodyDamage.Severed & DismemberedParts.LeftArm) != 0);
        Assert.True((closeNpc.BodyDamage.Severed & DismemberedParts.RightArm) != 0);
        Assert.True((closeNpc.BodyDamage.Severed & DismemberedParts.LeftLeg) != 0);
        Assert.True((closeNpc.BodyDamage.Severed & DismemberedParts.RightLeg) != 0);

        // Already-dead intact corpse caught in the RPG blast is blown apart post-mortem!
        Assert.True(corpseNpc.BodyDamage.IsObliterated);
        Assert.Contains(sys.Events, e => e.Npc == corpseNpc && e.PostMortem && (e.Severed & DismemberedParts.Obliterated) != 0);
    }

    [Fact]
    public void CombatFx_ObliterationLaunchesMultipleLimbsGibsStreaksAndWallBlood()
    {
        OpenSandbox2D.Rendering.Palette.LoadDefaults();
        var root = RepoRoot();
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(root, "content", "data", "weapons.json"));
        var fx = new OpenSandbox2D.Rendering.Fx.CombatFx(weapons, new CombatConfig(), null)
        {
            // Vertical wall just east of the blast at x = 130 so flying limbs & gibs slam into it!
            IsSolidWorld = (wx, wy) => wx >= 130f || wx <= 70f
        };

        var npc = new Npc("target", "T", "Target", "m", 6, 5, 16, "", "fog", maxHealth: 80, spriteId: "player");
        npc.Health.Damage(80);
        var all = DismemberedParts.Obliterated | DismemberedParts.Head | DismemberedParts.LeftArm
            | DismemberedParts.RightArm | DismemberedParts.LeftLeg | DismemberedParts.RightLeg | DismemberedParts.TorsoShredded;
        npc.BodyDamage.SeverMask(all);

        fx.Handle(new CombatEvent
        {
            Kind = CombatEventKind.NpcKilled,
            X = 100f,
            Y = 90f,
            Height = 10f,
            DirX = 1f,
            DirY = 0f,
            Radius = 1f,
            WeaponId = "rpg",
            Npc = npc,
            FromPlayer = true,
            Damage = 145,
            Severed = all,
            Critical = true,
            WoundSeverity = 3
        });

        Assert.True(fx.Limbs.Count >= 5, $"Expected all limbs + torn torso launched, got {fx.Limbs.Count}");
        Assert.True(fx.Gibs.Count >= 20, $"Expected chunky meat/bone gibs, got {fx.Gibs.Count}");
        Assert.True(fx.Streaks.Count >= 8, $"Expected radial ground blood streaks, got {fx.Streaks.Count}");
        Assert.True(fx.TryGetCorpse(npc, out var corpse) && corpse.Obliterated);

        // Step physics: limbs & gibs fly into the nearby walls and splatter blood onto them!
        for (int i = 0; i < 90; i++)
            fx.Update(1f / 60f);

        Assert.NotEmpty(fx.WallBloods);
        Assert.NotEmpty(fx.Splats);
    }

    private static CombatSystem System(TileMap map) =>
        new(new CombatConfig(), new Dictionary<string, Weapon>(), map.IsBlocked);

    private static TileMap Map(int w, int h, int wallColumn = -1)
    {
        var tiles = new int[w * h];
        var collision = new bool[w * h];
        Array.Fill(tiles, 1);
        if (wallColumn >= 0)
        {
            for (var y = 0; y < h; y++)
                collision[y * w + wallColumn] = true;
        }

        return new TileMap("m", w, h, 16, tiles, collision, 1, 1);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root");
    }
}
