using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Looks;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Xunit;

namespace OpenSandbox2D.Tests;

public sealed class ArenaFlashlightTests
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

    private static (ArenaCatalog Catalog, IReadOnlyDictionary<string, Weapon> Weapons, LookCatalog Looks) LoadCatalogs()
    {
        var data = Path.Combine(RepoRoot(), "content", "data");
        return (
            ArenaCatalog.LoadFromDataDir(data),
            WeaponCatalog.LoadFromFile(Path.Combine(data, "weapons.json")),
            LookCatalog.LoadFromFile(Path.Combine(data, "player_looks.json")));
    }

    private static TileMap MakeTestMap(
        int width = 30,
        int height = 20,
        IEnumerable<(int X, int Y)>? walls = null,
        IReadOnlyList<WorldSolidBox>? solidBoxes = null)
    {
        var tiles = new int[width * height];
        var collision = new bool[width * height];
        Array.Fill(tiles, 3); // open floor
        if (walls is not null)
        {
            foreach (var (wx, wy) in walls)
            {
                if (wx >= 0 && wy >= 0 && wx < width && wy < height)
                {
                    tiles[wy * width + wx] = 43;
                    collision[wy * width + wx] = true;
                }
            }
        }
        return new TileMap("test_fl", width, height, 16, tiles, collision, spawnX: 4, spawnY: 10, solidBoxes: solidBoxes);
    }

    [Fact]
    public void FlashlightConfig_SetsFlagsHidesRadarAndPreservesOtherModes()
    {
        var flMode = new ArenaMatchConfig(Mode: ArenaModeKind.Flashlight, Lighting: ArenaLightingPreset.Day);
        Assert.True(flMode.IsFlashlight);
        Assert.False(flMode.IsTeamMode);
        Assert.False(flMode.ShowRadar);
        Assert.Equal("Flashlight", ArenaMatchConfig.ModeName(flMode.Mode));
        Assert.Equal("FLASHLIGHT", ArenaMatchConfig.ModeShort(flMode.Mode));

        var tdmFl = new ArenaMatchConfig(Mode: ArenaModeKind.TeamDeathmatch, Lighting: ArenaLightingPreset.Flashlight);
        Assert.True(tdmFl.IsFlashlight);
        Assert.True(tdmFl.IsTeamMode);
        Assert.False(tdmFl.ShowRadar);
        Assert.Equal("Flashlight", ArenaMatchConfig.LightingName(tdmFl.Lighting));

        var normalFfa = new ArenaMatchConfig(Mode: ArenaModeKind.FreeForAll, Lighting: ArenaLightingPreset.Night);
        Assert.False(normalFfa.IsFlashlight);
        Assert.True(normalFfa.ShowRadar);
    }

    [Fact]
    public void FlashlightMatch_ScoresToLimitAndSuppressesGunfireRadarPings()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var lobby = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(
                Mode: ArenaModeKind.Flashlight,
                MapId: "arena_killhouse",
                ScoreLimit: 5,
                BotCount: 2)
        };
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        lobby.JoinOrUpdate(0, "Hunter", defaults.Active);

        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 77);
        match.LocalViewerSimId = 0;
        match.InitializeFromLobby(lobby);
        for (int i = 0; i < 40; i++) match.Step(0.1f, null);
        Assert.Equal(ArenaMatchPhase.Playing, match.Phase);

        var player = match.FindPlayer(0)!;
        var bot = match.Combatants.First(c => c.IsBot);

        // Loud gunfire must not register on tactical radar in Flashlight mode.
        match.RecordShotForRadar(bot.Key, 200f, 200f, "rifle");
        Assert.Empty(match.Radar.Pings);

        for (int k = 0; k < 5; k++)
        {
            bot.Alive = true;
            bot.Health = 100;
            match.RecordKill(player.Key, bot.Key, "rifle");
        }

        Assert.Equal(ArenaMatchPhase.PostMatch, match.Phase);
        Assert.Equal(player.Key, match.WinningCombatantKey);
    }

    [Fact]
    public void FlashlightCone_RespectsAngleRangeWallsSolidPropsAndCloseSpill()
    {
        // Wall at tile (14, 10) -> x in [224, 240], y in [160, 176]
        // Solid prop box south at x in [120, 136], y in [220, 236]
        var boxes = new List<WorldSolidBox> { new(120f, 220f, 16f, 16f) };
        var map = MakeTestMap(walls: new[] { (14, 10) }, solidBoxes: boxes);
        var nav = new NavGrid(map);

        float ox = 128f;
        float oy = 168f;

        // Aiming East (0 rad):
        Assert.True(ArenaFlashlight.CanSee(nav, ox, oy, 0f, ox + 70f, oy));          // straight ahead in cone
        Assert.True(ArenaFlashlight.CanSee(nav, ox, oy, 0f, ox + 70f, oy + 20f));    // ~16 deg inside cone
        Assert.False(ArenaFlashlight.CanSee(nav, ox, oy, 0f, ox + 40f, oy + 80f));   // ~63 deg outside cone
        Assert.False(ArenaFlashlight.CanSee(nav, ox, oy, 0f, ox - 60f, oy));         // behind viewer
        Assert.False(ArenaFlashlight.CanSee(nav, ox, oy, 0f, ox + 260f, oy));        // beyond max range (220px)
        Assert.True(ArenaFlashlight.CanSee(nav, ox, oy, 0f, ox - 12f, oy));          // close-spill melee range

        // Blocked by wall tile (14, 10) at x = 224..240:
        Assert.False(ArenaFlashlight.CanSee(nav, ox, oy, 0f, 260f, oy));

        // Aiming South (PI/2): blocked by solid prop box at y = 220..236:
        Assert.True(ArenaFlashlight.CanSee(nav, ox, oy, MathF.PI * 0.5f, ox, 200f));
        Assert.False(ArenaFlashlight.CanSee(nav, ox, oy, MathF.PI * 0.5f, ox, 260f));

        // Angle wrap across +-PI when aiming West (MathF.PI):
        Assert.True(ArenaFlashlight.CanSee(nav, ox, oy, MathF.PI, ox - 80f, oy - 10f));
        Assert.True(ArenaFlashlight.CanSee(nav, ox, oy, MathF.PI, ox - 80f, oy + 10f));
        Assert.False(ArenaFlashlight.CanSee(nav, ox, oy, MathF.PI, ox + 80f, oy));
    }

    [Fact]
    public void RasterizeMasks_IlluminatesConeHidesDarkAndOccludesBehindWalls()
    {
        // Vertical wall pillar at x = 14 (224..240), rows 8..12 (128..208)
        var walls = Enumerable.Range(8, 5).Select(y => (14, y));
        var map = MakeTestMap(walls: walls);
        var nav = new NavGrid(map);

        const int W = 480, H = 270;
        var coneHits = new FlashlightRayHit[ArenaFlashlight.ConeRayCount];
        var spillHits = new FlashlightRayHit[ArenaFlashlight.SpillRayCount];
        var scratch = new List<WorldSolidBox>();
        var beam = new byte[W * H];
        var vis = new byte[W * H];

        float ox = 160f, oy = 168f;
        ArenaFlashlight.TraceFans(map, nav.IsBulletBlockedTile, ox, oy, 0f, coneHits, spillHits, scratch);
        ArenaFlashlight.RasterizeMasks(W, H, 0f, 0f, ox, oy, 0f, true, coneHits, spillHits, beam, vis);

        // Open pixel inside cone ahead of viewer (before the wall at x=224):
        int inCone = 168 * W + 200;
        Assert.True(beam[inCone] >= 200, $"Expected bright beam pixel, got {beam[inCone]}");
        Assert.Equal(255, vis[inCone]);

        // Pixel behind the solid wall (x=280, well behind x=240 wall):
        int behindWall = 168 * W + 280;
        Assert.Equal(0, beam[behindWall]);
        Assert.Equal(0, vis[behindWall]);

        // Pixel in the dark behind the viewer (x=60, y=168):
        int behindViewer = 168 * W + 60;
        Assert.Equal(0, beam[behindViewer]);
        Assert.Equal(0, vis[behindViewer]);

        // Pixel directly on the viewer's own body:
        int onSelf = 168 * W + 160;
        Assert.True(beam[onSelf] >= 120, $"Expected self-spill light on viewer, got {beam[onSelf]}");
        Assert.Equal(255, vis[onSelf]);

        // When beamActive is false (dead / post-match), entire viewport is dark and masked:
        ArenaFlashlight.RasterizeMasks(W, H, 0f, 0f, ox, oy, 0f, false, coneHits, spillHits, beam, vis);
        Assert.Equal(0, beam[inCone]);
        Assert.Equal(0, vis[inCone]);
        Assert.Equal(0, vis[onSelf]);
    }

    [Fact]
    public void FlashlightBotBrain_OnlyDetectsEnemiesInsideOwnFlashlightConeAndClearLos()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var mapPath = Path.Combine(RepoRoot(), "content", "maps", "arena_killhouse.json");
        var tileMap = MapLoader.LoadFromFile(mapPath);
        var combatCfg = CombatConfig.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "combat.json"));

        // Helper that runs 1 bot vs 1 stationary human player at specified positions & bot starting facing.
        int RunScenario(float botX, float botY, Facing botFacing, float playerX, float playerY, int steps, float dt = 0.05f)
        {
            var combat = new CombatSystem(combatCfg, weapons, (tx, ty) => tileMap.IsBlocked(tx, ty), seed: 11);
            combat.ArenaRules = new ArenaCombatRules { LocalTeam = 0 };

            var lobby = new ArenaLobbyState
            {
                Config = new ArenaMatchConfig(
                    Mode: ArenaModeKind.Flashlight,
                    MapId: "arena_killhouse",
                    BotCount: 1,
                    BotDifficulty: BotDifficulty.Veteran)
            };
            var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
            lobby.JoinOrUpdate(0, "Player", defaults.Active);

            var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 21);
            match.InitializeFromLobby(lobby, tileMap);
            for (int i = 0; i < 40; i++) match.Step(0.1f, tileMap);

            var pState = match.FindPlayer(0)!;
            pState.X = playerX;
            pState.Y = playerY;
            var player = new Player(0, playerX - Player.BodyWidth * 0.5f, playerY - Player.BodyHeight);

            var bState = match.Combatants.First(c => c.IsBot);
            bState.Loadout = bState.Loadout with { PrimaryWeaponId = "rifle", SecondaryWeaponId = "pistol" };
            bState.X = botX;
            bState.Y = botY;
            var botNpc = new Npc(bState.BotId!, bState.Name, bState.Name, tileMap.Id,
                (int)(botX / 16), (int)(botY / 16), 16, "", "olive", PanicKind.Fight,
                isBackground: false, maxHealth: 100, spriteId: "player")
            {
                IsDynamic = true,
                ArenaTeam = (int)bState.Team,
                Facing = botFacing,
                X = botX - Npc.BodyWidth * 0.5f,
                Y = botY - Npc.BodyHeight
            };
            // Lock patrol path straight ahead of botFacing so turning while patrolling doesn't immediately reverse it.
            int aheadTx = Math.Clamp((int)(botX / 16) + (botFacing == Facing.West ? -6 : 6), 2, tileMap.Width - 3);
            int aheadTy = (int)(botY / 16);
            botNpc.Path.Add((aheadTx, aheadTy));
            botNpc.PathIndex = 0;

            var npcs = new List<Npc> { botNpc };
            var brain = new ArenaBotBrain(seed: 31);

            int shots = 0;
            for (int i = 0; i < steps; i++)
            {
                brain.StepAll(dt, tileMap, match, catalog.Bots, weapons, npcs, combat);
                combat.Step(dt, tileMap, npcs, player);
                shots += combat.Events.Count(e => e.Kind == CombatEventKind.Shot);
                combat.ClearEvents();
            }
            return shots;
        }

        // Open corridor in Killhouse atrium around y = 21*16 = 336 (tiles 16..24 are open clear floor).
        float atriumY = 21.5f * 16f;
        float botAtX = 18.5f * 16f;
        float playerEastX = 23.0f * 16f; // 72 px east of bot

        // 1) Bot facing WEST (away from player 72px to its east) cannot see or shoot the player.
        int shotsFacingAway = RunScenario(botAtX, atriumY, Facing.West, playerEastX, atriumY, steps: 10);
        Assert.Equal(0, shotsFacingAway);

        // 2) Bot facing EAST (directly toward player 72px to its east) DOES see and shoot the player.
        int shotsFacingToward = RunScenario(botAtX, atriumY, Facing.East, playerEastX, atriumY, steps: 20);
        Assert.True(shotsFacingToward > 0, "Expected bot facing an enemy inside its flashlight cone to open fire.");

        // 3) Bot facing EAST toward a player separated by the concrete partition wall at tx=14 (x=224..240), ty=18:
        int shotsThroughWall = RunScenario(12.5f * 16f, 18.5f * 16f, Facing.East, 16.5f * 16f, 18.5f * 16f, steps: 20);
        Assert.Equal(0, shotsThroughWall);
    }
}
