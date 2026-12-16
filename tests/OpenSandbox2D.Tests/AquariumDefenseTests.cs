using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class AquariumDefenseTests
{
    private static TileMap OpenAquariumMap()
    {
        const int w = 44;
        const int h = 24;
        var tiles = new int[w * h];
        var collision = new bool[w * h];
        for (var x = 0; x < w; x++)
        {
            collision[x] = true;
            collision[(h - 1) * w + x] = true;
        }

        for (var y = 0; y < h; y++)
        {
            collision[y * w] = true;
            collision[y * w + (w - 1)] = true;
        }

        return new TileMap(
            AquariumDefense.AquariumMapId,
            w,
            h,
            16,
            tiles,
            collision,
            AquariumDefense.RespawnTileX,
            AquariumDefense.RespawnTileY,
            Array.Empty<Door>());
    }

    private static (TileMap Map, NpcWorld World, Player Player) SetupArena()
    {
        var map = OpenAquariumMap();
        var world = new NpcWorld(Array.Empty<Npc>(), id => id == map.Id ? map : null);
        var player = new Player(0, AquariumDefense.PlayerRetryTileX * 16f, AquariumDefense.PlayerRetryTileY * 16f);
        return (map, world, player);
    }

    [Fact]
    public void Start_SpawnsHighHpPeterAndSetsProtectPeterHeader()
    {
        var (map, world, _) = SetupArena();
        var defense = new AquariumDefense();
        defense.Start(map, world);

        Assert.True(defense.Active);
        Assert.Equal("#PROTECTPETER", AquariumDefense.HeaderLabel);
        Assert.Equal(AquariumDefense.PeterMaxHp, defense.PeterHp);
        Assert.Equal(AquariumDefense.PeterMaxHp, defense.PeterHpMax);
        Assert.Equal(1, defense.WaveNumber);
        Assert.Equal(3, defense.WaveCount);
        Assert.Equal(14, defense.TotalEnemies);
        Assert.Equal(0f, defense.Progress01);
        Assert.True(Math.Abs(AquariumDefense.TankBreachTileX - AquariumDefense.RespawnTileX) >= 20,
            "Player respawn point should be far across the aquarium from Exhibit 7.");

        var peter = world.Find(AquariumDefense.PeterVipId);
        Assert.NotNull(peter);
        Assert.True(peter!.IsMissionAlly);
        Assert.True(peter.CanBeKilled);
        Assert.Equal(AquariumDefense.PeterMaxHp, peter.Health.Max);
    }

    [Fact]
    public void Fishmen_FireAtPeterAndPlayer_AndPlayerCannotHarmPeter()
    {
        var (map, world, player) = SetupArena();
        var waves = new[]
        {
            new[]
            {
                new FishmanSpec("npc_fishman", "npc_pistol", 3, 45f, 0.25f, PreferPeter: true)
            }
        };
        var defense = new AquariumDefense(waves);
        defense.Start(map, world);

        var peter = world.Find(AquariumDefense.PeterVipId)!;
        var sawShot = false;
        for (var i = 0; i < 180; i++)
        {
            var shots = defense.Update(1f / 60f, map, player, world);
            if (shots.Count > 0)
            {
                sawShot = true;
                break;
            }
        }

        Assert.True(sawShot, "Fish person should acquire line of sight and open fire.");

        // Friendly fire check: player bullet aimed right through Peter must skip IsMissionAlly.
        var repo = CutsceneRunnerTests.FindRepoRoot();
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "weapons.json"));
        var pistol = weapons["pistol"];
        var combat = new CombatSystem(new CombatConfig(), weapons, (tx, ty) => map.IsBlocked(tx, ty), seed: 1);
        combat.Equip(pistol);
        player.SetPosition(peter.X - 32f, peter.Y);
        var aimX = peter.X + Npc.BodyWidth * 0.5f;
        var aimY = peter.Y + Npc.BodyHeight * 0.5f;
        var npcs = world.OnMap(map.Id).ToList();
        combat.UpdatePlayerGun(player, map, aimX, aimY, trigger: true, reload: false, dt: 1f / 60f);
        for (var i = 0; i < 20; i++)
            combat.Step(1f / 60f, map, npcs, player);
        Assert.Equal(AquariumDefense.PeterMaxHp, peter.Health.Current);

        // Enemy bullet aimed right at Peter DOES hurt Peter.
        var fishman = npcs.First(n => n.IsMissionEnemy);
        fishman.X = peter.X + 36f;
        fishman.Y = peter.Y;
        combat.FireNpc(fishman, aimX, aimY, map, "npc_pistol");
        for (var i = 0; i < 25; i++)
            combat.Step(1f / 60f, map, npcs, player);
        Assert.True(peter.Health.Current < AquariumDefense.PeterMaxHp, "Enemy fishman fire should hurt Peter.");
    }

    [Fact]
    public void PeterDeath_RestartsEntireMissionFromWaveOne()
    {
        var (map, world, player) = SetupArena();
        var waves = new[]
        {
            new[] { new FishmanSpec("npc_fishman", "npc_pistol", 2, 40f, 1.5f, true) },
            new[] { new FishmanSpec("npc_fishman_b", "npc_pistol", 2, 40f, 1.5f, false) }
        };
        var defense = new AquariumDefense(waves);
        defense.Start(map, world);

        // Spawn and kill Wave 1 enemy so we reach Wave 2
        for (var i = 0; i < 30; i++)
            defense.Update(1f / 60f, map, player, world);
        var w1Enemy = world.OnMap(map.Id).Single(n => n.IsMissionEnemy);
        w1Enemy.Health.Damage(10);

        for (var i = 0; i < 160; i++)
            defense.Update(1f / 60f, map, player, world);
        Assert.Equal(2, defense.WaveNumber);
        Assert.Equal(1, defense.TotalKilled);

        // Kill Peter during Wave 2 -> must enter Restarting, then reset back to Wave 1 with 0 killed & full HP Peter!
        var peter = world.Find(AquariumDefense.PeterVipId)!;
        peter.Health.Damage(peter.Health.Max);
        defense.Update(1f / 60f, map, player, world);
        Assert.Equal(DefensePhase.Restarting, defense.Phase);

        for (var i = 0; i < 150; i++)
            defense.Update(1f / 60f, map, player, world);

        Assert.Equal(DefensePhase.Fighting, defense.Phase);
        Assert.Equal(1, defense.WaveNumber);
        Assert.Equal(0, defense.TotalKilled);
        Assert.True(defense.TakeRestartPlayerReset());
        Assert.Equal(AquariumDefense.PeterMaxHp, defense.PeterHp);
    }

    [Fact]
    public void ClearingAllWaves_TriggersVictoryAndCleansUpDynamicNpcs()
    {
        var (map, world, player) = SetupArena();
        var waves = new[]
        {
            new[] { new FishmanSpec("npc_fishman", "npc_pistol", 2, 40f, 2f, true) },
            new[]
            {
                new FishmanSpec("npc_fishman_b", "npc_pistol", 2, 40f, 2f, false),
                new FishmanSpec("npc_fishman", "npc_pistol", 2, 40f, 2f, true)
            }
        };
        var defense = new AquariumDefense(waves);
        defense.Start(map, world);

        for (var step = 0; step < 600 && defense.Active; step++)
        {
            defense.Update(1f / 60f, map, player, world);
            foreach (var enemy in world.OnMap(map.Id).Where(n => n.IsMissionEnemy && !n.IsDead))
                enemy.Health.Damage(10);
        }

        Assert.Equal(DefensePhase.Victory, defense.Phase);
        Assert.True(defense.TakeVictory());
        Assert.Equal(3, defense.TotalKilled);
        Assert.Equal(1f, defense.Progress01);
        Assert.Empty(world.OnMap(map.Id));
    }

    [Fact]
    public void PlayerRespawnCooldown_CountsDownWhileFightContinuesThenSignalsRespawn()
    {
        var (map, world, player) = SetupArena();
        var waves = new[]
        {
            new[] { new FishmanSpec("npc_fishman", "npc_pistol", 4, 48f, 0.4f, PreferPeter: false) }
        };
        var defense = new AquariumDefense(waves);
        defense.Start(map, world);

        player.Health.Damage(player.Health.Max);
        Assert.True(player.Health.IsDead);
        defense.StartPlayerRespawn();

        Assert.True(defense.IsPlayerRespawning);
        Assert.Contains("RESPAWNING IN 3", defense.ActiveNotice ?? "", StringComparison.OrdinalIgnoreCase);

        // Fight keeps running while player is downed, and player-focused fishmen shift onto Peter.
        var firedAtPeter = false;
        for (var i = 0; i < 120; i++)
        {
            var shots = defense.Update(1f / 60f, map, player, world);
            if (shots.Count > 0 && defense.PeterWorldCenter is { } pc &&
                MathF.Abs(shots[0].TargetX - pc.X) < 1f && MathF.Abs(shots[0].TargetY - pc.Y) < 1f)
            {
                firedAtPeter = true;
            }
        }

        Assert.True(firedAtPeter, "Enemies should pressure Peter while the player is waiting to respawn.");
        Assert.True(defense.IsPlayerRespawning);
        Assert.False(defense.TakePlayerRespawnReady());

        // Remaining ~1.1s finishes cooldown and signals respawn ready once.
        for (var i = 0; i < 75; i++)
            defense.Update(1f / 60f, map, player, world);

        Assert.False(defense.IsPlayerRespawning);
        Assert.True(defense.TakePlayerRespawnReady());
        Assert.False(defense.TakePlayerRespawnReady());
    }
}
