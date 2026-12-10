using FreeTown.Audio;
using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.Rendering.Fx;
using FreeTown.World;

namespace FreeTown.Tests;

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
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "FreeTown.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root");
    }
}
