using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public sealed class FreePlayCastRespawnTests
{
    private const int Ts = 16;

    private static TileMap OpenRoom(string id = "town_center", int w = 20, int h = 12)
    {
        var tiles = new int[w * h];
        var collision = new bool[w * h];
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            tiles[y * w + x] = 1;
            collision[y * w + x] = x == 0 || y == 0 || x == w - 1 || y == h - 1;
        }

        return new TileMap(id, w, h, Ts, tiles, collision, 2, 2);
    }

    private static CombatSystem MakeCombat(TileMap map, bool allowKillCast)
    {
        var weapon = new Weapon
        {
            Id = "pistol",
            Damage = 5,
            FireInterval = 0.05f,
            MagazineSize = 10,
            ProjectileSpeed = 900,
            Range = 400,
            Knockback = 20
        };
        var weapons = new Dictionary<string, Weapon>(StringComparer.OrdinalIgnoreCase) { [weapon.Id] = weapon };
        var sys = new CombatSystem(new CombatConfig(), weapons, map.IsBlocked)
        {
            AllowKillCast = allowKillCast
        };
        sys.Equip(weapon);
        return sys;
    }

    [Fact]
    public void CombatSystem_AllowKillCast_KillsCastCharacter_WhileStoryModeProtects()
    {
        var map = OpenRoom();
        var player = new Player(0, 2 * Ts + 2, 4 * Ts + 2);
        var nina = new Npc("babushka_nina", "", "Babushka Nina", map.Id, 8, 4, Ts, "nina_intro", "pink", maxHealth: 3);
        Assert.True(nina.IsCastCharacter);
        Assert.False(nina.CanBeKilled);

        // Story mode (AllowKillCast = false): stays alive at 1 HP.
        var storyCombat = MakeCombat(map, allowKillCast: false);
        var aimX = nina.X + Npc.BodyWidth / 2f;
        var aimY = nina.Y + Npc.BodyHeight - 10f;
        storyCombat.UpdatePlayerGun(player, map, aimX, aimY, true, false, 0.1f);
        for (var i = 0; i < 30; i++)
            storyCombat.Step(1 / 60f, map, [nina], player);
        Assert.False(nina.IsDead);
        Assert.Equal(1, nina.Health.Current);

        // Free Play (AllowKillCast = true): cast character dies normally.
        var freePlayCombat = MakeCombat(map, allowKillCast: true);
        freePlayCombat.UpdatePlayerGun(player, map, aimX, aimY, true, false, 0.1f);
        for (var i = 0; i < 30 && !nina.IsDead; i++)
            freePlayCombat.Step(1 / 60f, map, [nina], player);
        Assert.True(nina.IsDead);
        Assert.Contains(freePlayCombat.Events, e => e.Kind == CombatEventKind.NpcKilled && e.Npc == nina);

        // LAN guest hit via ApplyNpcHit also kills cast characters in Free Play.
        var ivan = new Npc("shopkeeper_ivan", "", "Ivan", map.Id, 10, 4, Ts, "ivan_shop", "gold", maxHealth: 3);
        freePlayCombat.ClearEvents();
        freePlayCombat.ApplyNpcHit(ivan, damage: 5, knockback: 10f, dirX: 1f, dirY: 0f, weaponId: "pistol", ownerSimId: 1);
        Assert.True(ivan.IsDead);
        Assert.Contains(freePlayCombat.Events, e => e.Kind == CombatEventKind.NpcKilled && e.Npc == ivan);
    }

    [Fact]
    public void NpcWorld_FreePlayCastCharacter_RespawnsAfterTenSeconds_AndCanBeKilledAgain()
    {
        var map = OpenRoom();
        var places = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["bench"] = new(map.Id, 12, 6, Facing.South)
        };
        var schedule = new List<ScheduleBlock>
        {
            new(0, 24, "bench", NpcActivity.Idle)
        };
        var nina = new Npc(
            "babushka_nina", "", "Babushka Nina", map.Id, 12, 6, Ts,
            "nina_intro", "pink", PanicKind.Flee, maxHealth: 3, places: places, schedule: schedule);

        var world = new NpcWorld([nina], id => id == map.Id ? map : null)
        {
            CastRespawnSeconds = NpcWorld.DefaultCastRespawnSeconds
        };

        // Simulate fleeing away from her bench, then getting killed.
        nina.X = 4 * Ts;
        nina.Y = 3 * Ts;
        nina.Alerted = true;
        nina.Health.Damage(nina.Health.Max);
        Assert.True(nina.IsDead);
        Assert.False(nina.CanTalk);

        var frame = WorldPerceptionFrame.Create(hour: 12f);

        // 9.5 seconds elapsed: still dead, ~0.5s remaining.
        for (var i = 0; i < 19; i++)
            world.TickAll(in frame, 0.5f);
        Assert.True(nina.IsDead);
        Assert.Equal(NpcMode.Dead, nina.Mode);
        Assert.InRange(world.GetRespawnRemaining(nina.Id)!.Value, 0.4f, 0.6f);

        // Cross the 10-second mark: revives cleanly at her scheduled bench.
        world.TickAll(in frame, 0.6f);
        Assert.False(nina.IsDead);
        Assert.Equal(nina.Health.Max, nina.Health.Current);
        Assert.True(nina.CanTalk);
        Assert.False(nina.Alerted);
        Assert.Equal(NpcMode.Schedule, nina.Mode);
        Assert.Null(world.GetRespawnRemaining(nina.Id));
        Assert.Equal((12, 6), (nina.TileX(Ts), nina.TileY(Ts)));

        // Kill her a second time: another full 10-second respawn cycle works identically.
        nina.Health.Damage(nina.Health.Max);
        world.TickAll(in frame, 5f);
        Assert.True(nina.IsDead);
        world.TickAll(in frame, 5.1f);
        Assert.False(nina.IsDead);
        Assert.Equal(nina.Health.Max, nina.Health.Current);
    }

    [Fact]
    public void NpcWorld_SchedulelessCastCharacter_RespawnsAtHomeTile()
    {
        var map = OpenRoom();
        var clerk = new Npc("clerk_boris", "", "Boris", map.Id, 7, 5, Ts, "clerk_boris", "navy", maxHealth: 3);
        var world = new NpcWorld([clerk], id => id == map.Id ? map : null)
        {
            CastRespawnSeconds = NpcWorld.DefaultCastRespawnSeconds
        };

        clerk.X = 2 * Ts;
        clerk.Y = 2 * Ts;
        clerk.Health.Damage(clerk.Health.Max);

        var frame = WorldPerceptionFrame.Create(hour: 12f);
        world.TickAll(in frame, 10f);

        Assert.False(clerk.IsDead);
        Assert.Equal((7, 5), (clerk.TileX(Ts), clerk.TileY(Ts)));
    }

    [Fact]
    public void NpcWorld_BackgroundNpc_DoesNotRespawnInFreePlay_AndStoryModeDoesNotRespawnCast()
    {
        var map = OpenRoom();
        var bg = new Npc("bg_local", "", "Local", map.Id, 6, 4, Ts, "", "fog", isBackground: true, maxHealth: 2);
        var freeWorld = new NpcWorld([bg], id => id == map.Id ? map : null)
        {
            CastRespawnSeconds = NpcWorld.DefaultCastRespawnSeconds
        };
        bg.Health.Damage(bg.Health.Max);

        var frame = WorldPerceptionFrame.Create(hour: 12f);
        for (var i = 0; i < 30; i++)
            freeWorld.TickAll(in frame, 1f);

        Assert.True(bg.IsDead);
        Assert.Null(freeWorld.GetRespawnRemaining(bg.Id));

        // Story mode (CastRespawnSeconds == 0) never respawns dead cast NPCs.
        var cast = new Npc("babushka_nina", "", "Babushka Nina", map.Id, 8, 4, Ts, "nina_intro", "pink", maxHealth: 3);
        var storyWorld = new NpcWorld([cast], id => id == map.Id ? map : null);
        Assert.Equal(0f, storyWorld.CastRespawnSeconds);
        cast.Health.Damage(cast.Health.Max);
        for (var i = 0; i < 30; i++)
            storyWorld.TickAll(in frame, 1f);
        Assert.True(cast.IsDead);
    }

    [Fact]
    public void NpcWorld_SnapToSchedules_RevivesDeadCastInFreePlay_KeepsBackgroundDead()
    {
        var map = OpenRoom();
        var cast = new Npc("babushka_nina", "", "Babushka Nina", map.Id, 8, 4, Ts, "nina_intro", "pink", maxHealth: 3);
        var bg = new Npc("bg_local", "", "Local", map.Id, 6, 4, Ts, "", "fog", isBackground: true, maxHealth: 2);
        var world = new NpcWorld([cast, bg], id => id == map.Id ? map : null)
        {
            CastRespawnSeconds = NpcWorld.DefaultCastRespawnSeconds
        };

        cast.Health.Damage(cast.Health.Max);
        bg.Health.Damage(bg.Health.Max);

        world.SnapToSchedules(7f);
        Assert.False(cast.IsDead);
        Assert.Equal(cast.Health.Max, cast.Health.Current);
        Assert.True(bg.IsDead);
    }

    [Fact]
    public void NpcSync_Apply_SnapsPositionAndRevivesDeadCastNpcOnLanGuest()
    {
        var map = OpenRoom();
        var npc = new Npc("babushka_nina", "", "Babushka Nina", map.Id, 8, 4, Ts, "nina_intro", "pink", maxHealth: 3);
        npc.X = 50f;
        npc.Y = 50f;
        npc.Health.Damage(npc.Health.Max);
        Assert.True(npc.IsDead);

        var world = new NpcWorld([npc], id => id == map.Id ? map : null);
        var sync = new NpcSync();
        // Respawn position is within SnapDistance (40px) of death spot: should still jump, not glide a corpse.
        var snap = new NpcSnapshotMessage([
            new NpcState(npc.Id, map.Id, 62f, 58f, (byte)Facing.South, 0, false, false, npc.Health.Max)
        ]);

        sync.Apply(snap, new NpcWorldRoster(world));

        Assert.False(npc.IsDead);
        Assert.Equal(npc.Health.Max, npc.Health.Current);
        Assert.Equal(62f, npc.X);
        Assert.Equal(58f, npc.Y);
    }

    [Fact]
    public void NpcWorld_ResetMapNpcs_RevivesDeadNpcsInTargetBuildingOnly_AndRemovesDeadDynamic()
    {
        var rec = OpenRoom("interior_recwell");
        var other = OpenRoom("town_center");
        var gymReg = new Npc("bg_rec_bench", "", "Bench guy", rec.Id, 6, 4, Ts, "", "maroon", isBackground: true, maxHealth: 50);
        var bystander = new Npc("bg_town", "", "Local", other.Id, 5, 5, Ts, "", "fog", isBackground: true, maxHealth: 50);
        var dynCorpse = new Npc("militia_1", "", "Militia", rec.Id, 7, 5, Ts, "", "navy", maxHealth: 50) { IsDynamic = true };

        var world = new NpcWorld([gymReg, bystander], id => id == rec.Id ? rec : id == other.Id ? other : null);
        world.AddDynamicNpc(dynCorpse);

        // Player kills everyone inside the gym (plus someone in town) before starting Carl's mission.
        gymReg.X = 160f;
        gymReg.Y = 120f;
        gymReg.Alerted = true;
        gymReg.Health.Damage(gymReg.Health.Max);
        bystander.Health.Damage(bystander.Health.Max);
        dynCorpse.Health.Damage(dynCorpse.Health.Max);

        var reset = world.ResetMapNpcs("interior_recwell", 14f);

        Assert.Equal(1, reset);
        Assert.False(gymReg.IsDead);
        Assert.Equal(gymReg.Health.Max, gymReg.Health.Current);
        Assert.False(gymReg.Alerted);
        Assert.Equal((6, 4), (gymReg.TileX(Ts), gymReg.TileY(Ts)));
        Assert.Null(world.Find("militia_1"));       // dead dynamic corpse cleared
        Assert.True(bystander.IsDead);              // other map untouched
    }
}
