using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class LanTests
{
    private static readonly NetLook Look = new("crop", "black", "jacket", "fair");

    // ------------------------------------------------------------------ codec

    [Fact]
    public void Codec_RoundTrips_SimpleMessages()
    {
        NetMessage[] messages =
        {
            new HelloMessage(NetProtocol.Version, Look),
            new RejectMessage("That game is full."),
            new PlayerJoinedMessage(2, Look),
            new PlayerLeftMessage(3),
            new PlayerStateMessage(1, "town_center", 12.5f, -3f, 2, 3, true, true, "rifle", 40f, 50f, 4, "baker_dusya"),
            new PlayerStateMessage(2, "town_center", 1f, 2f, 0, 0x2e, true, false, "", 0f, 0f, 0, "", Severed: 0x14),
            new ShotMessage(1, "town_center", 10f, 20f, 0.6f, -0.8f, "shotgun"),
            new NpcHitMessage(2, "bg_courtyard_a", 2, 50f, 1f, 0f, "pistol"),
            new NpcShotMessage("guard_a", 100f, 200f, "npc_pistol"),
            new ClockMessage(3, 14.25f),
            new WantedMessage(2, 1, "Disturbing the peace", true, 0.4f, 12f, 30f, 1, 0.5f, 0.2f, true, 75, true,
                "town_center", 300f, 120f),
            new PoliceEventMessage(9, 3, "town_center", 1f, 2f, 0, "police_militsioner_4", "Wanted"),
            new PoliceRequestMessage(1, PoliceRequestKind.Surrender),
            new DoorUsedMessage(2, "town_center", 10, 11, "interior_bar", 5, 6),
            new SessionRulesMessage(false),
            new SessionRulesMessage(true),
            new PlayerLookMessage(1, new NetLook("short", "brown", "mil_woodland", "olive", "helmet_steel")),
            new ArenaLobbyActionMessage(2, ArenaLobbyActionKind.Join, 1, "P2", "Burst Ops", "burst_rifle", "stechkin", "lightweight", "mil_spetsnaz", "helmet_tactical"),
            new ArenaPvpHitMessage(1, 2, 34, "as_val", true, false),
            new ArenaKillNoticeMessage("p:0", "b:arena_bot_1", "crossbow", true, true),
            new ArenaRespawnNoticeMessage(2, 128.5f, 240.25f, 100, 40, 7),
            new ArenaStreakCallMessage(0, 7, 320f, 180f),
            new ArenaMatchReturnMessage()
        };

        foreach (var m in messages)
            Assert.Equal(m, NetCodec.Decode(NetCodec.Encode(m)));
    }

    [Fact]
    public void Codec_RoundTrips_ArenaLobbyAndMatchLists()
    {
        var lobby = new ArenaLobbySnapshotMessage(
            Mode: 2, MapId: "arena_killhouse", ScoreLimit: 18, TimeLimitSeconds: 300,
            BotCount: 6, BotDifficulty: 2, Lighting: 2, WeaponRule: 0, Flags: 5,
            Members: new[]
            {
                new ArenaLobbyMemberNet(0, "Host", 1, true, "Assault", "rifle", "pistol", "sleight_of_hand", "mil_woodland", "helmet_steel"),
                new ArenaLobbyMemberNet(1, "P2", 2, false, "Ghost Recon", "as_val", "pb_pistol", "ghost", "mil_urban", "balaclava")
            });
        var lobbyBack = Assert.IsType<ArenaLobbySnapshotMessage>(NetCodec.Decode(NetCodec.Encode(lobby)));
        Assert.Equal(lobby.MapId, lobbyBack.MapId);
        Assert.Equal(lobby.Members, lobbyBack.Members);

        var start = new ArenaMatchStartMessage(
            Mode: 0, MapId: "arena_pitch", ScoreLimit: 25, TimeLimitSeconds: 300,
            BotCount: 4, BotDifficulty: 1, Lighting: 2, WeaponRule: 0, Flags: 4, Seed: 123,
            Combatants: new[]
            {
                new ArenaCombatantNet("p:0", 0, "", "Host", 1, "rifle", "pistol", "sleight_of_hand", "mil_woodland", "helmet_steel", 96f, 144f),
                new ArenaCombatantNet("b:arena_bot_1", -1, "arena_bot_1", "Volk", 2, "burst_rifle", "rpg", "ballistic_plate", "mil_vdv", "beret_vdv", 544f, 144f)
            });
        var startBack = Assert.IsType<ArenaMatchStartMessage>(NetCodec.Decode(NetCodec.Encode(start)));
        Assert.Equal(start.Seed, startBack.Seed);
        Assert.Equal(start.Combatants, startBack.Combatants);

        var snap = new ArenaMatchSnapshotMessage(
            Phase: 1, PhaseTimer: 0f, TimeRemaining: 214.5f, AlphaScore: 12, BravoScore: 9, WinnerHeadline: "",
            Rows: new[]
            {
                new ArenaScoreRowNet("p:0", 8, 2, 1, 3, 5, 0, true, 100, 40),
                new ArenaScoreRowNet("b:arena_bot_1", 4, 5, 0, 1, 2, 0, false, 0, 0)
            });
        var snapBack = Assert.IsType<ArenaMatchSnapshotMessage>(NetCodec.Decode(NetCodec.Encode(snap)));
        Assert.Equal(snap.AlphaScore, snapBack.AlphaScore);
        Assert.Equal(snap.Rows, snapBack.Rows);
    }

    [Fact]
    public void Codec_RoundTrips_Welcome_WithLists()
    {
        var welcome = new WelcomeMessage(2, 4, 9.5f, "town_center", 40, 14,
            new[] { "bg_a", "bg_b" }, new[] { new RosterEntry(0, Look), new RosterEntry(1, Look with { Skin = "olive" }) },
            PoliceEnabled: false);

        var back = Assert.IsType<WelcomeMessage>(NetCodec.Decode(NetCodec.Encode(welcome)));

        Assert.Equal(welcome.NetId, back.NetId);
        Assert.Equal(welcome.Day, back.Day);
        Assert.Equal(welcome.Hour, back.Hour);
        Assert.Equal(welcome.MapId, back.MapId);
        Assert.Equal((40, 14), (back.SpawnTileX, back.SpawnTileY));
        Assert.Equal(welcome.DeadNpcs, back.DeadNpcs);
        Assert.Equal(welcome.Roster, back.Roster);
        Assert.False(back.PoliceEnabled);
    }

    [Fact]
    public void Codec_RoundTrips_NpcSnapshot()
    {
        var snap = new NpcSnapshotMessage(new[]
        {
            new NpcState("a", "town_center", 1f, 2f, 1, 2, true, false, 3),
            new NpcState("b", "interior_bar", 5f, 6f, 0, 0, false, true, 0),
            new NpcState("police_x_1", "town_center", 7f, 8f, 2, 1, true, true, 4,
                new NpcSpawn("Militsioner", "npc_police", "navy", 4, true, "npc_pistol"), Siren: true),
            new NpcState("c", "interior_nina", 30f, 61f, 0, 0, false, false, 2, InBed: true),
            new NpcState("d", "town_center", 9f, 9f, 1, 0x0e, true, false, 40, Severed: 0x18)
        });

        var back = Assert.IsType<NpcSnapshotMessage>(NetCodec.Decode(NetCodec.Encode(snap)));

        Assert.Equal(snap.Npcs, back.Npcs);
    }

    [Fact]
    public void Codec_RejectsGarbage()
    {
        Assert.Throws<InvalidDataException>(() => NetCodec.Decode(new byte[] { 250 }));
        Assert.Throws<InvalidDataException>(() => NetCodec.Decode(new byte[] { 6, 1, 0 }));   // cut short
        var ok = NetCodec.Encode(new PlayerLeftMessage(1));
        Assert.Throws<InvalidDataException>(() => NetCodec.Decode(ok.Append((byte)0).ToArray()));
    }

    // ------------------------------------------------------------------ framing

    [Fact]
    public void FrameBuffer_ReassemblesSplitAndJoinedFrames()
    {
        var a = FrameBuffer.Wrap(new byte[] { 1, 2, 3 });
        var b = FrameBuffer.Wrap(new byte[] { 9 });
        var stream = a.Concat(b).ToArray();
        var buf = new FrameBuffer();

        var frames = new List<byte[]>();
        foreach (var x in stream)
            frames.AddRange(buf.Push(new[] { x }));   // worst case: one byte at a time

        Assert.Equal(2, frames.Count);
        Assert.Equal(new byte[] { 1, 2, 3 }, frames[0]);
        Assert.Equal(new byte[] { 9 }, frames[1]);
        Assert.Equal(2, new FrameBuffer().Push(stream).Count);   // and both in one read
    }

    [Fact]
    public void FrameBuffer_RejectsOversizedLength()
    {
        var buf = new FrameBuffer(maxFrame: 16);
        Assert.Throws<InvalidDataException>(() => buf.Push(FrameBuffer.Wrap(new byte[17])));
    }

    // ------------------------------------------------------------------ discovery

    [Fact]
    public void Beacon_RoundTrips_AndIgnoresOtherTraffic()
    {
        var beacon = new LanBeacon(NetProtocol.Version, 47611, 2, 4, 3, 14.5f, PoliceEnabled: false);
        Assert.True(LanBeacon.TryParse(beacon.Encode(), out var back));
        Assert.Equal(beacon, back);
        Assert.False(back.PoliceEnabled);

        var beaconOn = new LanBeacon(NetProtocol.Version, 47611, 1, 4, 1, 8.0f, PoliceEnabled: true);
        Assert.True(LanBeacon.TryParse(beaconOn.Encode(), out var backOn));
        Assert.True(backOn.PoliceEnabled);

        Assert.False(LanBeacon.TryParse("M-SEARCH * HTTP/1.1"u8, out _));
        Assert.False(LanBeacon.TryParse("KAFKA-LAN|1|99999|1|4|1|8.00|1"u8, out _));
        Assert.False(LanBeacon.TryParse("KAFKA-LAN|4|47611|1|4|1|8.00|x"u8, out _));
    }

    // ------------------------------------------------------------------ replication helpers

    [Fact]
    public void Health_Set_ClampsToRange()
    {
        var hp = new Health(3);
        hp.Set(10);
        Assert.Equal(3, hp.Current);
        hp.Set(-2);
        Assert.True(hp.IsDead);
        hp.Set(2);
        Assert.Equal(2, hp.Current);
    }

    [Fact]
    public void NpcSync_AppliesSnapshot_AndGlidesTowardIt()
    {
        var npc = new Npc("a", "A", "A", "town_center", 5, 5, 16, "", "fog", maxHealth: 3);
        var sync = new NpcSync();
        var startX = npc.X;

        sync.Apply(new NpcSnapshotMessage(new[]
        {
            new NpcState("a", "town_center", startX + 10f, npc.Y, 1, 2, true, true, 1)
        }), new FakeRoster(npc));

        Assert.Equal(startX, npc.X);        // small move: glide, don't jump
        Assert.Equal(1, npc.Health.Current);
        Assert.True(npc.Alerted);
        for (var i = 0; i < 60; i++)
            sync.Update(new[] { npc }, 1 / 60f);
        Assert.Equal(startX + 10f, npc.X, 0.5f);

        sync.Apply(new NpcSnapshotMessage(new[]
        {
            new NpcState("a", "interior_bar", 3f, 4f, 0, 0, false, false, 0)
        }), new FakeRoster(npc));
        Assert.Equal("interior_bar", npc.MapId);   // a new map snaps
        Assert.Equal(3f, npc.X);
        Assert.True(npc.IsDead);
    }

    [Fact]
    public void NpcSync_SnapsIntoAndOutOfBed_InsteadOfGliding()
    {
        var npc = new Npc("a", "A", "A", "interior_nina", 5, 5, 16, "", "fog", maxHealth: 3);
        var sync = new NpcSync();
        var bedX = npc.X - 20f;
        var bedY = npc.Y - 4f;

        sync.Apply(new NpcSnapshotMessage(new[]
        {
            new NpcState("a", "interior_nina", bedX, bedY, 0, 0, false, false, 3, InBed: true)
        }), new FakeRoster(npc));
        Assert.True(npc.InBed);
        Assert.Equal(bedX, npc.X);          // short distance, but getting into bed jumps

        sync.Apply(new NpcSnapshotMessage(new[]
        {
            new NpcState("a", "interior_nina", bedX + 20f, bedY + 4f, 0, 0, false, false, 3)
        }), new FakeRoster(npc));
        Assert.False(npc.InBed);
        Assert.Equal(bedX + 20f, npc.X);
    }

    [Fact]
    public void NpcSync_CreatesHostSpawnedOfficers_AndRemovesThemWhenGone()
    {
        var roster = new FakeRoster();
        var sync = new NpcSync();
        var officer = new NpcState("police_x_1", "town_center", 40f, 50f, 0, 0, false, true, 4,
            new NpcSpawn("Militsioner", "npc_police", "navy", 4, true, "npc_pistol"));

        sync.Apply(new NpcSnapshotMessage(new[] { officer }), roster);

        var npc = Assert.Single(roster.Dynamic);
        Assert.True(npc.IsPolice);
        Assert.True(npc.IsDynamic);
        Assert.Equal(PanicKind.Fight, npc.Panic);
        Assert.Equal("npc_pistol", npc.CombatConfig?.WeaponId);
        Assert.Equal((40f, 50f), (npc.X, npc.Y));

        sync.Apply(new NpcSnapshotMessage(Array.Empty<NpcState>()), roster);
        Assert.Empty(roster.Dynamic);
    }

    [Fact]
    public void NpcSync_Sirens_FollowTheHostFlag_AndFlash()
    {
        var roster = new FakeRoster();
        var sync = new NpcSync();
        var spawn = new NpcSpawn("Militsioner", "npc_police", "navy", 4, true, "npc_pistol");

        sync.Apply(new NpcSnapshotMessage(new[] { new NpcState("p1", "m", 0, 0, 0, 0, false, true, 4, spawn, Siren: true) }), roster);
        Assert.True(sync.Sirens.TryGetValue("p1", out var before));
        sync.Update(roster.Dynamic, 0.1f);
        Assert.NotEqual(before, sync.Sirens["p1"]);   // the lights animate on the guest

        sync.Apply(new NpcSnapshotMessage(new[] { new NpcState("p1", "m", 0, 0, 0, 0, false, true, 4, spawn) }), roster);
        Assert.False(sync.Sirens.ContainsKey("p1"));  // standing down: lights off
    }

    [Fact]
    public void NpcSync_Capture_DescribesOnlyDynamicNpcs()
    {
        var regular = new Npc("a", "A", "A", "m", 1, 1, 16, "", "fog");
        var officer = new Npc("p", "", "Militsioner", "m", 2, 2, 16, "", "navy", PanicKind.Fight, maxHealth: 4,
            spriteId: "npc_police", combatConfig: new NpcAi.CombatProfile { WeaponId = "npc_pistol" })
        {
            IsPolice = true,
            IsDynamic = true
        };

        var snap = NpcSync.Capture(new[] { regular, officer }, n => n.IsPolice);

        Assert.Null(snap.Npcs[0].Spawn);
        Assert.False(snap.Npcs[0].Siren);
        Assert.True(snap.Npcs[1].Siren);
        Assert.Equal(new NpcSpawn("Militsioner", "npc_police", "navy", 4, true, "npc_pistol"), snap.Npcs[1].Spawn);
    }

    [Fact]
    public void RemotePlayer_SnapsOnMapChange_GlidesOtherwise()
    {
        var rp = new RemotePlayer(1, Look);
        Assert.Equal(101, rp.SimId);
        rp.Apply(State("town_center", 100f, 100f));
        Assert.Equal(100f, rp.X);

        rp.Apply(State("town_center", 110f, 100f));
        Assert.Equal(100f, rp.X);
        rp.Update(1f);
        Assert.Equal(110f, rp.X, 0.1f);

        rp.Apply(State("interior_bar", 5f, 5f));
        Assert.Equal(5f, rp.X);
    }

    // ------------------------------------------------------------------ combat authority

    [Fact]
    public void RemoteBullet_HitsLocalPlayer()
    {
        var map = Map(20, 8);
        var sys = System(map);
        var player = new Player(0, 8 * 16 + 2, 3 * 16 + 2);
        var footY = player.Y + Player.BodyHeight;

        sys.FireRemote(NetProtocol.SimIdFor(1), 2 * 16, footY, 1f, 0f, "gun", map);
        Step(sys, map, Array.Empty<Npc>(), player);

        Assert.True(player.Health.Current < player.Health.Max);
        Assert.Contains(sys.Events, e => e.Kind == CombatEventKind.Shot && e.Remote && !e.FromPlayer);
    }

    [Fact]
    public void OwnBullet_NeverHitsOwnPlayer()
    {
        var map = Map(20, 8);
        var sys = System(map);
        var player = new Player(0, 8 * 16 + 2, 3 * 16 + 2);

        // Fired "by player 0" from behind the player, straight through them.
        sys.FireRemote(0, 2 * 16, player.Y + Player.BodyHeight, 1f, 0f, "gun", map);
        Step(sys, map, Array.Empty<Npc>(), player);

        Assert.Equal(player.Health.Max, player.Health.Current);
    }

    [Fact]
    public void Guest_LocalBullet_ReportsNpcHit_WithoutDealingDamage()
    {
        var map = Map(20, 8);
        var sys = System(map);
        sys.AppliesNpcDamage = false;
        var npc = new Npc("t", "T", "T", "m", 8, 3, 16, "", "fog", maxHealth: 1);
        var player = new Player(0, 2 * 16 + 2, 3 * 16 + 2);

        sys.FireRemote(0, player.X + 6, npc.Y + Npc.BodyHeight, 1f, 0f, "gun", map);
        Step(sys, map, new[] { npc }, player);

        Assert.False(npc.IsDead);
        var hit = Assert.Single(sys.Events, e => e.Kind == CombatEventKind.NpcHit);
        Assert.True(hit.FromPlayer);
        Assert.Equal(2, hit.Damage);   // the amount the host is asked to apply
    }

    [Fact]
    public void ReplayedRemoteBullet_NeverDamagesNpc()
    {
        var map = Map(20, 8);
        var sys = System(map);   // a host: it owns NPC health, but not this bullet
        var npc = new Npc("t", "T", "T", "m", 8, 3, 16, "", "fog", maxHealth: 1);
        var player = new Player(0, 2 * 16 + 2, 6 * 16 + 2);

        sys.FireRemote(NetProtocol.SimIdFor(2), 2 * 16, npc.Y + Npc.BodyHeight, 1f, 0f, "gun", map);
        Step(sys, map, new[] { npc }, player);

        Assert.False(npc.IsDead);
        var hit = Assert.Single(sys.Events, e => e.Kind == CombatEventKind.NpcHit);
        Assert.True(hit.Remote);
        Assert.Equal(0, hit.Damage);
    }

    [Fact]
    public void Host_ApplyNpcHit_DealsDamage_AndBlamesTheGuest()
    {
        var map = Map(20, 8);
        var sys = System(map);
        var npc = new Npc("t", "T", "T", "m", 8, 3, 16, "", "fog", maxHealth: 1);

        sys.ApplyNpcHit(npc, 2, 50f, 1f, 0f, "gun", NetProtocol.SimIdFor(1));

        Assert.True(npc.IsDead);
        var e = Assert.Single(sys.Events);
        Assert.Equal(CombatEventKind.NpcKilled, e.Kind);
        Assert.Equal(101, e.OwnerPlayerId);
        Assert.False(e.FromPlayer);
    }

    [Fact]
    public void LocalBullet_StopsOnRemoteAvatar()
    {
        var map = Map(20, 8);
        var sys = System(map);
        var player = new Player(0, 2 * 16 + 2, 3 * 16 + 2);
        var footY = player.Y + Player.BodyHeight;
        sys.RemoteBodies.Add(new RemoteBody(NetProtocol.SimIdFor(1), 8 * 16 + 8, footY));

        sys.FireRemote(0, player.X + 6, footY, 1f, 0f, "gun", map);
        Step(sys, map, Array.Empty<Npc>(), player);

        var hit = Assert.Single(sys.Events, e => e.Kind == CombatEventKind.RemotePlayerHit);
        Assert.True(hit.FromPlayer);
        Assert.Empty(sys.Projectiles);
    }

    // ------------------------------------------------------------------ sockets (loopback)

    [Fact]
    public void HostAndGuest_ShakeHands_OverLoopback()
    {
        using var host = NetHost.Start(port: 0);
        using var client = new NetClient("127.0.0.1", host.Port, Look);

        GuestJoined? joined = null;
        Until(() =>
        {
            client.Poll();
            joined ??= host.Poll().OfType<GuestJoined>().FirstOrDefault();
            return joined is not null;
        });

        Assert.Equal(1, joined!.NetId);
        Assert.Equal(Look, joined.Look);
        Assert.Equal(2, host.PlayerCount);

        host.Send(1, new ClockMessage(2, 9f));
        NetMessage? got = null;
        Until(() => (got = client.Poll().FirstOrDefault()) is not null);
        Assert.Equal(new ClockMessage(2, 9f), got);

        client.Send(new ShotMessage(1, "m", 1, 2, 1, 0, "gun"));
        GuestMessage? msg = null;
        Until(() => (msg = host.Poll().OfType<GuestMessage>().FirstOrDefault()) is not null);
        Assert.Equal(1, msg!.NetId);
        Assert.IsType<ShotMessage>(msg.Message);

        client.Dispose();
        Until(() => host.Poll().OfType<GuestLeft>().Any());
        Assert.Equal(1, host.PlayerCount);
    }

    private sealed class FakeRoster : INpcRoster
    {
        private readonly List<Npc> _npcs;

        public FakeRoster(params Npc[] npcs) => _npcs = npcs.ToList();

        public Npc? Find(string id) => _npcs.FirstOrDefault(n => n.Id == id);
        public IEnumerable<Npc> Dynamic => _npcs.Where(n => n.IsDynamic).ToList();
        public void AddDynamic(Npc npc) => _npcs.Add(npc);
        public void RemoveDynamic(string id) => _npcs.RemoveAll(n => n.Id == id);
    }

    private static void Until(Func<bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!done())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("LAN loopback test timed out");
            Thread.Sleep(10);
        }
    }

    private static PlayerStateMessage State(string map, float x, float y) =>
        new(1, map, x, y, 0, 0, false, false, "", 0, 0, 5, "");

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
