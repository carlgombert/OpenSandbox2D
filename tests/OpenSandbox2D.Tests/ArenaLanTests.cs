using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Looks;
using OpenSandbox2D.Net;
using OpenSandbox2D.World;
using Xunit;

namespace OpenSandbox2D.Tests;

/// <summary>Arena over LAN: id spaces, who deals each hit, and what a guest's copy of the match does.</summary>
public sealed class ArenaLanTests
{
    // ------------------------------------------------------------------ id spaces

    [Fact]
    public void NetIds_MapWorldOwnersToArenaIds_OnHostAndGuest()
    {
        // Host (arena id 0): its own body is world 0, guest 2 is world 102.
        Assert.Equal(0, ArenaNetIds.FromWorld(0, localArenaId: 0));
        Assert.Equal(2, ArenaNetIds.FromWorld(NetProtocol.SimIdFor(2), localArenaId: 0));
        Assert.Equal(-1, ArenaNetIds.FromWorld(-1, localArenaId: 0));

        // Guest 1: its own body is world 0 but arena id 1; the host (net 0) is world 100.
        Assert.Equal(1, ArenaNetIds.FromWorld(0, localArenaId: 1));
        Assert.Equal(0, ArenaNetIds.FromWorld(NetProtocol.SimIdFor(0), localArenaId: 1));
        Assert.Equal("p:0", ArenaNetIds.KeyFromWorld(NetProtocol.SimIdFor(0), localArenaId: 1));
        Assert.Equal("", ArenaNetIds.KeyFromWorld(-1, localArenaId: 1));

        Assert.Equal(0, ArenaNetIds.ToWorld(1, localArenaId: 1));
        Assert.Equal(NetProtocol.SimIdFor(0), ArenaNetIds.ToWorld(0, localArenaId: 1));
        Assert.Equal(-1, ArenaNetIds.ToWorld(-1, localArenaId: 1));
    }

    [Fact]
    public void ArenaBotIds_AreRecognised_SoTheyNeverBecomeTownNpcs()
    {
        Assert.True(ArenaMatchState.IsArenaBotId("arena_bot_3"));
        Assert.True(ArenaMatchState.IsArenaBotId("ARENA_BOT_10"));
        Assert.False(ArenaMatchState.IsArenaBotId("militia_1"));
        Assert.False(ArenaMatchState.IsArenaBotId(null));
    }

    // ------------------------------------------------------------------ who deals a hit

    [Fact]
    public void Host_ReplayedGuestBullet_IsShownOnLocalPlayer_ButNotDealt()
    {
        var map = Map(20, 8);
        var sys = System(map);
        sys.ArenaRules = new ArenaCombatRules { DeferRemoteHitsOnLocalPlayer = true };
        var player = new Player(0, 8 * 16 + 2, 3 * 16 + 2);

        sys.FireRemote(NetProtocol.SimIdFor(1), 2 * 16, player.Y + Player.BodyHeight, 1f, 0f, "gun", map);
        Step(sys, map, Array.Empty<Npc>(), player);

        Assert.Equal(player.Health.Max, player.Health.Current);
        var hit = Assert.Single(sys.Events, e => e.Kind == CombatEventKind.PlayerHit);
        Assert.True(hit.Deferred);
        Assert.True(hit.Damage > 0);   // what the guest's report will apply
        Assert.Equal(0f, sys.PlayerInvulnerable);   // no i-frames that would shield the player from real hits
    }

    [Fact]
    public void Host_BotBullet_IsStillDealtToLocalPlayer()
    {
        var map = Map(20, 8);
        var sys = System(map);
        sys.ArenaRules = new ArenaCombatRules { DeferRemoteHitsOnLocalPlayer = true };
        var player = new Player(0, 8 * 16 + 2, 3 * 16 + 2);
        var bot = new Npc("arena_bot_1", "B", "B", "m", 2, 3, 16, "", "fog");

        sys.FireNpc(bot, player.X + Player.BodyWidth / 2f, player.Y + Player.BodyHeight, map, "gun");
        Step(sys, map, new[] { bot }, player);

        Assert.True(player.Health.Current < player.Health.Max);
        Assert.DoesNotContain(sys.Events, e => e.Deferred);
    }

    [Fact]
    public void Guest_EveryHitOnLocalPlayer_IsDeferredToTheHost()
    {
        var map = Map(20, 8);
        var sys = System(map);
        sys.AppliesNpcDamage = false;
        sys.ArenaRules = new ArenaCombatRules { DeferRemoteHitsOnLocalPlayer = true, DeferAllHitsOnLocalPlayer = true };
        var player = new Player(0, 8 * 16 + 2, 3 * 16 + 2);
        var bot = new Npc("arena_bot_1", "B", "B", "m", 2, 3, 16, "", "fog");

        sys.FireNpc(bot, player.X + Player.BodyWidth / 2f, player.Y + Player.BodyHeight, map, "gun");
        Step(sys, map, new[] { bot }, player);

        Assert.Equal(player.Health.Max, player.Health.Current);
        Assert.Contains(sys.Events, e => e.Kind == CombatEventKind.PlayerHit && e.Deferred);
    }

    [Fact]
    public void RemoteBodyHit_UsesHitZones_AndHeadshotsOnly()
    {
        var map = Map(20, 8);
        var sys = System(map);
        sys.ArenaRules = new ArenaCombatRules { HeadshotsOnly = true };
        var player = new Player(0, 2 * 16 + 2, 6 * 16 + 2);
        var footX = 10 * 16f;
        var footY = 3 * 16f + 12f;
        sys.RemoteBodies.Add(new RemoteBody(NetProtocol.SimIdFor(2), footX, footY));

        // A level shot at bullet height lands in the torso: no damage when only headshots count.
        sys.FireRemote(0, 2 * 16, footY, 1f, 0f, "gun", map);
        for (var i = 0; i < 30; i++)
        {
            sys.RemoteBodies.Clear();
            sys.RemoteBodies.Add(new RemoteBody(NetProtocol.SimIdFor(2), footX, footY));
            sys.Step(1 / 60f, map, Array.Empty<Npc>(), player);
        }

        var hit = Assert.Single(sys.Events, e => e.Kind == CombatEventKind.RemotePlayerHit);
        Assert.NotEqual(HitZone.Head, hit.HitZone);
        Assert.Equal(0, hit.Damage);
        Assert.Equal(NetProtocol.SimIdFor(2), hit.TileId);
        Assert.True(hit.FromPlayer);
    }

    [Fact]
    public void ShowExplosion_RaisesOnlyAFlash()
    {
        var map = Map(20, 8);
        var sys = System(map);
        var player = new Player(0, 4 * 16, 3 * 16);

        sys.ShowExplosion(player.X, player.Y + Player.BodyHeight, 54f, "mortar");
        Step(sys, map, Array.Empty<Npc>(), player);

        Assert.Equal(player.Health.Max, player.Health.Current);
        var e = Assert.Single(sys.Events);
        Assert.Equal(CombatEventKind.Explosion, e.Kind);
        Assert.True(e.Remote);
    }

    // ------------------------------------------------------------------ match state

    [Fact]
    public void DepartedPlayer_NeverRespawns_AndLeavesTheManhuntHeadCount()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        var lobby = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(Mode: ArenaModeKind.FreeForAll, MapId: "arena_killhouse", BotCount: 1)
        };
        lobby.JoinOrUpdate(0, "Host", defaults.Active);
        lobby.JoinOrUpdate(1, "Player 2", defaults.Active);
        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 3) { LocalViewerSimId = 0 };
        match.InitializeFromLobby(lobby);
        for (int i = 0; i < 35; i++) match.Step(0.1f, null);

        Assert.True(match.MarkDeparted("p:1"));
        Assert.False(match.MarkDeparted("p:1"));               // once
        Assert.False(match.MarkDeparted("b:arena_bot_1"));     // bots never "leave"
        for (int i = 0; i < 60; i++) match.Step(0.1f, null);

        var gone = match.FindPlayer(1)!;
        Assert.False(gone.Alive);
        Assert.True(gone.Departed);
    }

    [Fact]
    public void DepartedHunted_DoesNotKeepAManhuntRoundAlive()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        var lobby = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(Mode: ArenaModeKind.Manhunt, MapId: "arena_killhouse", BotCount: 0, ManhuntHunterKey: "p:0")
        };
        lobby.JoinOrUpdate(0, "Host", defaults.Active);
        lobby.JoinOrUpdate(1, "Player 2", defaults.Active);
        lobby.JoinOrUpdate(2, "Player 3", defaults.Active);
        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 4) { LocalViewerSimId = 0 };
        match.InitializeFromLobby(lobby);
        for (int i = 0; i < 35; i++) match.Step(0.1f, null);

        match.MarkDeparted("p:2");
        Assert.Equal(1, match.TotalHuntedCount);
        match.RecordKill("p:0", "p:1", "combat_knife");

        Assert.Equal(1, match.BravoScore);   // Piggy took the round: nobody left to hunt
    }

    [Fact]
    public void GuestRemoteKill_ShowsTheKill_ButNeverScoresOrEndsTheMatch()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        var cfg = new ArenaMatchConfig(Mode: ArenaModeKind.TeamDeathmatch, MapId: "arena_killhouse", ScoreLimit: 1, BotCount: 1);
        var lobby = new ArenaLobbyState { Config = cfg };
        lobby.JoinOrUpdate(0, "Host", defaults.Active);
        lobby.JoinOrUpdate(1, "Player 2", defaults.Active);
        var guestView = new ArenaMatchState(cfg, catalog, weapons, looks, seed: 5) { LocalViewerSimId = 1 };
        guestView.InitializeFromLobby(lobby);
        guestView.ApplyGuestRoundState(ArenaMatchPhase.Playing, 0f, 300f, 1, "");
        var killer = guestView.FindPlayer(1)!;
        var victim = guestView.Combatants.First(c => c.Team != killer.Team);

        guestView.ApplyRemoteKill(killer.Key, victim.Key, "pistol", headshot: true, directImpact: false);

        Assert.False(victim.Alive);
        Assert.Equal(0, guestView.AlphaScore + guestView.BravoScore);   // the host's snapshot carries scores
        Assert.Equal(0, killer.Kills);
        Assert.Equal(ArenaMatchPhase.Playing, guestView.Phase);
        Assert.Single(guestView.KillFeed);
        Assert.Equal(killer.Key, victim.LastKillerKey);
    }

    [Fact]
    public void GuestRemoteStreak_RunsEvenWhenThisCopyNeverSawItReady()
    {
        var (catalog, weapons, looks) = LoadCatalogs();
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        var cfg = new ArenaMatchConfig(Mode: ArenaModeKind.FreeForAll, MapId: "arena_killhouse", BotCount: 1);
        var lobby = new ArenaLobbyState { Config = cfg };
        lobby.JoinOrUpdate(0, "Host", defaults.Active);
        var guestView = new ArenaMatchState(cfg, catalog, weapons, looks, seed: 6);
        guestView.InitializeFromLobby(lobby);

        guestView.ApplyRemoteStreak("b:arena_bot_1", ArenaStreakKind.MortarStrike, 100f, 120f);
        guestView.ApplyRemoteStreak("p:0", ArenaStreakKind.UavRecon, 0f, 0f);

        Assert.Single(guestView.Streaks.ActiveMortars);
        Assert.Single(guestView.Streaks.ActiveUavs);
    }

    [Fact]
    public void StreakFlags_PackAndUnpack()
    {
        var c = new ArenaCombatant("p:1", 1, null, "P2", ArenaTeam.Alpha, new LoadoutDef("l", "L", "rifle", "pistol", "none"))
        {
            UavReady = true,
            MortarReady = true
        };
        Assert.Equal(5, c.StreakFlags);
        c.StreakFlags = 2;
        Assert.False(c.UavReady);
        Assert.True(c.FlakReady);
        Assert.False(c.MortarReady);
    }

    // ------------------------------------------------------------------ wire

    [Fact]
    public void Codec_RoundTrips_NewArenaFields()
    {
        var snap = new ArenaMatchSnapshotMessage(2, 0f, 99f, 3, 4, "",
            new List<ArenaScoreRowNet> { new("p:1", 2, 1, 0, 1, 2, 0, true, 80, 20, CurrentStreak: 2, StreakFlags: 5) });
        var row = Assert.Single(Assert.IsType<ArenaMatchSnapshotMessage>(NetCodec.Decode(NetCodec.Encode(snap))).Rows);
        Assert.Equal(2, row.CurrentStreak);
        Assert.Equal(5, row.StreakFlags);

        Assert.Equal(new ArenaMortarImpactMessage(12.5f, 30f, 54f),
            NetCodec.Decode(NetCodec.Encode(new ArenaMortarImpactMessage(12.5f, 30f, 54f))));
        Assert.Equal(new ArenaStreakCallMessage(-1, 3, 1f, 2f, "b:arena_bot_2"),
            NetCodec.Decode(NetCodec.Encode(new ArenaStreakCallMessage(-1, 3, 1f, 2f, "b:arena_bot_2"))));
        Assert.Equal(new NpcHitMessage(1, "arena_bot_1", 40, 10f, 1f, 0f, "rifle", Headshot: true),
            NetCodec.Decode(NetCodec.Encode(new NpcHitMessage(1, "arena_bot_1", 40, 10f, 1f, 0f, "rifle", Headshot: true))));
    }

    // ------------------------------------------------------------------ helpers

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

    private static CombatSystem System(TileMap map) =>
        new(new CombatConfig(), new Dictionary<string, Weapon>
        {
            ["gun"] = new() { Id = "gun", ProjectileSpeed = 900, Range = 400, Damage = 2, SpreadMin = 0f }
        }, map.IsBlocked);

    private static void Step(CombatSystem sys, TileMap map, IReadOnlyList<Npc> npcs, Player player)
    {
        for (var i = 0; i < 30; i++)
            sys.Step(1 / 60f, map, npcs, player);
    }

    private static TileMap Map(int w, int h)
    {
        var tiles = new int[w * h];
        Array.Fill(tiles, 1);
        return new TileMap("m", w, h, 16, tiles, new bool[w * h], 1, 1);
    }
}
