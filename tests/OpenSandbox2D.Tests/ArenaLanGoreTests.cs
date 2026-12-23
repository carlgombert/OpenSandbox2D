using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.World;
using Xunit;

namespace OpenSandbox2D.Tests;

/// <summary>Arena over LAN: wounds, lost limbs and falls reach every body, whichever machine decided the hit.</summary>
public sealed class ArenaLanGoreTests
{
    // ------------------------------------------------------------------ a confirmed hit on the local player

    [Fact]
    public void ConfirmedLethalHeadshot_TakesTheHead_AndShowsAsAnAlreadyScoredKill()
    {
        var (sys, player) = Rig();

        sys.ApplyConfirmedPlayerHit(player, Hit(60, healthAfter: 0, WoundKind.Bullet, HitZone.Head, 8, 3));

        Assert.True(player.Health.IsDead);
        Assert.True(player.BodyDamage.IsDecapitated);
        Assert.NotEmpty(player.BodyDamage.Wounds);
        var e = Assert.Single(sys.Events);
        Assert.Equal(CombatEventKind.PlayerKilled, e.Kind);
        Assert.True(e.Remote);       // the match scored it where it was confirmed
        Assert.False(e.Deferred);    // so the blood, the fall and the limbs show
        Assert.True((e.Severed & DismemberedParts.Head) != 0);
    }

    [Fact]
    public void ConfirmedHitOnGuest_TakesHealthFromTheHost_AndNeverBleedsLocally()
    {
        var (sys, player) = Rig();

        sys.ApplyConfirmedPlayerHit(player, Hit(20, healthAfter: 55, WoundKind.Bullet, HitZone.Torso, 8, 13));

        Assert.Equal(55, player.Health.Current);
        Assert.False(player.BodyDamage.IsBleeding);   // the host doesn't bleed a guest, so the guest mustn't either
        Assert.Single(player.BodyDamage.Wounds);
        Assert.Equal(CombatEventKind.PlayerHit, Assert.Single(sys.Events).Kind);
    }

    [Fact]
    public void ConfirmedArmShot_SeversTheArm_ByTheLocalRule()
    {
        var (sys, player) = Rig();

        sys.ApplyConfirmedPlayerHit(player, Hit(40, healthAfter: 60, WoundKind.Bullet, HitZone.LeftArm, 3, 12));

        Assert.True((player.BodyDamage.Severed & DismemberedParts.LeftArm) != 0);
        Assert.Equal(60, player.Health.Current);   // no shock bonus: the host settled the damage
        Assert.True((Assert.Single(sys.Events).Severed & DismemberedParts.LeftArm) != 0);
    }

    [Fact]
    public void ConfirmedCloseBlastKill_BlowsTheBodyApart()
    {
        var (sys, player) = Rig();

        sys.ApplyConfirmedPlayerHit(player, Hit(120, healthAfter: 0, WoundKind.Blast, HitZone.Torso, 8, 13, blastT: 0.9f));

        Assert.True(player.Health.IsDead);
        Assert.True(player.BodyDamage.IsObliterated);
    }

    [Fact]
    public void HostOwnBody_ConfirmedHit_DamagesHealthHere_AndCanBleed()
    {
        var (sys, player) = Rig();

        sys.ApplyConfirmedPlayerHit(player, Hit(30, healthAfter: -1, WoundKind.Blast, HitZone.Torso, 8, 13, blastT: 0.2f,
            ownsHealth: true));

        Assert.Equal(70, player.Health.Current);
        Assert.True(player.BodyDamage.IsBleeding);
    }

    [Fact]
    public void DeferredHit_LeavesNoWound_UntilTheHostConfirmsIt()
    {
        var map = Map(20, 8);
        var sys = System(map);
        sys.ArenaRules = new ArenaCombatRules { DeferAllHitsOnLocalPlayer = true };
        var player = new Player(0, 8 * 16 + 2, 3 * 16 + 2);

        sys.FireRemote(NetProtocol.SimIdFor(0), 2 * 16, player.Y + Player.BodyHeight, 1f, 0f, "gun", map);
        Step(sys, map, Array.Empty<Npc>(), player);

        Assert.Empty(player.BodyDamage.Wounds);
        Assert.Contains(sys.Events, e => e.Kind == CombatEventKind.PlayerHit && e.Deferred);
    }

    // ------------------------------------------------------------------ NPCs (Arena bots) and remote bodies

    [Fact]
    public void HostAppliesGuestArmHit_SeversTheBotsArm_AndShowsIt()
    {
        var (sys, _) = Rig();
        var bot = new Npc("arena_bot_1", "B", "B", "m", 4, 3, 16, "", "fog", maxHealth: 100);

        sys.ApplyNpcHit(bot, 40, 0f, 1f, 0f, "gun", NetProtocol.SimIdFor(1), HitZone.LeftArm, 3, 12, 0f);

        Assert.True((bot.BodyDamage.Severed & DismemberedParts.LeftArm) != 0);
        var mark = Assert.Single(bot.BodyDamage.Wounds);
        Assert.Equal(HitZone.LeftArm, mark.Zone);
        var e = Assert.Single(sys.Events);
        Assert.Equal(HitZone.LeftArm, e.HitZone);
        Assert.True((e.Severed & DismemberedParts.LeftArm) != 0);
    }

    [Fact]
    public void GuestBulletOnBot_LeavesAHole_ButDealsNothing()
    {
        var map = Map(20, 8);
        var sys = System(map);
        sys.AppliesNpcDamage = false;
        var player = new Player(0, 2 * 16 + 2, 3 * 16 + 2);
        var bot = new Npc("arena_bot_1", "B", "B", "m", 10, 3, 16, "", "fog", maxHealth: 100);
        var footY = bot.Y + Npc.BodyHeight;

        sys.FireRemote(0, 3 * 16, footY, 1f, 0f, "gun", map);   // owner 0 = this machine's own player
        Step(sys, map, new[] { bot }, player);

        Assert.Equal(bot.Health.Max, bot.Health.Current);
        Assert.NotEmpty(bot.BodyDamage.Wounds);
    }

    [Fact]
    public void BulletOnARemotePlayer_MarksTheirDrawnBody()
    {
        var map = Map(20, 8);
        var sys = System(map);
        var player = new Player(0, 2 * 16 + 2, 6 * 16 + 2);
        var drawn = new BodyDamageState();
        var footX = 10 * 16f;
        var footY = 3 * 16f + 12f;

        sys.FireRemote(0, 2 * 16, footY, 1f, 0f, "gun", map);
        for (var i = 0; i < 30; i++)
        {
            sys.RemoteBodies.Clear();
            sys.RemoteBodies.Add(new RemoteBody(NetProtocol.SimIdFor(2), footX, footY, Damage: drawn));
            sys.Step(1 / 60f, map, Array.Empty<Npc>(), player);
        }

        Assert.Single(drawn.Wounds);
        Assert.Equal(WoundKind.Bullet, Assert.Single(sys.Events, e => e.Kind == CombatEventKind.RemotePlayerHit).Wound);
    }

    // ------------------------------------------------------------------ what the wire brings

    [Fact]
    public void RemotePlayer_ReportsNewLimbsAndDeathOnce_AndHealsOnRespawn()
    {
        var rp = new RemotePlayer(2, default!);
        rp.Apply(State(100, DismemberedParts.None));
        Assert.Equal((DismemberedParts.None, false), rp.TakeBodyNews());

        rp.Apply(State(40, DismemberedParts.LeftArm));
        rp.Apply(State(0, DismemberedParts.LeftArm | DismemberedParts.Head));
        var (severed, died) = rp.TakeBodyNews();
        Assert.Equal(DismemberedParts.LeftArm | DismemberedParts.Head, severed);
        Assert.True(died);
        Assert.True(rp.Damage.IsDecapitated);   // the head travels now, not only the limbs
        Assert.Equal((DismemberedParts.None, false), rp.TakeBodyNews());

        rp.Damage.RecordHit(HitZone.Torso, 10, 8, 13, 1, 0, 0f, 0f);
        rp.Apply(State(100, DismemberedParts.None));
        Assert.Empty(rp.Damage.Wounds);
        Assert.Equal(DismemberedParts.None, rp.Damage.Severed);
        Assert.Equal((DismemberedParts.None, false), rp.TakeBodyNews());
    }

    [Fact]
    public void NpcSync_ReportsPartsAKnownNpcJustLost_ButNotOnFirstSight()
    {
        var bot = new Npc("arena_bot_1", "B", "B", "m", 4, 3, 16, "", "fog", maxHealth: 100);
        var roster = new FixedNpcRoster(new[] { bot });
        var sync = new NpcSync();
        var reported = new List<DismemberedParts>();

        sync.Apply(Snapshot(bot, 100, DismemberedParts.RightLeg), roster, (_, p) => reported.Add(p));
        Assert.Empty(reported);   // joining mid-match: old wounds don't fly off again
        Assert.True((bot.BodyDamage.Severed & DismemberedParts.RightLeg) != 0);

        sync.Apply(Snapshot(bot, 0, DismemberedParts.RightLeg | DismemberedParts.Obliterated), roster, (_, p) => reported.Add(p));
        Assert.Equal(DismemberedParts.Obliterated, Assert.Single(reported));
        Assert.True(bot.BodyDamage.IsObliterated);
    }

    [Fact]
    public void Codec_RoundTrips_WoundFields()
    {
        var wound = new ArenaPvpWoundMessage(2, 35, 41, (byte)WoundKind.Bullet, (byte)HitZone.RightLeg, 6, 19, 0.6f, -0.8f,
            "shotgun", 120f, 0f, false);
        Assert.Equal(wound, NetCodec.Decode(NetCodec.Encode(wound)));

        var hit = new ArenaPvpHitMessage(1, 0, 70, "rpg", false, true, (byte)WoundKind.Blast, 0, 8, 13, 1f, 0f, 0f, 0.8f);
        Assert.Equal(hit, NetCodec.Decode(NetCodec.Encode(hit)));

        var npcHit = new NpcHitMessage(1, "arena_bot_1", 40, 10f, 1f, 0f, "rifle", false, (byte)HitZone.LeftArm, 3, 12, 88f);
        Assert.Equal(npcHit, NetCodec.Decode(NetCodec.Encode(npcHit)));
    }

    // ------------------------------------------------------------------ helpers

    private static ConfirmedPlayerHit Hit(int damage, int healthAfter, WoundKind wound, HitZone zone, byte sx, byte sy,
        float blastT = 0f, bool ownsHealth = false) =>
        new(damage, healthAfter, wound, zone, sx, sy, 1f, 0f, "gun", 0f, blastT, false, ownsHealth);

    private static (CombatSystem Sys, Player Player) Rig()
    {
        var map = Map(20, 8);
        return (System(map), new Player(0, 8 * 16 + 2, 3 * 16 + 2));
    }

    private static PlayerStateMessage State(int health, DismemberedParts severed) =>
        new(2, "m", 10f, 10f, 0, 0, false, false, "", 0f, 0f, health, "", (byte)severed);

    private static NpcSnapshotMessage Snapshot(Npc npc, int health, DismemberedParts severed) =>
        new(new List<NpcState> { new(npc.Id, "m", npc.X, npc.Y, 0, 0, false, false, health, Severed: (byte)severed) });

    private static CombatSystem System(TileMap map) =>
        new(new CombatConfig(), new Dictionary<string, Weapon>
        {
            ["gun"] = new() { Id = "gun", ProjectileSpeed = 900, Range = 400, Damage = 20, SpreadMin = 0f }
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
