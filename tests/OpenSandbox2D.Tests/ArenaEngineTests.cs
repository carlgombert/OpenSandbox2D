using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Looks;
using OpenSandbox2D.World;
using Xunit;

namespace OpenSandbox2D.Tests;

public sealed class ArenaEngineTests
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
    public void ShippedArenaData_AllMapsLadderAndBotsAreValid()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        Assert.Equal(4, catalog.Maps.Count);   // three arenas and the Battle Royale map
        Assert.Equal(18, catalog.GunGameLadder.Count);
        Assert.Equal("combat_knife", catalog.GunGameLadder[^1]);
        Assert.Equal("ballistic_knife", catalog.GunGameLadder[^2]);
        Assert.Equal("crossbow", catalog.GunGameLadder[^3]);
        Assert.Equal("rpg", catalog.GunGameLadder[^4]);

        foreach (var wid in catalog.GunGameLadder)
            Assert.True(weapons.ContainsKey(wid), $"Gun Game weapon missing: {wid}");

        foreach (var map in catalog.Maps)
        {
            var path = Path.Combine(RepoRoot(), "content", "maps", map.Id + ".json");
            Assert.True(File.Exists(path), $"Missing map file {path}");
            var tileMap = MapLoader.LoadFromFile(path);
            foreach (var sp in map.AlphaSpawns.Concat(map.BravoSpawns).Concat(map.FfaSpawns).Concat(map.Waypoints))
                Assert.False(tileMap.IsBlocked(sp.X, sp.Y), $"{map.Id} point ({sp.X},{sp.Y}) is solid!");
        }

        foreach (var outfit in catalog.Bots.Outfits)
            Assert.Contains(looks.Options(LookSlot.Outfit), o => o.Id == outfit);
        foreach (var hat in catalog.Bots.Headgear)
            Assert.Contains(looks.Options(LookSlot.Headgear), o => o.Id == hat);
    }

    [Fact]
    public void TdmMatch_ScoresTeamsTriggersWinAndCalculatesPrizePurse()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var lobby = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(
                Mode: ArenaModeKind.TeamDeathmatch,
                MapId: "arena_pitch",
                ScoreLimit: 10,
                BotCount: 3,
                BotDifficulty: BotDifficulty.Hardened)
        };
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        lobby.JoinOrUpdate(0, "Host", defaults.Active);
        lobby.SetTeam(0, ArenaTeam.Alpha);

        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 42);
        match.LocalViewerSimId = 0;
        match.InitializeFromLobby(lobby);

        // Advance past warmup
        for (int i = 0; i < 40; i++) match.Step(0.1f, null);
        Assert.Equal(ArenaMatchPhase.Playing, match.Phase);

        var host = match.FindPlayer(0)!;
        var enemy = match.Combatants.First(c => c.Team == ArenaTeam.Bravo);

        for (int k = 0; k < 10; k++)
        {
            enemy.Alive = true;
            enemy.Health = 100;
            match.RecordKill(host.Key, enemy.Key, "burst_rifle", headshot: k % 2 == 0);
        }

        Assert.Equal(ArenaMatchPhase.PostMatch, match.Phase);
        Assert.Equal(ArenaTeam.Alpha, match.WinningTeam);
        Assert.Equal(10, match.AlphaScore);
        Assert.True(match.LocalPayout.Total > 200);
        Assert.NotEmpty(match.PostMatchAwards);
        Assert.Contains(match.PostMatchAwards, a => a.Title == "MVP" && a.WinnerName == "Host");
    }

    [Fact]
    public void GunGame_AdvancesTiersDemotesOnKnifeAndWinsAtFinalTier()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var lobby = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(Mode: ArenaModeKind.GunGame, MapId: "arena_killhouse", BotCount: 2)
        };
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        lobby.JoinOrUpdate(0, "Player1", defaults.Active);

        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 5);
        match.LocalViewerSimId = 0;
        match.InitializeFromLobby(lobby);
        for (int i = 0; i < 40; i++) match.Step(0.1f, null);

        var p1 = match.FindPlayer(0)!;
        var bot = match.Combatants.First(c => c.IsBot);

        // Advance p1 through tier 0 (pistol) -> tier 1 (pb_pistol)
        Assert.Equal("pistol", match.ActiveWeaponIdFor(p1));
        match.RecordKill(p1.Key, bot.Key, "pistol");
        Assert.Equal(1, p1.GunGameTier);
        Assert.Equal("pb_pistol", match.ActiveWeaponIdFor(p1));

        // Bot humiliates p1 with a combat knife -> demotes p1 back to tier 0!
        p1.Alive = true;
        match.RecordKill(bot.Key, p1.Key, "combat_knife");
        Assert.Equal(0, p1.GunGameTier);

        // Jump p1 to final tier (17 = combat_knife) and score the winning kill
        p1.Alive = true;
        p1.GunGameTier = catalog.GunGameLadder.Count - 1;
        Assert.Equal("combat_knife", match.ActiveWeaponIdFor(p1));
        bot.Alive = true;
        match.RecordKill(p1.Key, bot.Key, "combat_knife");
        Assert.Equal(ArenaMatchPhase.PostMatch, match.Phase);
        Assert.Equal(p1.Key, match.WinningCombatantKey);
    }

    [Fact]
    public void TacticalRadar_PingsLoudGunsHidesSuppressedAndRespectsGhostOnUav()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var radar = new ArenaRadar();

        Assert.True(radar.RecordShot("b:1", 100f, 100f, weapons["rifle"]));
        Assert.False(radar.RecordShot("b:2", 120f, 120f, weapons["as_val"]));
        Assert.False(radar.RecordShot("b:3", 130f, 130f, weapons["pb_pistol"]));
        Assert.False(radar.RecordShot("b:4", 140f, 140f, weapons["crossbow"]));
        Assert.False(radar.RecordShot("b:5", 150f, 150f, weapons["combat_knife"]));
        Assert.Single(radar.Pings);

        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        var ghostLoadout = defaults.Active with { PerkId = ArenaPerks.Ghost };
        var normalLoadout = defaults.Active with { PerkId = ArenaPerks.Lightweight };

        var viewer = new ArenaCombatant("p:0", 0, null, "You", ArenaTeam.Alpha, normalLoadout) { X = 50, Y = 50 };
        var ghostEnemy = new ArenaCombatant("b:g", -1, "g", "GhostBot", ArenaTeam.Bravo, ghostLoadout) { X = 200, Y = 200 };
        var normalEnemy = new ArenaCombatant("b:n", -1, "n", "NormalBot", ArenaTeam.Bravo, normalLoadout) { X = 240, Y = 220 };

        radar.Clear();
        radar.Step(0.1f, uavActiveForViewer: true, viewer.Key, viewer.Team, isTeamMode: true,
            new[] { viewer, ghostEnemy, normalEnemy });

        Assert.Single(radar.Pings);
        Assert.Equal("b:n", radar.Pings[0].ShooterKey);
        Assert.True(radar.Pings[0].FromUav);
    }

    [Fact]
    public void Killstreaks_UnlockAt3_5_7AndExecuteUavFlakAndMortar()
    {
        var (_, weapons, looks) = LoadCatalogs();
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        var c = new ArenaCombatant("p:0", 0, null, "Ace", ArenaTeam.Alpha, defaults.Active);
        var streaks = new ArenaStreakSystem(seed: 9);

        c.CurrentStreak = 3;
        Assert.Equal(ArenaStreakKind.UavRecon, streaks.OnKillEarned(c, enabled: true));
        Assert.True(c.UavReady);

        c.CurrentStreak = 5;
        Assert.Equal(ArenaStreakKind.HeavyFlakVest, streaks.OnKillEarned(c, enabled: true));
        Assert.True(c.FlakReady);

        c.CurrentStreak = 7;
        Assert.Equal(ArenaStreakKind.MortarStrike, streaks.OnKillEarned(c, enabled: true));
        Assert.True(c.MortarReady);

        // Highest ready activates Mortar first
        Assert.Equal(ArenaStreakKind.MortarStrike, streaks.ActivateHighestReady(c, 300f, 200f));
        Assert.Single(streaks.ActiveMortars);

        // Next activates Flak Vest (+60 armor)
        Assert.Equal(ArenaStreakKind.HeavyFlakVest, streaks.ActivateHighestReady(c, 0f, 0f));
        Assert.Equal(60, c.ArmorHp);

        // Next activates UAV
        Assert.Equal(ArenaStreakKind.UavRecon, streaks.ActivateHighestReady(c, 0f, 0f));
        Assert.True(streaks.HasUavFor(c.Key, c.Team, isTeamMode: true));

        // Step mortar through 1.2s warning + 4 shells
        int totalShells = 0;
        for (int i = 0; i < 40; i++)
            totalShells += streaks.Step(0.1f).Count;
        Assert.Equal(4, totalShells);
    }

    [Fact]
    public void BotBrain_MovesAndFiresInActiveMatch()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var mapPath = Path.Combine(RepoRoot(), "content", "maps", "arena_killhouse.json");
        var tileMap = MapLoader.LoadFromFile(mapPath);
        var combatCfg = CombatConfig.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "combat.json"));
        var combat = new CombatSystem(combatCfg, weapons, (tx, ty) => tileMap.IsBlocked(tx, ty), seed: 11);

        var lobby = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(Mode: ArenaModeKind.FreeForAll, MapId: "arena_killhouse", BotCount: 2, BotDifficulty: BotDifficulty.Veteran)
        };
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        lobby.JoinOrUpdate(0, "Player", defaults.Active);

        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 12);
        match.InitializeFromLobby(lobby, tileMap);
        for (int i = 0; i < 40; i++) match.Step(0.1f, tileMap);

        // Put two bots in open middle corridor facing each other
        var botStates = match.Combatants.Where(c => c.IsBot).ToList();
        var npcs = new List<Npc>();
        for (int i = 0; i < botStates.Count; i++)
        {
            var b = botStates[i];
            // Killhouse atrium, west of the centre container: open floor in clear sight
            float bx = (16 + i * 6) * 16f;
            float by = 21 * 16f;
            b.X = bx;
            b.Y = by;
            var npc = new Npc(b.BotId!, b.Name, b.Name, tileMap.Id, 16 + i * 6, 21, 16, "", "olive", PanicKind.Fight, isBackground: false, maxHealth: 100, spriteId: "player")
            {
                IsDynamic = true,
                ArenaTeam = (int)b.Team,
                X = bx - Npc.BodyWidth * 0.5f,
                Y = by - Npc.BodyHeight
            };
            npcs.Add(npc);
        }

        var brain = new ArenaBotBrain(seed: 19);
        var player = new Player(0, 40f, 40f);
        combat.ArenaRules = new ArenaCombatRules { LocalTeam = 0 };

        int shotsFired = 0;
        for (int i = 0; i < 20; i++)
        {
            brain.StepAll(0.1f, tileMap, match, catalog.Bots, weapons, npcs, combat);
            combat.Step(0.1f, tileMap, npcs, player);
            shotsFired += combat.Events.Count(e => e.Kind == CombatEventKind.Shot || e.Kind == CombatEventKind.MeleeSlash);
            combat.ClearEvents();
        }

        Assert.True(shotsFired > 0, "Expected Arena bots in clear LOS to fire at each other.");
    }

    [Fact]
    public void AllShippedProps_HaveValidNonNegativeHitboxesInsideSpriteBounds()
    {
        var propsDir = Path.Combine(RepoRoot(), "content", "props");
        foreach (var file in Directory.EnumerateFiles(propsDir, "*.prop.json", SearchOption.AllDirectories))
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
            var root = doc.RootElement;
            if (!root.TryGetProperty("hitbox", out var hb) || hb.ValueKind != System.Text.Json.JsonValueKind.Object)
                continue;
            int w = root.GetProperty("width").GetInt32();
            int h = root.GetProperty("height").GetInt32();
            int hx = hb.GetProperty("x").GetInt32();
            int hy = hb.GetProperty("y").GetInt32();
            int hw = hb.GetProperty("w").GetInt32();
            int hh = hb.GetProperty("h").GetInt32();
            Assert.True(hx >= 0 && hy >= 0, $"{Path.GetFileName(file)} has negative hitbox ({hx},{hy})");
            Assert.True(hx + hw <= w + 2 && hy + hh <= h + 2, $"{Path.GetFileName(file)} hitbox exceeds sprite bounds {w}x{h}");
        }
    }
}
