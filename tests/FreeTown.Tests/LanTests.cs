using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.Net;
using FreeTown.World;

namespace FreeTown.Tests;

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
            new ShotMessage(1, "town_center", 10f, 20f, 0.6f, -0.8f, "shotgun"),
            new NpcHitMessage(2, "bg_courtyard_a", 2, 50f, 1f, 0f, "pistol"),
            new NpcShotMessage("guard_a", 100f, 200f, "npc_pistol"),
            new ClockMessage(3, 14.25f)
        };

        foreach (var m in messages)
            Assert.Equal(m, NetCodec.Decode(NetCodec.Encode(m)));
    }

    [Fact]
    public void Codec_RoundTrips_Welcome_WithLists()
    {
        var welcome = new WelcomeMessage(2, 4, 9.5f, "town_center", 40, 14,
            new[] { "bg_a", "bg_b" }, new[] { new RosterEntry(0, Look), new RosterEntry(1, Look with { Skin = "olive" }) });

        var back = Assert.IsType<WelcomeMessage>(NetCodec.Decode(NetCodec.Encode(welcome)));

        Assert.Equal(welcome.NetId, back.NetId);
        Assert.Equal(welcome.Day, back.Day);
        Assert.Equal(welcome.Hour, back.Hour);
        Assert.Equal(welcome.MapId, back.MapId);
        Assert.Equal((40, 14), (back.SpawnTileX, back.SpawnTileY));
        Assert.Equal(welcome.DeadNpcs, back.DeadNpcs);
        Assert.Equal(welcome.Roster, back.Roster);
    }

    [Fact]
    public void Codec_RoundTrips_NpcSnapshot()
    {
        var snap = new NpcSnapshotMessage(new[]
        {
            new NpcState("a", "town_center", 1f, 2f, 1, 2, true, false, 3),
            new NpcState("b", "interior_bar", 5f, 6f, 0, 0, false, true, 0)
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
        var beacon = new LanBeacon(NetProtocol.Version, 47611, 2, 4, 3, 14.5f);
        Assert.True(LanBeacon.TryParse(beacon.Encode(), out var back));
        Assert.Equal(beacon, back);

        Assert.False(LanBeacon.TryParse("M-SEARCH * HTTP/1.1"u8, out _));
        Assert.False(LanBeacon.TryParse("KAFKA-LAN|1|99999|1|4|1|8.00"u8, out _));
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
        }), id => id == "a" ? npc : null);

        Assert.Equal(startX, npc.X);        // small move: glide, don't jump
        Assert.Equal(1, npc.Health.Current);
        Assert.True(npc.Alerted);
        for (var i = 0; i < 60; i++)
            sync.Update(new[] { npc }, 1 / 60f);
        Assert.Equal(startX + 10f, npc.X, 0.5f);

        sync.Apply(new NpcSnapshotMessage(new[]
        {
            new NpcState("a", "interior_bar", 3f, 4f, 0, 0, false, false, 0)
        }), id => id == "a" ? npc : null);
        Assert.Equal("interior_bar", npc.MapId);   // a new map snaps
        Assert.Equal(3f, npc.X);
        Assert.True(npc.IsDead);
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
