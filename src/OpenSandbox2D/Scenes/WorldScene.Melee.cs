using OpenSandbox2D.Combat;
using OpenSandbox2D.Combat.Melee;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Rendering.Fx;
using OpenSandbox2D.Ui;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Unarmed melee and grappling integration for <see cref="WorldScene"/>: drives <see cref="MeleeSim"/>,
/// feeds NPC <see cref="MeleeAi"/>, publishes <see cref="EntityUnconsciousEvent"/> on <see cref="EventBus"/>,
/// routes non-lethal brawl crimes to <see cref="PoliceSystem"/>, draws 3/4 melee poses/FX, and provides
/// the <c>spar</c> console command and <c>--melee</c> screenshot harness.
/// </summary>
public sealed partial class WorldScene
{
    private MeleeSim _meleeSim = new();
    private MeleeFx _meleeFx = new();
    private MeleePainter? _meleePainter;
    private IMeleeWorld? _meleeWorld;
    private readonly Dictionary<string, MeleeAiBrain> _meleeAiBrains = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, NetMeleeState> _netNpcMelee = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _netPrevActiveNpcs = new(StringComparer.OrdinalIgnoreCase);
    private bool _netPrevPlayerMeleeActive;
    private readonly Random _meleeRng = new(1991);
    private int _sparSeq;
    private bool _meleeConsumedClick;
    /// <summary>Right mouse went to a melee grab this frame, so lifting (WorldScene.Throwing) leaves it alone.</summary>
    private bool _meleeConsumedGrab;

    private string PlayerMeleeId => $"p:{NetId}";

    private static string ToMeleeNetKey(string actorId) =>
        actorId.StartsWith("p:", StringComparison.OrdinalIgnoreCase) ? actorId : "n:" + actorId;

    private static string FromMeleeNetKey(string key) =>
        key.StartsWith("n:", StringComparison.OrdinalIgnoreCase) ? key[2..] : key;

    public MeleeSim Melee => _meleeSim;

    private void InitMelee(MeleeConfig? config)
    {
        _meleeSim = new MeleeSim(config ?? new MeleeConfig());
        _meleeFx = new MeleeFx(_sfx);
        _meleePainter = new MeleePainter(_sprites);
        _meleeWorld = new SceneMeleeWorld(this);
    }

    /// <summary>True while the player is knocked out cold (non-lethal).</summary>
    public bool IsPlayerUnconscious => _player.IsUnconscious;

    /// <summary>True when the player's body is locked in a melee move, stagger, hold, throw or KO.</summary>
    private bool IsPlayerMeleeLocked => _meleeSim.ControlsMovement(PlayerMeleeId) || _player.IsUnconscious;

    /// <summary>Speed scale from guard, clinch, grogginess or melee action lock.</summary>
    private float MeleePlayerSpeedScale() => _meleeSim.MoveSpeedScale(PlayerMeleeId);

    /// <summary>Whether the selected hotbar item is a consumable (food/bandage) rather than empty/weapon.</summary>
    private bool HasSelectedConsumable()
    {
        if (_inventory.SelectedStack is not { } stack || !_items.TryGet(stack.Id, out var def))
            return false;
        return def.WeaponId is null && (def.Heal > 0 || def.StopsBleed);
    }

    private void StepMelee(in PlayerIntent intent, float dt)
    {
        _meleeConsumedClick = false;
        _meleeConsumedGrab = false;
        if (_meleeWorld is null)
            return;

        if (IsArenaMatchActive || _cutscene is { Active: true })
        {
            _meleeFx.Update(dt);
            return;
        }

        var unarmed = CurrentWeapon() is null && !_fishing.Active;
        var playerActorBefore = _meleeSim.Get(PlayerMeleeId);
        var inMeleeContext = playerActorBefore is { Fighter.State: not FighterState.Idle } ||
                             HasNearbyMeleeOpponent(42f);

        // While carrying, left click throws and right click sets down (WorldScene.Throwing).
        var carrying = IsPlayerCarrying;
        var wantsAttack = unarmed && !carrying && intent.MeleeAttack && (!HasSelectedConsumable() || inMeleeContext);
        // Right mouse is shared with lifting (and grabbing anyone is a crime), so melee takes it only on purpose:
        // already in a fight, or with the cursor on an awake person in grab reach. Otherwise it lifts things.
        var wantsGrab = unarmed && !carrying && intent.MeleeGrab &&
                        (inMeleeContext ? HasGrabbablePerson(_meleeSim.Config.TargetRange, null, null)
                                        : intent.PointerActive &&
                                          HasGrabbablePerson(_meleeSim.Config.TargetRange, intent.AimX, intent.AimY));
        var wantsGuard = unarmed && intent.MeleeGuard;
        if (wantsAttack)
            _meleeConsumedClick = true;
        if (wantsGrab)
            _meleeConsumedGrab = true;

        var pFootX = _player.X + Player.BodyWidth * 0.5f;
        var pFootY = _player.Y + Player.BodyHeight;
        var (pFaceX, pFaceY) = FacingVector(_player.Facing);
        float pAimX = 0f, pAimY = 0f;
        if (intent.PointerActive)
        {
            var adx = intent.AimX - pFootX;
            var ady = intent.AimY - (pFootY - 8f);
            var alen = MathF.Sqrt(adx * adx + ady * ady);
            if (alen > 2f)
            {
                pAimX = adx / alen;
                pAimY = ady / alen;
            }
        }

        var playerInput = _player.Health.IsDead
            ? default
            : new MeleeInput(
                Attack: wantsAttack,
                Grab: wantsGrab,
                Guard: wantsGuard,
                MoveX: intent.MoveX,
                MoveY: intent.MoveY,
                AimX: pAimX,
                AimY: pAimY,
                Sprint: intent.Sprint);

        _meleeSim.BeginFrame();
        var playerActor = _meleeSim.SyncActor(
            PlayerMeleeId,
            _player.Consciousness,
            _player.Health,
            pFootX,
            pFootY,
            pFaceX,
            pFaceY,
            in playerInput,
            _player.PlayerId);

        // Sync same-map remote LAN players so players (and host NPCs/officers) can melee and grapple each other
        foreach (var rp in RemotePlayers)
        {
            if (!OnThisMap(rp) || rp.State is not { Health: > 0 } rs)
                continue;
            var rFacing = Enum.IsDefined(typeof(Facing), (int)rs.Facing) ? (Facing)rs.Facing : Facing.South;
            var (rfx, rfy) = FacingVector(rFacing);
            var rm = rp.Melee;
            var rState = Enum.IsDefined(typeof(FighterState), rm.FighterState) ? (FighterState)rm.FighterState : FighterState.Idle;
            var rMove = Enum.IsDefined(typeof(MeleeMove), rm.Move) ? (MeleeMove)rm.Move : MeleeMove.None;
            _meleeSim.SyncRemoteActor(
                rp.MeleeKey,
                rp.Consciousness,
                rp.Health,
                rp.X + Player.BodyWidth * 0.5f,
                rp.Y + Player.BodyHeight,
                rfx,
                rfy,
                rState,
                rMove,
                rm.Progress,
                rm.UnitDirX,
                rm.UnitDirY,
                rm.Z,
                rm.Angle,
                rm.LieDir,
                rm.RearHold,
                rm.DazeFraction,
                rm.IsUnconscious,
                rm.IsGroggy,
                rm.EscapeFraction,
                rp.SimId);
        }

        // Sync visible living NPCs (local on solo/host; remote mirrors on LAN guest)
        for (var i = 0; i < _npcs.Count; i++)
        {
            var npc = _npcs[i];
            if (npc.IsDead || npc.OffStage || npc.InBed)
                continue;
            var fx = npc.X + Npc.BodyWidth * 0.5f;
            var fy = npc.Y + Npc.BodyHeight;
            var (nfx, nfy) = FacingVector(npc.Facing);

            if (_netGuest)
            {
                var nm = _netNpcMelee.TryGetValue(npc.Id, out var rep) ? rep : NetMeleeState.Empty;
                var nState = Enum.IsDefined(typeof(FighterState), nm.FighterState) ? (FighterState)nm.FighterState : FighterState.Idle;
                var nMove = Enum.IsDefined(typeof(MeleeMove), nm.Move) ? (MeleeMove)nm.Move : MeleeMove.None;
                _meleeSim.SyncRemoteActor(
                    npc.Id,
                    npc.Consciousness,
                    npc.Health,
                    fx,
                    fy,
                    nfx,
                    nfy,
                    nState,
                    nMove,
                    nm.Progress,
                    nm.UnitDirX,
                    nm.UnitDirY,
                    nm.Z,
                    nm.Angle,
                    nm.LieDir,
                    nm.RearHold,
                    nm.DazeFraction,
                    nm.IsUnconscious,
                    nm.IsGroggy,
                    nm.EscapeFraction);
                continue;
            }

            var targetPlayer = PickMeleeTargetForNpc(npc, playerActor);
            var npcInput = targetPlayer is not null ? ComputeNpcMeleeInput(npc, targetPlayer, dt) : default;
            _meleeSim.SyncActor(npc.Id, npc.Consciousness, npc.Health, fx, fy, nfx, nfy, in npcInput);
        }

        _meleeSim.Step(dt, _meleeWorld);
        SyncMeleeFacing();
        SyncNpcMeleeLocks();
        ProcessMeleeEvents(queueNet: true);
        _meleeSim.ClearEvents();
        _meleeFx.Update(dt);
    }

    private void SyncNpcMeleeLocks()
    {
        for (var i = 0; i < _npcs.Count; i++)
        {
            var npc = _npcs[i];
            if (npc.IsDead)
            {
                npc.MeleeMovementLocked = false;
                continue;
            }

            var actor = _meleeSim.Get(npc.Id);
            var locked = npc.IsUnconscious ||
                         npc.Anim.IsGettingUp ||
                         _meleeSim.ControlsMovement(npc.Id) ||
                         actor is { Fighter.State: FighterState.Clinch };
            npc.MeleeMovementLocked = locked;
            if (locked)
            {
                npc.IsMoving = false;
                npc.ResetVelocity();
                NpcMover.ClearPath(npc);
            }
        }
    }

    private MeleeActor? PickMeleeTargetForNpc(Npc npc, MeleeActor localPlayer)
    {
        var fx = npc.X + Npc.BodyWidth * 0.5f;
        var fy = npc.Y + Npc.BodyHeight;
        MeleeActor? best = _player.Health.IsDead ? null : localPlayer;
        var bestDist2 = best is not null
            ? (best.X - fx) * (best.X - fx) + (best.Y - fy) * (best.Y - fy)
            : float.MaxValue;

        if (!NetActive)
            return best;

        foreach (var rp in RemotePlayers)
        {
            if (!OnThisMap(rp) || rp.State is not { Health: > 0 })
                continue;
            if (_meleeSim.Get(rp.MeleeKey) is not { } ra)
                continue;
            var dx = ra.X - fx;
            var dy = ra.Y - fy;
            var d2 = dx * dx + dy * dy;
            if (d2 < bestDist2)
            {
                bestDist2 = d2;
                best = ra;
            }
        }

        return best;
    }

    private MeleeInput ComputeNpcMeleeInput(Npc npc, MeleeActor playerActor, float dt)
    {
        // The target may be a LAN guest: a dead host must not switch off NPCs brawling with the living.
        if (npc.IsUnconscious || npc.Anim.IsGettingUp || playerActor.Health.IsDead)
            return default;

        var existing = _meleeSim.Get(npc.Id);
        if (existing is { Fighter.IsGettingUp: true })
            return default;
        var heldByPlayer = existing is { Fighter.State: FighterState.Held };
        var wantsFight = npc.IsSparring ||
                         (npc.FightingUnarmed && npc.Alerted) ||
                         (npc.IsPolice && npc.Alerted && npc.WeaponHolstered && npc.FightingUnarmed);

        if (!wantsFight && !heldByPlayer)
            return default;

        var fx = npc.X + Npc.BodyWidth * 0.5f;
        var fy = npc.Y + Npc.BodyHeight;
        var dx = playerActor.X - fx;
        var dy = playerActor.Y - fy;
        var dist = MathF.Sqrt(dx * dx + dy * dy);
        if (!heldByPlayer && dist > 68f)
            return default;

        if (!_meleeAiBrains.TryGetValue(npc.Id, out var brain))
        {
            brain = new MeleeAiBrain();
            _meleeAiBrains[npc.Id] = brain;
        }

        var role = npc.IsPolice ? MeleeAiRole.PoliceSubdue : npc.MeleeRole;
        if (heldByPlayer && !wantsFight)
            role = MeleeAiRole.Brawler;

        var selfActor = existing ?? new MeleeActor(npc.Id, npc.Consciousness, npc.Health)
        {
            X = fx,
            Y = fy
        };
        var decision = MeleeAi.Decide(selfActor, playerActor, brain, role, _meleeSim.Config, dt, _meleeRng);

        // Apply gentle tactical spacing/strafing inside melee pocket when NPC isn't locked in a move
        if (!heldByPlayer && !npc.IsUnconscious && !_meleeSim.ControlsMovement(npc.Id) &&
            (MathF.Abs(decision.MoveX) > 0.05f || MathF.Abs(decision.MoveY) > 0.05f) &&
            dist <= 30f && role != MeleeAiRole.Passive)
        {
            var scale = _meleeSim.MoveSpeedScale(npc.Id);
            if (scale > 0.05f)
            {
                NpcLocomotion.StepDirection(npc, _map, decision.MoveX, decision.MoveY, dt * scale, MovePace.Walk, faceMovement: false);
                npc.Facing = WalkAnim.FromDelta(dx, dy, npc.Facing);
            }
        }

        return decision;
    }

    private void SyncMeleeFacing()
    {
        if (_meleeSim.Get(PlayerMeleeId) is { } pa &&
            pa.Fighter.State is FighterState.Windup or FighterState.Active or FighterState.Recovery or FighterState.Guard or FighterState.Clinch)
        {
            _player.SetFacing(WalkAnim.FromDelta(pa.Fighter.DirX, pa.Fighter.DirY, _player.Facing));
        }

        for (var i = 0; i < _npcs.Count; i++)
        {
            var npc = _npcs[i];
            if (_meleeSim.Get(npc.Id) is { } na &&
                na.Fighter.State is FighterState.Windup or FighterState.Active or FighterState.Recovery or FighterState.Guard or FighterState.Clinch)
            {
                npc.Facing = WalkAnim.FromDelta(na.Fighter.DirX, na.Fighter.DirY, npc.Facing);
            }
        }
    }

    private void ProcessMeleeEvents(bool queueNet)
    {
        var events = _meleeSim.Events;
        if (events.Count == 0)
            return;

        _meleeFx.Handle(events, _combat.Fx.Camera);
        var px = _player.X + Player.BodyWidth * 0.5f;
        var py = _player.Y + Player.BodyHeight * 0.5f;

        for (var i = 0; i < events.Count; i++)
        {
            var e = events[i];
            if (queueNet && NetActive)
                QueueNetMeleeEvent(in e);

            switch (e.Kind)
            {
                case MeleeEventKind.Hit:
                case MeleeEventKind.Grabbed:
                case MeleeEventKind.Thrown:
                {
                    var attackerIsPlayer = string.Equals(e.ActorId, PlayerMeleeId, StringComparison.OrdinalIgnoreCase);
                    if (attackerIsPlayer && e.OtherId is not null && FindVisibleNpc(e.OtherId) is { } victim)
                    {
                        if (e.Kind == MeleeEventKind.Hit)
                            victim.Anim.Flinch();
                        if (!_netGuest)
                        {
                            _npcWorld.NotifyMeleeHit(victim.Id, _player.PlayerId, px, py, _map.Id, attackerArmed: false);
                            ReportMeleeCrime(victim);
                        }
                    }
                    else if (string.Equals(e.OtherId, PlayerMeleeId, StringComparison.OrdinalIgnoreCase) && e.Kind == MeleeEventKind.Hit)
                    {
                        _player.Anim.Flinch();
                    }
                    break;
                }

                case MeleeEventKind.KnockedOut:
                {
                    var isPlayer = string.Equals(e.ActorId, PlayerMeleeId, StringComparison.OrdinalIgnoreCase);
                    _events.Publish(new EntityUnconsciousEvent(
                        e.ActorId,
                        isPlayer ? _player.PlayerId : -1,
                        IsUnconscious: true,
                        _map.Id,
                        e.X,
                        e.Y,
                        e.OtherId));
                    if (!isPlayer && FindVisibleNpc(e.ActorId) is { } koNpc)
                    {
                        koNpc.ResetVelocity();
                        NpcMover.ClearPath(koNpc);
                        koNpc.IsMoving = false;
                        if (koNpc.IsSparring)
                            _events.Publish(new HudToast($"{koNpc.NameEn} knocked out!", "ui_badge"));
                    }
                    break;
                }

                case MeleeEventKind.WokeUp:
                {
                    var isPlayer = string.Equals(e.ActorId, PlayerMeleeId, StringComparison.OrdinalIgnoreCase);
                    _events.Publish(new EntityUnconsciousEvent(
                        e.ActorId,
                        isPlayer ? _player.PlayerId : -1,
                        IsUnconscious: false,
                        _map.Id,
                        e.X,
                        e.Y));
                    break;
                }

                case MeleeEventKind.GotUp:
                {
                    if (string.Equals(e.ActorId, PlayerMeleeId, StringComparison.OrdinalIgnoreCase))
                        _player.Anim.GetUp();
                    else if (FindVisibleNpc(e.ActorId) is { } upNpc)
                        upNpc.Anim.GetUp();
                    break;
                }
            }
        }
    }

    private void ReportMeleeCrime(Npc victim)
    {
        if (_police is null || !_police.Enabled || _mapLookup is null)
            return;
        if (victim.IsSparring || victim.IsMissionEnemy || victim.IsMissionAlly ||
            IsAquariumDefenseActive || IsEncounterActive || IsArenaMap(_map.Id))
            return;

        var kind = _police.IsLawEnforcement(victim) ? CrimeKind.BrawlOfficer : CrimeKind.Brawl;
        var cx = victim.X + Npc.BodyWidth * 0.5f;
        var cy = victim.Y + Npc.BodyHeight * 0.5f;
        _police.ReportCrime(_player.PlayerId, kind, _map.Id, cx, cy, _npcWorld, _mapLookup, victimNpcId: victim.Id);
    }

    /// <summary>
    /// An awake, standing NPC (or LAN player) within <paramref name="radius"/> of the player's feet: something melee
    /// can grab. With a cursor position, that person's body must also be under the cursor.
    /// </summary>
    private bool HasGrabbablePerson(float radius, float? cursorX, float? cursorY)
    {
        var px = _player.X + Player.BodyWidth * 0.5f;
        var py = _player.Y + Player.BodyHeight;
        var r2 = radius * radius;
        for (var i = 0; i < _npcs.Count; i++)
        {
            var n = _npcs[i];
            if (n.IsDead || n.OffStage || n.InBed || n.IsProneAlive || n.BeingCarried)
                continue;
            var dx = (n.X + Npc.BodyWidth * 0.5f) - px;
            var dy = (n.Y + Npc.BodyHeight) - py;
            if (dx * dx + dy * dy <= r2 && UnderCursor(n.X, n.Y, Npc.BodyWidth, Npc.BodyHeight, cursorX, cursorY))
                return true;
        }

        foreach (var rp in RemotePlayers)
        {
            if (!OnThisMap(rp) || rp.State is not { Health: > 0 } rs)
                continue;
            var dx = rs.X + Player.BodyWidth * 0.5f - px;
            var dy = rs.Y + Player.BodyHeight - py;
            if (dx * dx + dy * dy <= r2 && UnderCursor(rs.X, rs.Y, Player.BodyWidth, Player.BodyHeight, cursorX, cursorY))
                return true;
        }

        return false;
    }

    /// <summary>Cursor over a body's box (feet box plus the sprite's height above it, with a little slack).</summary>
    private static bool UnderCursor(float x, float y, float w, float h, float? cursorX, float? cursorY)
    {
        if (cursorX is not { } cx || cursorY is not { } cy)
            return true;
        const float Slack = 5f, SpriteAbove = 22f;
        return cx >= x - Slack && cx <= x + w + Slack && cy >= y - SpriteAbove && cy <= y + h + Slack;
    }

    private bool HasNearbyMeleeOpponent(float radius)
    {
        var px = _player.X + Player.BodyWidth * 0.5f;
        var py = _player.Y + Player.BodyHeight;
        var r2 = radius * radius;
        for (var i = 0; i < _npcs.Count; i++)
        {
            var n = _npcs[i];
            if (n.IsDead || n.OffStage || n.InBed)
                continue;
            if (!n.IsSparring && !n.FightingUnarmed && !n.Alerted)
                continue;
            var dx = (n.X + Npc.BodyWidth * 0.5f) - px;
            var dy = (n.Y + Npc.BodyHeight) - py;
            if (dx * dx + dy * dy <= r2)
                return true;
        }

        foreach (var rp in RemotePlayers)
        {
            if (!OnThisMap(rp) || rp.State is not { Health: > 0 })
                continue;
            var dx = (rp.X + Player.BodyWidth * 0.5f) - px;
            var dy = (rp.Y + Player.BodyHeight) - py;
            if (dx * dx + dy * dy <= r2)
                return true;
        }

        return false;
    }

    private Npc? FindVisibleNpc(string id)
    {
        for (var i = 0; i < _npcs.Count; i++)
        {
            if (string.Equals(_npcs[i].Id, id, StringComparison.OrdinalIgnoreCase))
                return _npcs[i];
        }

        return null;
    }

    private bool TryGetMeleePose(string actorId, Consciousness mind, Facing baseFacing, out MeleeBodyPose pose)
    {
        if (_netGuest && !string.Equals(actorId, PlayerMeleeId, StringComparison.OrdinalIgnoreCase))
        {
            if (_netNpcMelee.TryGetValue(actorId, out var rep))
            {
                pose = MeleePose.FromNet(in rep, baseFacing, _meleeFx.Clock);
                return pose.Active;
            }
        }

        if (_meleeSim.Get(actorId) is { } actor)
        {
            pose = MeleePose.Compute(actor.Fighter, mind, _meleeSim.Config.Daze, baseFacing, _meleeFx.Clock);
            return pose.Active;
        }

        if (mind.IsUnconscious || mind.IsGroggy || mind.Daze > 0.5f)
        {
            var dummy = new MeleeFighter { State = mind.IsUnconscious ? FighterState.Unconscious : FighterState.Idle };
            pose = MeleePose.Compute(dummy, mind, _meleeSim.Config.Daze, baseFacing, _meleeFx.Clock);
            return pose.Active;
        }

        pose = MeleeBodyPose.None(baseFacing);
        return false;
    }

    // ---- LAN melee sync & PvP --------------------------------------------------------------

    private void QueueNetMeleeEvent(in MeleeEvent e)
    {
        var actorIsLocalPlayer = string.Equals(e.ActorId, PlayerMeleeId, StringComparison.OrdinalIgnoreCase);
        var targetIsRemotePlayer = e.OtherId is not null &&
                                   e.OtherId.StartsWith("p:", StringComparison.OrdinalIgnoreCase) &&
                                   !string.Equals(e.OtherId, PlayerMeleeId, StringComparison.OrdinalIgnoreCase);
        var hostNpcVsRemote = !_netGuest && !e.ActorId.StartsWith("p:", StringComparison.OrdinalIgnoreCase) && targetIsRemotePlayer;

        if (!actorIsLocalPlayer && !hostNpcVsRemote)
            return;

        MeleeActionKind? kind = e.Kind switch
        {
            MeleeEventKind.Swing => MeleeActionKind.Swing,
            MeleeEventKind.Hit => MeleeActionKind.Hit,
            MeleeEventKind.Blocked => MeleeActionKind.Blocked,
            MeleeEventKind.Grabbed => MeleeActionKind.Grabbed,
            MeleeEventKind.Thrown => MeleeActionKind.Thrown,
            MeleeEventKind.Released => MeleeActionKind.Released,
            MeleeEventKind.BreakFree => MeleeActionKind.BreakFree,
            _ => null
        };
        if (kind is null)
            return;

        // Only send BreakFree when breaking out of a remote player (or as guest breaking out of host NPC)
        if (kind == MeleeActionKind.BreakFree && !targetIsRemotePlayer && !_netGuest)
            return;
        // Swing needs no target; all contact/grapple actions require a target
        if (kind != MeleeActionKind.Swing && string.IsNullOrEmpty(e.OtherId))
            return;

        var data = _meleeSim.Config.Move(e.Move);
        var knockdown = data.Knockdown;
        if (kind == MeleeActionKind.Hit && knockdown <= 0f && e.Move is MeleeMove.Hook or MeleeMove.Kick &&
            e.OtherId is not null && _meleeSim.Get(e.OtherId) is { } defActor)
        {
            var after = defActor.Mind.DazeFraction(_meleeSim.Config.Daze) + e.Daze / MathF.Max(1f, _meleeSim.Config.Daze.Max);
            if (after >= _meleeSim.Config.KnockdownDazeFraction)
                knockdown = _meleeSim.Config.PowerKnockdownSeconds;
        }

        var rearHold = _meleeSim.Get(e.ActorId)?.Fighter.RearHold == true;
        NetOutbox.Add(new MeleeActionMessage(
            SenderNetId: NetId,
            MapId: _map.Id,
            Kind: kind.Value,
            AttackerKey: ToMeleeNetKey(e.ActorId),
            TargetKey: e.OtherId is not null ? ToMeleeNetKey(e.OtherId) : "",
            Move: (byte)e.Move,
            X: e.X,
            Y: e.Y,
            DirX: e.DirX,
            DirY: e.DirY,
            Daze: e.Daze,
            Damage: e.Damage,
            Knockback: data.Knockback,
            Stagger: data.Stagger,
            Knockdown: knockdown,
            HitStop: data.HitStop,
            Trauma: e.Trauma,
            Result: (byte)e.Result,
            RearHold: rearHold));
    }

    /// <summary>Captures a periodic LAN melee pose snapshot for this player (and host NPCs on this map). Null if all idle.</summary>
    public MeleePoseSnapshotMessage? CaptureMeleePoseSnapshot()
    {
        var list = new List<MeleePoseNet>();

        var pState = _meleeSim.Get(PlayerMeleeId) is { } pa
            ? NetMeleeState.Capture(pa.Fighter, _player.Consciousness, _meleeSim.Config.Daze)
            : NetMeleeState.Empty;
        var pActive = !pState.IsIdleAndClear;
        if (pActive || _netPrevPlayerMeleeActive)
            list.Add(new MeleePoseNet(PlayerMeleeId, pState));
        _netPrevPlayerMeleeActive = pActive;

        if (!_netGuest)
        {
            var nowActive = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < _npcs.Count; i++)
            {
                var npc = _npcs[i];
                if (npc.IsDead)
                    continue;
                var st = _meleeSim.Get(npc.Id) is { } na
                    ? NetMeleeState.Capture(na.Fighter, npc.Consciousness, _meleeSim.Config.Daze)
                    : (npc.IsUnconscious || npc.Consciousness.IsGroggy || npc.Consciousness.Daze > 0.5f)
                        ? NetMeleeState.Capture(
                            new MeleeFighter { State = npc.IsUnconscious ? FighterState.Unconscious : FighterState.Idle },
                            npc.Consciousness,
                            _meleeSim.Config.Daze)
                        : NetMeleeState.Empty;

                if (!st.IsIdleAndClear)
                {
                    nowActive.Add(npc.Id);
                    list.Add(new MeleePoseNet("n:" + npc.Id, st));
                }
                else if (_netPrevActiveNpcs.Contains(npc.Id))
                {
                    list.Add(new MeleePoseNet("n:" + npc.Id, NetMeleeState.Empty));
                }
            }

            _netPrevActiveNpcs.Clear();
            foreach (var id in nowActive)
                _netPrevActiveNpcs.Add(id);
        }

        return list.Count > 0 ? new MeleePoseSnapshotMessage(NetId, _map.Id, list) : null;
    }

    /// <summary>Applies incoming replicated melee pose states for NPCs on this map (guest side).</summary>
    public void ApplyNetMeleePoseSnapshot(MeleePoseSnapshotMessage msg)
    {
        if (!string.Equals(msg.MapId, _map.Id, StringComparison.OrdinalIgnoreCase))
            return;
        for (var i = 0; i < msg.Entries.Count; i++)
        {
            var entry = msg.Entries[i];
            if (!entry.ActorKey.StartsWith("n:", StringComparison.OrdinalIgnoreCase))
                continue;
            var npcId = entry.ActorKey[2..];
            if (entry.State.IsIdleAndClear)
                _netNpcMelee.Remove(npcId);
            else
                _netNpcMelee[npcId] = entry.State;

            if (_netGuest && FindVisibleNpc(npcId) is { } npc)
            {
                npc.Consciousness.Set(
                    entry.State.DazeFraction * _meleeSim.Config.Daze.Max,
                    entry.State.IsUnconscious ? 5f : 0f,
                    entry.State.IsGroggy ? 3f : 0f);
            }
        }
    }

    /// <summary>
    /// Applies a LAN melee action received from another player (PvP strike/grab/throw/release/break-free,
    /// guest → host NPC melee, or observer FX replay). Returns true if it targeted a host-owned NPC on this map.
    /// </summary>
    public bool ApplyNetMeleeAction(MeleeActionMessage msg, out Npc? hitNpc)
    {
        hitNpc = null;
        if (!string.Equals(msg.MapId, _map.Id, StringComparison.OrdinalIgnoreCase))
            return false;
        if (msg.SenderNetId == NetId)
            return false;

        var attackerId = FromMeleeNetKey(msg.AttackerKey);
        var targetId = FromMeleeNetKey(msg.TargetKey);
        var move = Enum.IsDefined(typeof(MeleeMove), msg.Move) ? (MeleeMove)msg.Move : MeleeMove.None;
        var res = Enum.IsDefined(typeof(HitResult), msg.Result) ? (HitResult)msg.Result : HitResult.Hit;

        var targetsLocalPlayer = string.Equals(targetId, PlayerMeleeId, StringComparison.OrdinalIgnoreCase);
        var targetsHostNpc = !_netGuest && !string.IsNullOrEmpty(targetId) &&
                             !targetId.StartsWith("p:", StringComparison.OrdinalIgnoreCase) &&
                             FindVisibleNpc(targetId) is not null;

        if (targetsLocalPlayer || targetsHostNpc)
        {
            if (targetsHostNpc)
                hitNpc = FindVisibleNpc(targetId);

            switch (msg.Kind)
            {
                case MeleeActionKind.Hit:
                    _meleeSim.ApplyRemoteStrike(attackerId, targetId, move, msg.DirX, msg.DirY,
                        Math.Clamp(msg.Daze, 0f, 120f), Math.Clamp(msg.Damage, 0, 25),
                        Math.Clamp(msg.Knockback, 0f, 350f), Math.Clamp(msg.Stagger, 0f, 2f),
                        Math.Clamp(msg.Knockdown, 0f, 4f), Math.Clamp(msg.HitStop, 0f, 0.25f),
                        Math.Clamp(msg.Trauma, 0f, 0.5f), res);
                    break;
                case MeleeActionKind.Grabbed:
                    _meleeSim.ApplyRemoteGrab(attackerId, targetId, msg.DirX, msg.DirY, msg.RearHold);
                    break;
                case MeleeActionKind.Thrown:
                    _meleeSim.ApplyRemoteSlam(attackerId, targetId, move, msg.DirX, msg.DirY,
                        Math.Clamp(msg.Daze, 0f, 120f), Math.Clamp(msg.Damage, 0, 25),
                        Math.Clamp(msg.Knockdown, 0f, 4f), Math.Clamp(msg.Trauma, 0f, 0.5f));
                    break;
                case MeleeActionKind.Released:
                    _meleeSim.ApplyRemoteRelease(attackerId, targetId, msg.DirX, msg.DirY, shove: move == MeleeMove.Release);
                    break;
                case MeleeActionKind.BreakFree:
                    _meleeSim.ApplyRemoteBreakFree(attackerId, targetId, msg.DirX, msg.DirY);
                    break;
            }

            if (targetsHostNpc && hitNpc is not null &&
                msg.Kind is MeleeActionKind.Hit or MeleeActionKind.Grabbed or MeleeActionKind.Thrown)
            {
                var attackerSimId = NetProtocol.SimIdFor(msg.SenderNetId);
                var (ax, ay) = RemoteCenter(attackerSimId, msg.X, msg.Y);
                _npcWorld.NotifyMeleeHit(hitNpc.Id, attackerSimId, ax, ay, _map.Id, attackerArmed: false);
            }

            ProcessMeleeEvents(queueNet: false);
            SyncNpcMeleeLocks();
            _meleeSim.ClearEvents();
            return targetsHostNpc;
        }

        // Observer replay: show swing smears, impact bursts, block sparks, and grab/throw dust for nearby peers
        var fxKind = msg.Kind switch
        {
            MeleeActionKind.Swing => MeleeEventKind.Swing,
            MeleeActionKind.Hit => MeleeEventKind.Hit,
            MeleeActionKind.Blocked => MeleeEventKind.Blocked,
            MeleeActionKind.Grabbed => MeleeEventKind.Grabbed,
            MeleeActionKind.Thrown => MeleeEventKind.Thrown,
            MeleeActionKind.BreakFree => MeleeEventKind.BreakFree,
            _ => (MeleeEventKind?)null
        };
        if (fxKind is { } k)
        {
            _meleeFx.Handle([new MeleeEvent(k, attackerId, string.IsNullOrEmpty(targetId) ? null : targetId,
                move, msg.X, msg.Y, msg.DirX, msg.DirY, msg.Daze, msg.Damage, res, Trauma: 0f)]);
        }

        return false;
    }

    /// <summary>Y-sort bias for bodies lying on the ground (drawn under standing) or airborne (drawn above).</summary>
    private static float MeleeSortBias(in MeleeBodyPose pose) =>
        pose.Lying ? -14f : (pose.Z > 2f ? 12f : 0f);

    private void DrawMeleeGroundFx(SpriteBatch sb)
    {
        if (_meleePainter is null)
            return;
        _meleePainter.SetCamera(_camera.X, _camera.Y);
        _meleePainter.DrawGroundFx(sb, _meleeFx);
    }

    private void DrawMeleeAirFx(SpriteBatch sb)
    {
        if (_meleePainter is null)
            return;
        _meleePainter.SetCamera(_camera.X, _camera.Y);
        _meleePainter.DrawAirFx(sb, _meleeFx);
    }

    private HudState WithMeleeHud(HudState state)
    {
        var dazeFrac = _player.Consciousness.DazeFraction(_meleeSim.Config.Daze);
        var pa = _meleeSim.Get(PlayerMeleeId);
        var status = _player.IsUnconscious ? "KNOCKED OUT"
            : pa is { Fighter.State: FighterState.Clinch } ? "CLINCH"
            : pa is { Fighter.State: FighterState.Held } ? "HELD"
            : pa is { Fighter.State: FighterState.Guard } ? "GUARD"
            : _player.Consciousness.IsGroggy ? "GROGGY"
            : null;

        var respawnLeft = state.RespawnSecondsLeft;
        var respawnTotal = state.RespawnSecondsTotal;
        var respawnTitle = state.RespawnTitleEn;
        if (respawnLeft is null && _player.IsUnconscious)
        {
            respawnLeft = _player.Consciousness.KnockoutTimer;
            respawnTotal = _player.Consciousness.KnockoutDuration;
            respawnTitle = "KNOCKED OUT";
        }

        return state with
        {
            PlayerDazeFraction = dazeFrac,
            PlayerGroggy = _player.Consciousness.IsGroggy,
            PlayerUnconscious = _player.IsUnconscious,
            MeleeStatusEn = status,
            RespawnSecondsLeft = respawnLeft,
            RespawnSecondsTotal = respawnTotal,
            RespawnTitleEn = respawnTitle
        };
    }

    // ---- Debug console: spar ---------------------------------------------------------------

    public string SpawnSparringNpc(string mode = "brawler")
    {
        var key = (mode ?? "brawler").Trim().ToLowerInvariant();
        if (key == "clear")
        {
            var removed = 0;
            foreach (var n in _npcWorld.All.Where(n => n.IsSparring).ToList())
            {
                if (_npcWorld.RemoveDynamicNpc(n.Id))
                {
                    _meleeAiBrains.Remove(n.Id);
                    removed++;
                }
            }

            RefreshVisibleNpcs();
            return $"Removed {removed} sparring partner(s).";
        }

        var (fx, fy) = FacingVector(_player.Facing);
        var targetX = _player.X + Player.BodyWidth * 0.5f + fx * 26f;
        var targetY = _player.Y + Player.BodyHeight * 0.5f + fy * 26f;
        var ts = _map.TileSize;
        var nav = _npcWorld.NavCache.GetOrBuild(_map);
        var (tx, ty) = nav.ResolveWalkable((int)(targetX / ts), (int)(targetY / ts));

        _sparSeq++;
        var (name, sprite, role, panic, isPolice, hp) = key switch
        {
            "passive" or "dummy" => ("Sparring Dummy", "civilian_a", MeleeAiRole.Passive, PanicKind.Ignore, false, 140),
            "police" or "militia" => ("Sparring Officer", "militia_patrol", MeleeAiRole.PoliceSubdue, PanicKind.Fight, true, 100),
            _ => ("Sparring Partner", "civilian_b", MeleeAiRole.Sparring, PanicKind.Fight, false, 120)
        };

        var id = $"spar_{_sparSeq}";
        var place = new NpcPlace(_map.Id, tx, ty);
        var npc = new Npc(
            id,
            "",
            name,
            _map.Id,
            tx,
            ty,
            ts,
            "",
            "rust",
            panic: panic,
            maxHealth: hp,
            spriteId: sprite,
            tier: NpcTier.Regular,
            places: new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase) { ["ring"] = place },
            schedule: new[] { new ScheduleBlock(0, 24, "ring", NpcActivity.Idle) })
        {
            IsDynamic = true,
            IsSparring = true,
            IsPolice = isPolice,
            FightingUnarmed = true,
            WeaponHolstered = true,
            MeleeRole = role
        };

        npc.Facing = WalkAnim.FromDelta(-fx, -fy, Facing.South);
        _npcWorld.AddDynamicNpc(npc);
        if (role != MeleeAiRole.Passive)
            _npcWorld.NotifyMeleeHit(id, _player.PlayerId, _player.X + Player.BodyWidth * 0.5f, _player.Y + Player.BodyHeight * 0.5f, _map.Id, attackerArmed: false);
        RefreshVisibleNpcs();
        return $"Spawned {name} ({id}, {key}) at ({tx},{ty}).";
    }

    // ---- Screenshot harness: --melee <spec> ------------------------------------------------

    /// <summary>
    /// Harness: stages melee combat moves around (cx, cy) using the live <see cref="MeleeSim"/> and
    /// <see cref="MeleePainter"/> for visual verification screenshots.
    /// Specs: <c>showcase</c> (6-move gallery), <c>strike</c>, <c>kick</c>, <c>guard</c>, <c>clinch</c>, <c>suplex</c>, <c>throw</c>, <c>ko</c>.
    /// </summary>
    public bool DebugStageMelee(string spec, float cx, float cy)
    {
        var key = (spec ?? "showcase").Trim().ToLowerInvariant();
        _meleeSim.Reset();
        _meleeFx.Reset();
        _combat.Equip(null);

        if (key == "showcase")
        {
            StageMeleeShowcase(cx, cy);
            return true;
        }

        // Single-pair live simulation right around (cx, cy)
        _player.SetPosition(cx - 8f - Player.BodyWidth * 0.5f, cy - Player.BodyHeight);
        _player.SetFacing(Facing.East);
        var opp = SpawnHarnessFighter("harness_opp", "civilian_b", cx + 6f, cy, Facing.West);

        switch (key)
        {
            case "strike":
                RunLiveMeleePair(opp, t => new MeleeInput(Attack: t < 0.02f, AimX: 1f), _ => default, 0.11f);
                return true;
            case "kick":
                _player.SetPosition(cx - 11f - Player.BodyWidth * 0.5f, cy - Player.BodyHeight);
                opp.X = cx + 9f - Npc.BodyWidth * 0.5f;
                RunLiveMeleePair(opp, t => new MeleeInput(Attack: t < 0.02f, MoveX: 1f, AimX: 1f), _ => default, 0.24f);
                return true;
            case "guard":
                RunLiveMeleePair(opp,
                    t => new MeleeInput(Attack: t is >= 0.04f and < 0.06f, AimX: 1f),
                    _ => new MeleeInput(Guard: true, AimX: -1f),
                    0.16f);
                return true;
            case "clinch":
                RunLiveMeleePair(opp, t => new MeleeInput(Grab: t < 0.02f, AimX: 1f), _ => default, 0.25f);
                return true;
            case "suplex":
                RunLiveMeleePair(opp,
                    t => t < 0.02f ? new MeleeInput(Grab: true, AimX: 1f)
                        : t is >= 0.25f and < 0.27f ? new MeleeInput(Grab: true, AimX: 1f)
                        : default,
                    _ => default,
                    0.78f);
                return true;
            case "throw":
                RunLiveMeleePair(opp,
                    t => t < 0.02f ? new MeleeInput(Grab: true, AimX: 1f)
                        : t is >= 0.25f and < 0.27f ? new MeleeInput(Grab: true, MoveX: -1f, AimX: 1f)
                        : default,
                    _ => default,
                    0.65f);
                return true;
            case "ko":
                opp.Consciousness.AddDaze(120f, _meleeSim.Config.Daze);
                RunLiveMeleePair(opp, _ => default, _ => default, 0.15f);
                return true;
            default:
                return false;
        }
    }

    private void StageMeleeShowcase(float cx, float cy)
    {
        // Hide the local player off-camera so the 6 clean staged fighter pairs read clearly in a 3x2 grid.
        _player.SetPosition(-200f, -200f);

        // Top row (left -> right): 1. Hook strike + hit burst, 2. Kick + dust, 3. Guard block + sky sparks
        // Bottom row (left -> right): 4. Clinch hold, 5. Suplex mid-air arch, 6. KO'd body with orbiting stars + standing victor
        var cols = new[] { cx - 96f, cx, cx + 96f };
        var rows = new[] { cy - 36f, cy + 36f };

        // 1. Hook strike connecting with hit burst + motion smear
        var a1 = SpawnHarnessFighter("sc_a1", LocalPlayerSpriteId, cols[0] - 9f, rows[0], Facing.East);
        var b1 = SpawnHarnessFighter("sc_b1", "civilian_b", cols[0] + 9f, rows[0], Facing.West);
        b1.Consciousness.AddDaze(45f, _meleeSim.Config.Daze);
        var fa1 = SyncRaw(a1, 1f, 0f).Fighter;
        fa1.State = FighterState.Active;
        fa1.Move = MeleeMove.Hook;
        fa1.DirX = 1f;
        fa1.DirY = 0f;
        fa1.Length = 0.08f;
        fa1.Timer = 0.04f;
        var fb1 = SyncRaw(b1, -1f, 0f).Fighter;
        fb1.State = FighterState.Stagger;
        fb1.DirX = 1f;
        fb1.DirY = 0f;
        fb1.Length = 0.45f;
        fb1.Timer = 0.35f;
        _meleeFx.Handle([
            new MeleeEvent(MeleeEventKind.Swing, a1.Id, b1.Id, MeleeMove.Hook, cols[0] - 8f, rows[0], 1f, 0f),
            new MeleeEvent(MeleeEventKind.Hit, a1.Id, b1.Id, MeleeMove.Hook, cols[0] + 1f, rows[0], 1f, 0f, Result: HitResult.Counter)
        ]);

        // 2. Kick landing with dust ring
        var a2 = SpawnHarnessFighter("sc_a2", "militia_patrol", cols[1] - 11f, rows[0], Facing.East);
        var b2 = SpawnHarnessFighter("sc_b2", "civilian_c", cols[1] + 11f, rows[0], Facing.West);
        b2.Consciousness.AddDaze(68f, _meleeSim.Config.Daze);
        var fa2 = SyncRaw(a2, 1f, 0f).Fighter;
        fa2.State = FighterState.Active;
        fa2.Move = MeleeMove.Kick;
        fa2.DirX = 1f;
        fa2.DirY = 0f;
        fa2.Length = 0.08f;
        fa2.Timer = 0.04f;
        var fb2 = SyncRaw(b2, -1f, 0f).Fighter;
        fb2.State = FighterState.Stagger;
        fb2.DirX = 1f;
        fb2.DirY = 0f;
        fb2.Length = 0.42f;
        fb2.Timer = 0.30f;
        _meleeFx.Handle([
            new MeleeEvent(MeleeEventKind.Swing, a2.Id, b2.Id, MeleeMove.Kick, cols[1] - 9f, rows[0], 1f, 0f),
            new MeleeEvent(MeleeEventKind.Hit, a2.Id, b2.Id, MeleeMove.Kick, cols[1] + 1f, rows[0], 1f, 0f)
        ]);

        // 3. Guard blocking a cross with blue sparks
        var a3 = SpawnHarnessFighter("sc_a3", "civilian_a", cols[2] - 9f, rows[0], Facing.East);
        var b3 = SpawnHarnessFighter("sc_b3", LocalPlayerSpriteId, cols[2] + 9f, rows[0], Facing.West);
        var fa3 = SyncRaw(a3, 1f, 0f).Fighter;
        fa3.State = FighterState.Active;
        fa3.Move = MeleeMove.Cross;
        fa3.DirX = 1f;
        fa3.DirY = 0f;
        fa3.Length = 0.07f;
        fa3.Timer = 0.04f;
        var fb3 = SyncRaw(b3, -1f, 0f).Fighter;
        fb3.State = FighterState.Guard;
        fb3.DirX = -1f;
        fb3.DirY = 0f;
        _meleeFx.Handle([
            new MeleeEvent(MeleeEventKind.Blocked, a3.Id, b3.Id, MeleeMove.Cross, cols[2] + 1f, rows[0], 1f, 0f, Result: HitResult.Blocked)
        ]);

        // 4. Clinch hold with wrapped arms and struggle meter
        var a4 = SpawnHarnessFighter("sc_a4", "militia_patrol", cols[0] - 5f, rows[1], Facing.East);
        var b4 = SpawnHarnessFighter("sc_b4", "civilian_b", cols[0] + 4f, rows[1], Facing.West);
        var fa4 = SyncRaw(a4, 1f, 0f).Fighter;
        fa4.State = FighterState.Clinch;
        fa4.HoldingId = b4.Id;
        fa4.DirX = 1f;
        fa4.DirY = 0f;
        var fb4 = SyncRaw(b4, -1f, 0f).Fighter;
        fb4.State = FighterState.Held;
        fb4.HeldById = a4.Id;
        fb4.Escape = 0.55f;

        // 5. Suplex mid-air arch over the thrower
        var a5 = SpawnHarnessFighter("sc_a5", LocalPlayerSpriteId, cols[1] + 2f, rows[1], Facing.East);
        var b5 = SpawnHarnessFighter("sc_b5", "civilian_c", cols[1] - 4f, rows[1] - 2f, Facing.West);
        var fa5 = SyncRaw(a5, 1f, 0f).Fighter;
        fa5.State = FighterState.Active;
        fa5.Move = MeleeMove.Suplex;
        fa5.DirX = 1f;
        fa5.DirY = 0f;
        fa5.Length = 0.1f;
        fa5.Timer = 0.05f;
        var fb5 = SyncRaw(b5, -1f, 0f).Fighter;
        fb5.State = FighterState.Airborne;
        fb5.Z = 18f;
        fb5.Angle = -2.4f;
        _meleeFx.Handle([new MeleeEvent(MeleeEventKind.Thrown, a5.Id, b5.Id, MeleeMove.Suplex, cols[1], rows[1], 1f, 0f)]);

        // 6. Knocked-out body lying with orbiting stars + standing victor
        var a6 = SpawnHarnessFighter("sc_a6", LocalPlayerSpriteId, cols[2] - 14f, rows[1], Facing.East);
        var b6 = SpawnHarnessFighter("sc_b6", "civilian_b", cols[2] + 6f, rows[1], Facing.West);
        SyncRaw(a6, 1f, 0f);
        b6.Consciousness.KnockOut(10f, _meleeSim.Config.Daze);
        var fb6 = SyncRaw(b6, -1f, 0f).Fighter;
        fb6.State = FighterState.Unconscious;
        fb6.LieDir = 1;
        fb6.Angle = MathF.PI * 0.5f;
        _meleeFx.Handle([new MeleeEvent(MeleeEventKind.KnockedOut, b6.Id, a6.Id, MeleeMove.Hook, cols[2] + 6f, rows[1], 1f, 0f)]);

        _meleeFx.Update(0.03f);
        RefreshVisibleNpcs();
    }

    private Npc SpawnHarnessFighter(string id, string spriteId, float footX, float footY, Facing facing)
    {
        var npc = new Npc(id, "", id, _map.Id, 0, 0, _map.TileSize, "", "steel", spriteId: spriteId)
        {
            IsDynamic = true,
            IsSparring = true
        };
        npc.X = footX - Npc.BodyWidth * 0.5f;
        npc.Y = footY - Npc.BodyHeight;
        npc.Facing = facing;
        _npcWorld.AddDynamicNpc(npc);
        return npc;
    }

    private MeleeActor SyncRaw(Npc npc, float faceX, float faceY) =>
        _meleeSim.SyncActor(npc.Id, npc.Consciousness, npc.Health,
            npc.X + Npc.BodyWidth * 0.5f, npc.Y + Npc.BodyHeight, faceX, faceY, default);

    private void RunLiveMeleePair(
        Npc opp,
        Func<float, MeleeInput> playerInputAt,
        Func<float, MeleeInput> oppInputAt,
        float seconds)
    {
        RefreshVisibleNpcs();
        const float dt = 1f / 60f;
        for (var t = 0f; t < seconds; t += dt)
        {
            var pi = playerInputAt(t);
            var oi = oppInputAt(t);
            var (pfx, pfy) = FacingVector(_player.Facing);
            var (ofx, ofy) = FacingVector(opp.Facing);
            _meleeSim.BeginFrame();
            _meleeSim.SyncActor(PlayerMeleeId, _player.Consciousness, _player.Health,
                _player.X + Player.BodyWidth * 0.5f, _player.Y + Player.BodyHeight, pfx, pfy, in pi, _player.PlayerId);
            _meleeSim.SyncActor(opp.Id, opp.Consciousness, opp.Health,
                opp.X + Npc.BodyWidth * 0.5f, opp.Y + Npc.BodyHeight, ofx, ofy, in oi);
            _meleeSim.Step(dt, _meleeWorld!);
            SyncMeleeFacing();
            _meleeFx.Handle(_meleeSim.Events);
            _meleeSim.ClearEvents();
            _meleeFx.Update(dt);
        }
    }

    private static (float X, float Y) FacingVector(Facing f) => f switch
    {
        Facing.North => (0f, -1f),
        Facing.East => (1f, 0f),
        Facing.West => (-1f, 0f),
        _ => (0f, 1f)
    };

    private sealed class SceneMeleeWorld : IMeleeWorld
    {
        private readonly WorldScene _scene;
        public SceneMeleeWorld(WorldScene scene) => _scene = scene;

        public float Move(MeleeActor actor, float dx, float dy)
        {
            if (actor.IsRemote)
                return 0f;

            if (string.Equals(actor.Id, _scene.PlayerMeleeId, StringComparison.OrdinalIgnoreCase))
            {
                var moved = _scene._player.PushDistance(_scene._map, dx, dy);
                actor.X = _scene._player.X + Player.BodyWidth * 0.5f;
                actor.Y = _scene._player.Y + Player.BodyHeight;
                return moved;
            }

            var npc = _scene.FindVisibleNpc(actor.Id);
            if (npc is null)
                return 0f;
            var bx = npc.X;
            var by = npc.Y;
            var x = bx;
            var y = by;
            Collision.Move(_scene._map, ref x, ref y, Npc.BodyWidth, Npc.BodyHeight, dx, dy);
            npc.X = x;
            npc.Y = y;
            actor.X = x + Npc.BodyWidth * 0.5f;
            actor.Y = y + Npc.BodyHeight;
            var mx = x - bx;
            var my = y - by;
            return MathF.Sqrt(mx * mx + my * my);
        }

        public bool Blocked(float x0, float y0, float x1, float y1)
        {
            var dx = x1 - x0;
            var dy = y1 - y0;
            var dist = MathF.Sqrt(dx * dx + dy * dy);
            var steps = Math.Max(1, (int)MathF.Ceiling(dist / 4f));
            var ts = _scene._map.TileSize;
            for (var i = 1; i < steps; i++)
            {
                var t = i / (float)steps;
                var tx = (int)MathF.Floor((x0 + dx * t) / ts);
                var ty = (int)MathF.Floor((y0 + dy * t) / ts);
                if (_scene._map.IsBlocked(tx, ty))
                    return true;
            }

            return false;
        }

        public bool CanHit(MeleeActor attacker, MeleeActor target)
        {
            if (target.IsPlayer)
                return !target.Health.IsDead;

            var targetNpc = _scene.FindVisibleNpc(target.Id);
            if (targetNpc is null || targetNpc.IsDead || targetNpc.OffStage || targetNpc.InBed)
                return false;
            if (attacker.IsPlayer && targetNpc.IsMissionAlly)
                return false;
            if (!attacker.IsPlayer)
            {
                var attackerNpc = _scene.FindVisibleNpc(attacker.Id);
                if (attackerNpc is { IsPolice: true } && targetNpc.IsPolice)
                    return false;
            }

            return true;
        }
    }
}
