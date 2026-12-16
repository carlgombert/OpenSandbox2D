using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Looks;
using OpenSandbox2D.Net;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Xunit;

namespace OpenSandbox2D.Tests;

public sealed class ArenaManhuntTests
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

    [Fact]
    public void ManhuntConfig_EnforcesBestOf3NoRadarNoStreaksAndBlackoutDarkness()
    {
        var (catalog, _, _) = LoadCatalogs();
        var raw = new ArenaMatchConfig(
            Mode: ArenaModeKind.Manhunt,
            MapId: "arena_killhouse",
            ScoreLimit: 50,
            TimeLimitSeconds: 120,
            BotCount: 4,
            Lighting: ArenaLightingPreset.Flashlight,
            KillstreaksEnabled: true);
        var cfg = raw.Sanitize(catalog.Maps);

        Assert.True(cfg.IsManhunt);
        Assert.False(cfg.IsFlashlight);
        Assert.True(cfg.HasTeams);
        Assert.False(cfg.IsTeamMode);
        Assert.True(cfg.UsesBlackoutDarkness);
        Assert.False(cfg.ShowRadar);
        Assert.False(cfg.AllowsKillstreaks);
        Assert.Equal(ArenaMatchConfig.ManhuntRoundsToWin, cfg.ScoreLimit);
        Assert.Equal(120, cfg.TimeLimitSeconds);
        Assert.Equal("Manhunt", ArenaMatchConfig.ModeName(cfg.Mode));
        Assert.Equal("MANHUNT", ArenaMatchConfig.ModeShort(cfg.Mode));
    }

    [Fact]
    public void ManhuntRoleAssignment_SelectsSinglePiggyWithButcherSpriteKnifeAndHuntedPistols()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);

        void AssertManhuntInvariants(ArenaMatchState match, string? expectedHunterKey = null, bool expectBotHunter = false)
        {
            var hunters = match.Combatants.Where(c => c.IsManhuntHunter).ToList();
            var hunted = match.Combatants.Where(c => !c.IsManhuntHunter).ToList();

            Assert.Single(hunters);
            Assert.True(hunted.Count >= 1);

            var piggy = hunters[0];
            Assert.Equal(ArenaMatchState.ManhuntHunterName, piggy.Name);
            Assert.Equal(ArenaMatchState.ManhuntHunterSpriteId, piggy.SpriteOverride);
            Assert.Equal(ArenaTeam.Bravo, piggy.Team);
            Assert.Equal(ArenaMatchState.ManhuntHunterWeaponId, match.ActiveWeaponIdFor(piggy));
            Assert.Equal(0, piggy.ArmorHp);
            Assert.Equal(ArenaMatchState.ManhuntHunterMaxHealth(hunted.Count), piggy.MaxHealth);
            Assert.Equal(piggy.Key, match.HunterKey);

            if (expectedHunterKey is not null)
                Assert.Equal(expectedHunterKey, piggy.Key);
            if (expectBotHunter)
                Assert.True(piggy.IsBot);

            foreach (var h in hunted)
            {
                Assert.Equal(ArenaTeam.Alpha, h.Team);
                Assert.Null(h.SpriteOverride);
                Assert.Equal(ArenaMatchState.ManhuntHuntedWeaponId, match.ActiveWeaponIdFor(h));
                Assert.Equal(0, h.ArmorHp);
                Assert.False(match.CanDamage(h, hunted[0]) && !ReferenceEquals(h, hunted[0]));
                Assert.True(match.CanDamage(h, piggy));
                Assert.True(match.CanDamage(piggy, h));
            }
        }

        // 1) Selected human player as Piggy
        var lobbyHuman = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(Mode: ArenaModeKind.Manhunt, MapId: "arena_killhouse", BotCount: 3, ManhuntHunterKey: "p:0")
        };
        lobbyHuman.JoinOrUpdate(0, "Player", defaults.Active);
        var matchHuman = new ArenaMatchState(lobbyHuman.Config, catalog, weapons, looks, seed: 10);
        matchHuman.LocalViewerSimId = 0;
        matchHuman.InitializeFromLobby(lobbyHuman);
        AssertManhuntInvariants(matchHuman, expectedHunterKey: "p:0");
        Assert.True(matchHuman.IsLocalViewerHunter);

        // 2) Selected AI Bot as Piggy
        var lobbyBot = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(Mode: ArenaModeKind.Manhunt, MapId: "arena_killhouse", BotCount: 3, ManhuntHunterKey: "bot")
        };
        lobbyBot.JoinOrUpdate(0, "Player", defaults.Active);
        var matchBot = new ArenaMatchState(lobbyBot.Config, catalog, weapons, looks, seed: 11);
        matchBot.LocalViewerSimId = 0;
        matchBot.InitializeFromLobby(lobbyBot);
        AssertManhuntInvariants(matchBot, expectBotHunter: true);
        Assert.False(matchBot.IsLocalViewerHunter);

        // 3) Random selection across multiple seeds still guarantees exactly 1 Piggy
        for (int seed = 1; seed <= 8; seed++)
        {
            var lobbyRand = new ArenaLobbyState
            {
                Config = new ArenaMatchConfig(Mode: ArenaModeKind.Manhunt, MapId: "arena_killhouse", BotCount: 3, ManhuntHunterKey: "")
            };
            lobbyRand.JoinOrUpdate(0, "Player", defaults.Active);
            var matchRand = new ArenaMatchState(lobbyRand.Config, catalog, weapons, looks, seed: seed);
            matchRand.InitializeFromLobby(lobbyRand);
            AssertManhuntInvariants(matchRand);
        }
    }

    [Fact]
    public void ManhuntBestOf3_PiggyWinsRoundByEliminatingAllHuntedAndWinsMatch2To0()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        var lobby = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(Mode: ArenaModeKind.Manhunt, MapId: "arena_killhouse", BotCount: 2, ManhuntHunterKey: "p:0")
        };
        lobby.JoinOrUpdate(0, "Player", defaults.Active);

        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 42);
        match.LocalViewerSimId = 0;
        match.InitializeFromLobby(lobby);
        for (int i = 0; i < 35; i++) match.Step(0.1f, null);
        Assert.Equal(ArenaMatchPhase.Playing, match.Phase);
        Assert.Equal(1, match.RoundNumber);

        var piggy = match.Hunter!;
        var hunted = match.Combatants.Where(c => !c.IsManhuntHunter).ToList();
        Assert.Equal(2, hunted.Count);

        // Round 1: kill first Hunted — round stays active and dead Hunted does NOT respawn mid-round.
        match.RecordKill(piggy.Key, hunted[0].Key, "combat_knife");
        Assert.Equal(ArenaMatchPhase.Playing, match.Phase);
        Assert.Equal(1, match.AliveHuntedCount);
        for (int i = 0; i < 40; i++) match.Step(0.1f, null);
        Assert.False(hunted[0].Alive);

        // Kill last Hunted — Piggy wins Round 1 (BravoScore = 1) -> RoundEnd intermission.
        match.ClearEvents();
        match.RecordKill(piggy.Key, hunted[1].Key, "combat_knife");
        Assert.Equal(1, match.BravoScore);
        Assert.Equal(0, match.AlphaScore);
        Assert.Equal(ArenaMatchPhase.RoundEnd, match.Phase);
        Assert.Contains(match.Events, e => e.Kind == ArenaMatchEventKind.RoundEnded);

        // Advance past RoundEnd intermission -> Round 2 Warmup with everyone revived -> Playing.
        match.ClearEvents();
        for (int i = 0; i < 40; i++) match.Step(0.1f, null);
        Assert.Equal(2, match.RoundNumber);
        Assert.Equal(ArenaMatchPhase.Warmup, match.Phase);
        Assert.All(match.Combatants, c => Assert.True(c.Alive));
        Assert.Contains(match.Events, e => e.Kind == ArenaMatchEventKind.RoundStarted);

        for (int i = 0; i < 35; i++) match.Step(0.1f, null);
        Assert.Equal(ArenaMatchPhase.Playing, match.Phase);

        // Round 2: Piggy eliminates both Hunted again -> 2-0 match win (Best of 3).
        match.RecordKill(piggy.Key, hunted[0].Key, "combat_knife");
        match.RecordKill(piggy.Key, hunted[1].Key, "combat_knife");
        Assert.Equal(2, match.BravoScore);
        Assert.Equal(ArenaMatchPhase.PostMatch, match.Phase);
        Assert.Equal(ArenaTeam.Bravo, match.WinningTeam);
        Assert.Equal(piggy.Key, match.WinningCombatantKey);
        Assert.Contains("PIGGY WINS", match.WinnerHeadline);
    }

    [Fact]
    public void ManhuntBestOf3_HuntedWinOnPiggyDeathAndTimerExpiryInDecider()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        var lobby = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(
                Mode: ArenaModeKind.Manhunt,
                MapId: "arena_killhouse",
                TimeLimitSeconds: 60,
                BotCount: 2,
                ManhuntHunterKey: "bot")
        };
        lobby.JoinOrUpdate(0, "Player", defaults.Active);

        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 55);
        match.LocalViewerSimId = 0;
        match.InitializeFromLobby(lobby);
        for (int i = 0; i < 35; i++) match.Step(0.1f, null);

        var piggy = match.Hunter!;
        var hunted = match.Combatants.Where(c => !c.IsManhuntHunter).ToList();

        // Round 1: Hunted kill Piggy -> Hunted win Round 1 (1-0).
        match.RecordKill(hunted[0].Key, piggy.Key, "pistol");
        Assert.Equal(1, match.AlphaScore);
        Assert.Equal(0, match.BravoScore);
        Assert.Equal(ArenaMatchPhase.RoundEnd, match.Phase);

        // Advance to Round 2 Playing
        for (int i = 0; i < 75; i++) match.Step(0.1f, null);
        Assert.Equal(2, match.RoundNumber);
        Assert.Equal(ArenaMatchPhase.Playing, match.Phase);

        // Round 2: Piggy kills all Hunted -> 1-1 tie -> Round 3 decider!
        foreach (var h in hunted)
            match.RecordKill(piggy.Key, h.Key, "combat_knife");
        Assert.Equal(1, match.AlphaScore);
        Assert.Equal(1, match.BravoScore);
        Assert.Equal(ArenaMatchPhase.RoundEnd, match.Phase);

        // Advance to Round 3 Playing
        for (int i = 0; i < 75; i++) match.Step(0.1f, null);
        Assert.Equal(3, match.RoundNumber);
        Assert.Equal(ArenaMatchPhase.Playing, match.Phase);

        // Round 3: Timer runs out with at least 1 Hunted alive -> Hunted win Best of 3 (2-1)!
        for (int i = 0; i < 650; i++)
        {
            match.Step(0.1f, null);
            if (match.Phase == ArenaMatchPhase.PostMatch)
                break;
        }
        Assert.Equal(2, match.AlphaScore);
        Assert.Equal(1, match.BravoScore);
        Assert.Equal(ArenaMatchPhase.PostMatch, match.Phase);
        Assert.Equal(ArenaTeam.Alpha, match.WinningTeam);
        Assert.Contains("HUNTED WIN", match.WinnerHeadline);
    }

    [Fact]
    public void ManhuntBotBrain_HuntedUsesFlashlightCone_PiggyHasFullDarkVisionAndKnifeStalks()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var mapPath = Path.Combine(RepoRoot(), "content", "maps", "arena_killhouse.json");
        var tileMap = MapLoader.LoadFromFile(mapPath);
        var combatCfg = CombatConfig.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "combat.json"));
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);

        float atriumY = 21.5f * 16f;
        float botAtX = 18.5f * 16f;
        float playerEastX = 22.5f * 16f; // 64 px east

        // --- A) Hunted bot facing AWAY from Piggy (player) must NOT see or shoot Piggy ---
        int RunHuntedBotScenario(Facing botFacing, int steps)
        {
            var combat = new CombatSystem(combatCfg, weapons, (tx, ty) => tileMap.IsBlocked(tx, ty), seed: 11);
            var lobby = new ArenaLobbyState
            {
                Config = new ArenaMatchConfig(
                    Mode: ArenaModeKind.Manhunt,
                    MapId: "arena_killhouse",
                    BotCount: 1,
                    BotDifficulty: BotDifficulty.Veteran,
                    ManhuntHunterKey: "p:0")
            };
            lobby.JoinOrUpdate(0, "Player", defaults.Active);
            var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 21);
            match.InitializeFromLobby(lobby, tileMap);
            for (int i = 0; i < 40; i++) match.Step(0.1f, tileMap);

            var pState = match.FindPlayer(0)!; // Piggy
            pState.X = playerEastX;
            pState.Y = atriumY;
            combat.ArenaRules = new ArenaCombatRules { LocalTeam = (int)pState.Team };
            var player = new Player(0, playerEastX - Player.BodyWidth * 0.5f, atriumY - Player.BodyHeight);

            var bState = match.Combatants.First(c => c.IsBot); // Hunted
            bState.X = botAtX;
            bState.Y = atriumY;
            var botNpc = new Npc(bState.BotId!, bState.Name, bState.Name, tileMap.Id,
                (int)(botAtX / 16), (int)(atriumY / 16), 16, "", "sky", PanicKind.Fight,
                isBackground: false, maxHealth: bState.MaxHealth, spriteId: "player")
            {
                IsDynamic = true,
                ArenaTeam = (int)bState.Team,
                Facing = botFacing,
                X = botAtX - Npc.BodyWidth * 0.5f,
                Y = atriumY - Npc.BodyHeight
            };
            int aheadTx = Math.Clamp((int)(botAtX / 16) + (botFacing == Facing.West ? -6 : 6), 2, tileMap.Width - 3);
            botNpc.Path.Add((aheadTx, (int)(atriumY / 16)));
            botNpc.PathIndex = 0;

            var npcs = new List<Npc> { botNpc };
            var brain = new ArenaBotBrain(seed: 31);
            int shots = 0;
            for (int i = 0; i < steps; i++)
            {
                brain.StepAll(0.05f, tileMap, match, catalog.Bots, weapons, npcs, combat);
                combat.Step(0.05f, tileMap, npcs, player);
                shots += combat.Events.Count(e => e.Kind == CombatEventKind.Shot && e.WeaponId == "pistol");
                combat.ClearEvents();
            }
            return shots;
        }

        Assert.Equal(0, RunHuntedBotScenario(Facing.West, steps: 10));
        Assert.True(RunHuntedBotScenario(Facing.East, steps: 20) > 0,
            "Hunted bot facing Piggy inside its flashlight cone must open fire with pistol.");

        // --- B) Piggy bot facing AWAY from a Hunted behind him MUST still detect, rush, and knife them ---
        {
            var combat = new CombatSystem(combatCfg, weapons, (tx, ty) => tileMap.IsBlocked(tx, ty), seed: 12);
            var lobby = new ArenaLobbyState
            {
                Config = new ArenaMatchConfig(
                    Mode: ArenaModeKind.Manhunt,
                    MapId: "arena_killhouse",
                    BotCount: 1,
                    BotDifficulty: BotDifficulty.Hardened,
                    ManhuntHunterKey: "bot")
            };
            lobby.JoinOrUpdate(0, "Player", defaults.Active);
            var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 22);
            match.InitializeFromLobby(lobby, tileMap);
            for (int i = 0; i < 40; i++) match.Step(0.1f, tileMap);

            var pState = match.FindPlayer(0)!; // Hunted
            pState.X = playerEastX;
            pState.Y = atriumY;
            combat.ArenaRules = new ArenaCombatRules { LocalTeam = (int)pState.Team };
            var player = new Player(0, playerEastX - Player.BodyWidth * 0.5f, atriumY - Player.BodyHeight);

            var piggyState = match.Hunter!;
            Assert.True(piggyState.IsBot);
            piggyState.X = botAtX;
            piggyState.Y = atriumY;
            var piggyNpc = new Npc(piggyState.BotId!, piggyState.Name, piggyState.Name, tileMap.Id,
                (int)(botAtX / 16), (int)(atriumY / 16), 16, "", "coral", PanicKind.Fight,
                isBackground: false, maxHealth: piggyState.MaxHealth, spriteId: "piggy")
            {
                IsDynamic = true,
                ArenaTeam = (int)piggyState.Team,
                Facing = Facing.West, // Facing AWAY from Hunted 64px to the East!
                X = botAtX - Npc.BodyWidth * 0.5f,
                Y = atriumY - Npc.BodyHeight
            };

            var npcs = new List<Npc> { piggyNpc };
            var brain = new ArenaBotBrain(seed: 33);
            int slashes = 0;
            for (int i = 0; i < 35; i++)
            {
                brain.StepAll(0.05f, tileMap, match, catalog.Bots, weapons, npcs, combat);
                combat.Step(0.05f, tileMap, npcs, player);
                slashes += combat.Events.Count(e => e.Kind == CombatEventKind.MeleeSlash && e.WeaponId == "combat_knife");
                combat.ClearEvents();
            }

            Assert.True(piggyState.X > botAtX + 20f, "Piggy bot should have turned around and rushed toward Hunted in the dark.");
            Assert.True(slashes > 0, "Piggy bot should slash Hunted with combat_knife after closing distance.");
        }
    }

    [Fact]
    public void ManhuntLanCodec_RoundTripsHunterKeyAndRoundState()
    {
        var lobbyMsg = new ArenaLobbySnapshotMessage(
            (byte)ArenaModeKind.Manhunt, "arena_killhouse", 2, 120, 4,
            (byte)BotDifficulty.Hardened, (byte)ArenaLightingPreset.Flashlight, 0, 0,
            new List<ArenaLobbyMemberNet>
            {
                new(0, "Player", (byte)ArenaTeam.Alpha, true, "Assault", "rifle", "pistol", "flak", "", "")
            },
            ManhuntHunterKey: "p:0");
        var lobbyDec = Assert.IsType<ArenaLobbySnapshotMessage>(NetCodec.Decode(NetCodec.Encode(lobbyMsg)));
        Assert.Equal((byte)ArenaModeKind.Manhunt, lobbyDec.Mode);
        Assert.Equal("p:0", lobbyDec.ManhuntHunterKey);

        var startMsg = new ArenaMatchStartMessage(
            (byte)ArenaModeKind.Manhunt, "arena_killhouse", 2, 120, 3,
            (byte)BotDifficulty.Regular, (byte)ArenaLightingPreset.Flashlight, 0, 0, 99,
            new List<ArenaCombatantNet>
            {
                new("p:0", 0, "", "Piggy", (byte)ArenaTeam.Bravo, "combat_knife", "combat_knife", "flak", "", "", 100f, 120f)
            },
            ManhuntHunterKey: "p:0");
        var startDec = Assert.IsType<ArenaMatchStartMessage>(NetCodec.Decode(NetCodec.Encode(startMsg)));
        Assert.Equal("p:0", startDec.ManhuntHunterKey);

        var snapMsg = new ArenaMatchSnapshotMessage(
            (byte)ArenaMatchPhase.RoundEnd, 2.4f, 84.5f, 1, 1, "",
            new List<ArenaScoreRowNet>(),
            RoundNumber: 2,
            RoundHeadline: "PIGGY CLAIMS THE ROUND!");
        var snapDec = Assert.IsType<ArenaMatchSnapshotMessage>(NetCodec.Decode(NetCodec.Encode(snapMsg)));
        Assert.Equal((byte)ArenaMatchPhase.RoundEnd, snapDec.Phase);
        Assert.Equal(2, snapDec.RoundNumber);
        Assert.Equal("PIGGY CLAIMS THE ROUND!", snapDec.RoundHeadline);
    }

    [Fact]
    public void ManhuntHunterLightHelpers_CombineHuntedBeamAndPreyHalo()
    {
        var tiles = new int[30 * 20];
        var collision = new bool[30 * 20];
        Array.Fill(tiles, 3);
        var map = new TileMap("mh_light", 30, 20, 16, tiles, collision, 4, 10);
        var nav = new NavGrid(map);

        const int W = 480, H = 270;
        var coneHits = new FlashlightRayHit[96];
        var scratch = new List<WorldSolidBox>();
        var beams = new byte[W * H];
        var halos = new byte[W * H];

        float hx = 140f, hy = 135f;
        ArenaFlashlight.TraceConeOnly(map, nav.IsBulletBlockedTile, hx, hy, 0f, coneHits, scratch);
        ArenaFlashlight.AddConeLightMax(W, H, 0f, 0f, hx, hy, 0f, coneHits, beams, intensityScale: 0.86f);
        ArenaFlashlight.AddSoftHaloMax(W, H, 0f, 0f, hx, hy - 5f, radius: 26f, peakIntensity: 0.90f, halos);

        // Ahead of Hunted in their beam is lit in beams buffer; far behind is dark.
        Assert.True(beams[135 * W + 200] >= 160);
        Assert.Equal(0, beams[135 * W + 40]);
        // Hunted body center is highlighted in halos buffer; far away is 0.
        Assert.True(halos[130 * W + 140] >= 180);
        Assert.Equal(0, halos[130 * W + 260]);
    }
}
