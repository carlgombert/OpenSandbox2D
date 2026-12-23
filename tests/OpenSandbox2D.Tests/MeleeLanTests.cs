using OpenSandbox2D.Combat;
using OpenSandbox2D.Combat.Melee;
using OpenSandbox2D.Net;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Tests;

public sealed class MeleeLanTests
{
    private static readonly MeleeConfig Config = new();
    private static readonly NetLook Look = new("crop", "black", "jacket", "fair");

    private sealed class OpenWorld : IMeleeWorld
    {
        public float Move(MeleeActor actor, float dx, float dy)
        {
            if (actor.IsRemote)
                return 0f;
            actor.X += dx;
            actor.Y += dy;
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        public bool Blocked(float x0, float y0, float x1, float y1) => false;
        public bool CanHit(MeleeActor attacker, MeleeActor target) => true;
    }

    [Fact]
    public void Codec_RoundTrips_MeleePoseSnapshot_And_MeleeAction()
    {
        var state = new NetMeleeState(
            FighterState: (byte)FighterState.Airborne,
            Move: (byte)MeleeMove.Suplex,
            ProgressByte: 180,
            DirX: 127,
            DirY: -64,
            Z: 17.5f,
            Angle: -2.4f,
            DazeByte: 210,
            EscapeByte: 90,
            Flags: NetMeleeState.FlagUnconscious | NetMeleeState.FlagRearHold);

        var poseMsg = new MeleePoseSnapshotMessage(1, "interior_bar", new[]
        {
            new MeleePoseNet("p:1", state),
            new MeleePoseNet("n:bartender_olga", NetMeleeState.Empty)
        });

        var poseBack = Assert.IsType<MeleePoseSnapshotMessage>(NetCodec.Decode(NetCodec.Encode(poseMsg)));
        Assert.Equal(poseMsg.SenderNetId, poseBack.SenderNetId);
        Assert.Equal(poseMsg.MapId, poseBack.MapId);
        Assert.Equal(poseMsg.Entries, poseBack.Entries);

        var actionMsg = new MeleeActionMessage(
            SenderNetId: 0,
            MapId: "town_center",
            Kind: MeleeActionKind.Thrown,
            AttackerKey: "p:0",
            TargetKey: "p:1",
            Move: (byte)MeleeMove.Suplex,
            X: 120.5f,
            Y: 240.25f,
            DirX: 1f,
            DirY: 0f,
            Daze: 42f,
            Damage: 5,
            Knockback: 0f,
            Stagger: 0f,
            Knockdown: 1.6f,
            HitStop: 0.12f,
            Trauma: 0.35f,
            Result: (byte)HitResult.Hit,
            RearHold: true);

        var actionBack = Assert.IsType<MeleeActionMessage>(NetCodec.Decode(NetCodec.Encode(actionMsg)));
        Assert.Equal(actionMsg, actionBack);
    }

    [Fact]
    public void MeleePose_FromNet_ReconstructsKoStars_Airborne_AndGuard()
    {
        var koNet = new NetMeleeState(
            (byte)FighterState.Unconscious, 0, 128, 127, 0, 0f, MathF.PI * 0.5f, 255, 0,
            NetMeleeState.FlagUnconscious);
        var koPose = MeleePose.FromNet(koNet, Facing.South, 1.2f);
        Assert.True(koPose.Active);
        Assert.True(koPose.Lying);
        Assert.True(koPose.ShowKoStars);

        var airNet = new NetMeleeState(
            (byte)FighterState.Airborne, (byte)MeleeMove.Suplex, 128, 127, 0, 18f, -2.2f, 120, 0, 0);
        var airPose = MeleePose.FromNet(airNet, Facing.East, 1.2f);
        Assert.Equal(18f, airPose.Z, 0.01f);
        Assert.Equal(-2.2f, airPose.Rotation, 0.01f);

        var guardNet = new NetMeleeState(
            (byte)FighterState.Guard, 0, 0, -127, 0, 0f, 0f, 40, 0, 0);
        var guardPose = MeleePose.FromNet(guardNet, Facing.West, 1.2f);
        Assert.True(guardPose.ShowGuard);
        Assert.Equal(Facing.West, guardPose.Facing);
    }

    [Fact]
    public void Pvp_TwoSims_Strike_Blocks_Dodge_AndKnocksOutNonLethally()
    {
        // Machine A (Host, p:0) vs Machine B (Guest, p:1)
        var simA = new MeleeSim(Config);
        var simB = new MeleeSim(Config);
        var worldA = new OpenWorld();
        var worldB = new OpenWorld();

        var aMind = new Consciousness();
        var aHp = new Health(100);
        var bMind = new Consciousness();
        var bHp = new Health(4); // low HP -> must clamp at 1 HP, never kill

        var aMirrorOfBMind = new Consciousness();
        var aMirrorOfBHp = new Health(100);
        var bMirrorOfAMind = new Consciousness();
        var bMirrorOfAHp = new Health(100);

        float ax = 0f, bx = 13f;
        const float dt = 1f / 60f;
        var bKnockedOut = false;

        // First: B holds Guard facing A -> A's jab is blocked on B!
        var bBlocked = false;
        for (var i = 0; i < 20; i++)
        {
            simA.BeginFrame();
            simA.SyncActor("p:0", aMind, aHp, ax, 0f, 1f, 0f, new MeleeInput(Attack: i == 0, AimX: 1f), playerId: 0);
            var bNet = NetMeleeState.Capture(simB.Get("p:1")?.Fighter ?? new MeleeFighter(), bMind, Config.Daze);
            simA.SyncRemoteActor("p:1", aMirrorOfBMind, aMirrorOfBHp, bx, 0f, -1f, 0f,
                (FighterState)bNet.FighterState, (MeleeMove)bNet.Move, bNet.Progress, bNet.UnitDirX, bNet.UnitDirY,
                bNet.Z, bNet.Angle, bNet.LieDir, bNet.RearHold, bNet.DazeFraction, bNet.IsUnconscious, bNet.IsGroggy, bNet.EscapeFraction, 101);
            simA.Step(dt, worldA);

            simB.BeginFrame();
            simB.SyncActor("p:1", bMind, bHp, bx, 0f, -1f, 0f, new MeleeInput(Guard: true, AimX: -1f), playerId: 0);
            simB.SyncRemoteActor("p:0", bMirrorOfAMind, bMirrorOfAHp, ax, 0f, 1f, 0f,
                FighterState.Idle, MeleeMove.None, 0f, 1f, 0f, 0f, 0f, 1, false, 0f, false, false, 0f, 100);
            simB.Step(dt, worldB);

            foreach (var e in simA.Events)
            {
                if (e.Kind == MeleeEventKind.Blocked && e.OtherId == "p:1")
                    bBlocked = true;
                else if (e.Kind == MeleeEventKind.Hit && e.OtherId == "p:1")
                {
                    var res = simB.ApplyRemoteStrike("p:0", "p:1", e.Move, e.DirX, e.DirY, e.Daze, e.Damage, 45f, 0.22f, 0f, 0.05f, 0.05f, e.Result);
                    if (res == HitResult.Blocked)
                        bBlocked = true;
                }
            }
            simA.ClearEvents();
            simB.ClearEvents();
        }
        Assert.True(bBlocked, "Guarding remote player should block incoming PvP jab");

        // Now B drops guard -> A lands repeated strikes until B is knocked out non-lethally
        for (var i = 0; i < 240 && !bKnockedOut; i++)
        {
            simA.BeginFrame();
            var aAct = simA.SyncActor("p:0", aMind, aHp, ax, 0f, 1f, 0f, new MeleeInput(Attack: i % 12 == 0, AimX: 1f), playerId: 0);
            var bNet = NetMeleeState.Capture(simB.Get("p:1")!.Fighter, bMind, Config.Daze);
            simA.SyncRemoteActor("p:1", aMirrorOfBMind, aMirrorOfBHp, bx, 0f, -1f, 0f,
                (FighterState)bNet.FighterState, (MeleeMove)bNet.Move, bNet.Progress, bNet.UnitDirX, bNet.UnitDirY,
                bNet.Z, bNet.Angle, bNet.LieDir, bNet.RearHold, bNet.DazeFraction, bNet.IsUnconscious, bNet.IsGroggy, bNet.EscapeFraction, 101);
            simA.Step(dt, worldA);
            ax = aAct.X;

            simB.BeginFrame();
            var bAct = simB.SyncActor("p:1", bMind, bHp, bx, 0f, -1f, 0f, default, playerId: 0);
            simB.SyncRemoteActor("p:0", bMirrorOfAMind, bMirrorOfAHp, ax, 0f, 1f, 0f,
                FighterState.Idle, MeleeMove.None, 0f, 1f, 0f, 0f, 0f, 1, false, 0f, false, false, 0f, 100);
            simB.Step(dt, worldB);

            foreach (var e in simA.Events)
            {
                if (e.Kind == MeleeEventKind.Hit && e.OtherId == "p:1")
                {
                    var d = Config.Move(e.Move);
                    simB.ApplyRemoteStrike("p:0", "p:1", e.Move, e.DirX, e.DirY, e.Daze, e.Damage,
                        d.Knockback, d.Stagger, d.Knockdown, d.HitStop, e.Trauma, e.Result);
                }
            }

            if (simB.Events.Any(e => e.Kind == MeleeEventKind.KnockedOut && e.ActorId == "p:1"))
                bKnockedOut = true;

            bx = MathF.Min(bAct.X, ax + 13f); // keep in reach for test loop
            simA.ClearEvents();
            simB.ClearEvents();
        }

        Assert.True(bKnockedOut, "PvP strikes should knock out remote player");
        Assert.True(bMind.IsUnconscious);
        Assert.False(bHp.IsDead);
        Assert.Equal(1, bHp.Current);
    }

    [Fact]
    public void Pvp_TwoSims_Grab_Suplex_And_BreakFree()
    {
        var simA = new MeleeSim(Config);
        var simB = new MeleeSim(Config);
        var worldA = new OpenWorld();
        var worldB = new OpenWorld();

        var aMind = new Consciousness();
        var aHp = new Health(100);
        var bMind = new Consciousness();
        var bHp = new Health(100);
        var mBMind = new Consciousness();
        var mBHp = new Health(100);
        var mAMind = new Consciousness();
        var mAHp = new Health(100);

        const float dt = 1f / 60f;
        var grabbedOnB = false;
        var suplexedOnB = false;
        var landedOnB = false;
        float maxZOnB = 0f;

        // 1. A grabs B -> B enters Held -> A suplexes B -> B launches Airborne and lands Down!
        for (var i = 0; i < 140; i++)
        {
            var aGrab = i == 0 || (grabbedOnB && !suplexedOnB && simA.Get("p:0")?.Fighter.State == FighterState.Clinch);
            simA.BeginFrame();
            simA.SyncActor("p:0", aMind, aHp, 0f, 0f, 1f, 0f, new MeleeInput(Grab: aGrab, AimX: 1f), playerId: 0);
            var bState = simB.Get("p:1")?.Fighter.State ?? FighterState.Idle;
            simA.SyncRemoteActor("p:1", mBMind, mBHp, simB.Get("p:1")?.X ?? 12f, 0f, -1f, 0f,
                bState, MeleeMove.None, 0f, -1f, 0f, 0f, 0f, 1, false, 0f, false, false, 0f, 101);
            simA.Step(dt, worldA);

            simB.BeginFrame();
            var bAct = simB.SyncActor("p:1", bMind, bHp, simB.Get("p:1")?.X ?? 12f, 0f, -1f, 0f, default, playerId: 0);
            simB.SyncRemoteActor("p:0", mAMind, mAHp, 0f, 0f, 1f, 0f,
                simA.Get("p:0")!.Fighter.State, simA.Get("p:0")!.Fighter.Move, 0f, 1f, 0f, 0f, 0f, 1, false, 0f, false, false, 0f, 100);
            simB.Step(dt, worldB);

            foreach (var e in simA.Events)
            {
                if (e.Kind == MeleeEventKind.Grabbed && e.OtherId == "p:1")
                {
                    grabbedOnB = simB.ApplyRemoteGrab("p:0", "p:1", e.DirX, e.DirY, false);
                }
                else if (e.Kind == MeleeEventKind.Thrown && e.OtherId == "p:1")
                {
                    var d = Config.Move(e.Move);
                    suplexedOnB = simB.ApplyRemoteSlam("p:0", "p:1", e.Move, e.DirX, e.DirY, e.Daze, e.Damage, d.Knockdown, e.Trauma);
                }
            }

            maxZOnB = MathF.Max(maxZOnB, bAct.Fighter.Z);
            if (simB.Events.Any(e => e.Kind == MeleeEventKind.Landed && e.Move == MeleeMove.Suplex))
                landedOnB = true;

            simA.ClearEvents();
            simB.ClearEvents();
        }

        Assert.True(grabbedOnB, "Remote grab should put target player in Held state");
        Assert.True(suplexedOnB, "Remote suplex should launch target player Airborne");
        Assert.True(maxZOnB >= 14f, $"Target player should arch overhead during remote suplex (maxZ={maxZOnB})");
        Assert.True(landedOnB, "Target player should land from remote suplex");
        Assert.True(bMind.Daze >= 40f);

        // 2. Test BreakFree over LAN: A grabs B, B mashes struggle -> BreakFree relays to A -> A staggers!
        simA.Reset();
        simB.Reset();
        bMind.Reset();
        var brokeFreeOnA = false;
        var reGrabbed = false;
        for (var i = 0; i < 120 && !brokeFreeOnA; i++)
        {
            simA.BeginFrame();
            simA.SyncActor("p:0", aMind, aHp, 0f, 0f, 1f, 0f, new MeleeInput(Grab: i == 0, AimX: 1f), playerId: 0);
            simA.SyncRemoteActor("p:1", mBMind, mBHp, 11f, 0f, -1f, 0f,
                simB.Get("p:1")?.Fighter.State ?? FighterState.Idle, MeleeMove.None, 0f, -1f, 0f, 0f, 0f, 1, false, 0f, false, false, 0f, 101);
            simA.Step(dt, worldA);

            simB.BeginFrame();
            simB.SyncActor("p:1", bMind, bHp, 11f, 0f, -1f, 0f, new MeleeInput(Attack: reGrabbed && i % 3 == 0), playerId: 0);
            simB.SyncRemoteActor("p:0", mAMind, mAHp, 0f, 0f, 1f, 0f,
                simA.Get("p:0")!.Fighter.State, MeleeMove.None, 0f, 1f, 0f, 0f, 0f, 1, false, 0f, false, false, 0f, 100);
            simB.Step(dt, worldB);

            foreach (var e in simA.Events)
            {
                if (e.Kind == MeleeEventKind.Grabbed && e.OtherId == "p:1")
                    reGrabbed = simB.ApplyRemoteGrab("p:0", "p:1", e.DirX, e.DirY, false);
            }
            foreach (var e in simB.Events)
            {
                if (e.Kind == MeleeEventKind.BreakFree && e.OtherId == "p:0")
                {
                    simA.ApplyRemoteBreakFree("p:1", "p:0", e.DirX, e.DirY);
                    brokeFreeOnA = simA.Get("p:0")!.Fighter.State == FighterState.Stagger;
                }
            }

            simA.ClearEvents();
            simB.ClearEvents();
        }

        Assert.True(reGrabbed);
        Assert.True(brokeFreeOnA, "Remote BreakFree must release holder's clinch and stagger holder");
    }

    [Fact]
    public void NetHost_And_NetClient_RelayMeleeMessagesOverLoopback()
    {
        using var host = NetHost.Start(port: 0);
        using var client = new NetClient("127.0.0.1", host.Port, Look);

        // Complete handshake
        GuestJoined? joined = null;
        for (var i = 0; i < 60 && joined is null; i++)
        {
            foreach (var ev in host.Poll())
            {
                if (ev is GuestJoined j)
                {
                    joined = j;
                    host.Send(j.NetId, new WelcomeMessage(j.NetId, 1, 12f, "town_center", 10, 10, Array.Empty<string>(), Array.Empty<RosterEntry>()));
                }
            }
            client.Poll();
            Thread.Sleep(10);
        }
        Assert.NotNull(joined);

        // Wait for Welcome on client
        var welcomed = false;
        for (var i = 0; i < 60 && !welcomed; i++)
        {
            foreach (var msg in client.Poll())
            {
                if (msg is WelcomeMessage)
                    welcomed = true;
            }
            Thread.Sleep(10);
        }
        Assert.True(welcomed);

        // Guest sends MeleeActionMessage -> Host receives it -> Host broadcasts MeleePoseSnapshotMessage -> Guest receives it
        var punch = new MeleeActionMessage(joined!.NetId, "town_center", MeleeActionKind.Hit,
            $"p:{joined.NetId}", "p:0", (byte)MeleeMove.Hook, 100f, 100f, 1f, 0f, Daze: 30f, Damage: 4);
        client.Send(punch);

        MeleeActionMessage? receivedAtHost = null;
        for (var i = 0; i < 60 && receivedAtHost is null; i++)
        {
            foreach (var ev in host.Poll())
            {
                if (ev is GuestMessage gm && gm.Message is MeleeActionMessage ma)
                    receivedAtHost = ma;
            }
            Thread.Sleep(10);
        }
        Assert.Equal(punch, receivedAtHost);

        var poseSnap = new MeleePoseSnapshotMessage(0, "town_center", new[]
        {
            new MeleePoseNet("p:0", new NetMeleeState((byte)FighterState.Stagger, 0, 50, 127, 0, 0f, 0f, 80, 0, 0))
        });
        host.Broadcast(poseSnap);

        MeleePoseSnapshotMessage? receivedAtGuest = null;
        for (var i = 0; i < 60 && receivedAtGuest is null; i++)
        {
            foreach (var msg in client.Poll())
            {
                if (msg is MeleePoseSnapshotMessage mp)
                    receivedAtGuest = mp;
            }
            Thread.Sleep(10);
        }
        Assert.NotNull(receivedAtGuest);
        Assert.Equal(poseSnap.Entries, receivedAtGuest!.Entries);
    }

    /// <summary>Guest-side sim: local player "p:1" held by remote "p:0", whose pose is <paramref name="holderState"/>.</summary>
    private static (MeleeSim Sim, MeleeActor Victim, Consciousness HMind, Health HHp) HeldByRemote()
    {
        var sim = new MeleeSim(Config);
        var vMind = new Consciousness();
        var vHp = new Health(100);
        var hMind = new Consciousness();
        var hHp = new Health(100);
        sim.BeginFrame();
        var victim = sim.SyncActor("p:1", vMind, vHp, 11f, 0f, -1f, 0f, default, playerId: 1);
        SyncHolder(sim, hMind, hHp, FighterState.Clinch);
        Assert.True(sim.ApplyRemoteGrab("p:0", "p:1", 1f, 0f, false));
        Assert.Equal(FighterState.Held, victim.Fighter.State);
        return (sim, victim, hMind, hHp);
    }

    private static void SyncHolder(MeleeSim sim, Consciousness mind, Health hp, FighterState state) =>
        sim.SyncRemoteActor("p:0", mind, hp, 0f, 0f, 1f, 0f, state, MeleeMove.None, 0f, 1f, 0f, 0f, 0f, 1,
            false, 0f, false, false, 0f, 100);

    private static void StepVictim(MeleeSim sim, Consciousness hMind, Health hHp, FighterState? holder, float dt)
    {
        sim.BeginFrame();
        sim.SyncActor("p:1", sim.Get("p:1")!.Mind, sim.Get("p:1")!.Health, 11f, 0f, -1f, 0f, default, playerId: 1);
        if (holder is { } st)
            SyncHolder(sim, hMind, hHp, st);
        sim.Step(dt, new OpenWorld());
        sim.ClearEvents();
    }

    [Fact]
    public void Lan_HeldPlayer_IsFreed_WhenTheRemoteHolderLeaves()
    {
        // The holder disconnects, changes map or dies: the scene stops syncing it.
        var (sim, victim, hMind, hHp) = HeldByRemote();
        StepVictim(sim, hMind, hHp, holder: null, 1f / 60f);
        Assert.Equal(FighterState.Idle, victim.Fighter.State);
        Assert.Null(victim.Fighter.HeldById);
    }

    [Fact]
    public void Lan_HeldPlayer_IsFreed_WhenTheRemoteHolderStopsHolding_AfterAGrace()
    {
        // The holder's machine let go but the release never arrived: its pose shows it standing idle.
        var (sim, victim, hMind, hHp) = HeldByRemote();
        const float dt = 1f / 60f;
        for (int i = 0; i < 20; i++)
            StepVictim(sim, hMind, hHp, FighterState.Idle, dt);
        Assert.Equal(FighterState.Held, victim.Fighter.State);  // a third of a second: the pose may be late
        for (int i = 0; i < 40; i++)
            StepVictim(sim, hMind, hHp, FighterState.Idle, dt);
        Assert.Equal(FighterState.Idle, victim.Fighter.State);
        Assert.Null(victim.Fighter.HeldById);
    }

    [Fact]
    public void Lan_HeldPlayer_StaysHeld_WhileTheRemoteHolderClinches()
    {
        var (sim, victim, hMind, hHp) = HeldByRemote();
        for (int i = 0; i < 120; i++)
            StepVictim(sim, hMind, hHp, i % 30 < 20 ? FighterState.Clinch : FighterState.Windup, 1f / 60f);
        Assert.Equal(FighterState.Held, victim.Fighter.State);
        Assert.Equal("p:0", victim.Fighter.HeldById);
    }
}
