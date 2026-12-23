using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Rendering.Fx;
using OpenSandbox2D.Story;
using OpenSandbox2D.Throwing;
using OpenSandbox2D.Ui;
using OpenSandbox2D.World;
using OpenSandbox2D.World.Critters;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Grab and throw anything: lift loose map props, dropped items, live chickens, or downed/dead bodies,
/// carry them overhead in 3/4 view (slowed by weight via <see cref="CarryLoad.HeldScale"/>), aim a pseudo-3D
/// parabolic arc, and throw them with wall bounce, blunt damage, knockback, knockdown, breakable shatter
/// debris/drops, animal flee+complaints, and NPC throws.
/// Apartment player-placed furniture (<c>_decor.Placed</c>) is intentionally excluded so paid saved home
/// layouts stay managed by Decorate mode (<c>[F]</c>); static map props restore on map reload.
/// </summary>
public sealed partial class WorldScene
{
    private readonly ThrowableCatalog _throwables;
    private readonly List<ThrownObject> _thrown = new();
    private readonly List<BrokenPiece> _brokenPieces = new();
    private readonly List<CritterCaption> _critterCaptions = new();
    private readonly List<ThrowImpact> _throwImpacts = new();
    private readonly List<ThrowTarget> _throwTargets = new();
    private readonly HashSet<MapProp> _liftedProps = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, float> _npcThrowCooldown = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, float> _npcThrowWindup = new(StringComparer.OrdinalIgnoreCase);
    private readonly Random _throwRng = new(43);
    private readonly PixelFont _throwFont;
    private int _nextThrownId = 1;
    private string? _nearbyGrabLabel;

    private static readonly string[] ChickenComplaints = { "SQUAWK!", "BAWK!", "CLUCK!" };

    private sealed class BrokenPiece
    {
        public float X, Y;
        public int W, H;
        public Color Color;
        public float Life, MaxLife;
    }

    private sealed class CritterCaption
    {
        public int CritterId;
        public float X, Y;
        public string Text = "SQUAWK!";
        public float Life;
    }

    private enum CandidateKind { RestingThrown, Prop, Pickup, Critter, Body }

    private readonly record struct GrabCandidate(
        CandidateKind Kind,
        ThrowableDef Def,
        string Label,
        ThrownObject? Thrown = null,
        MapProp? Prop = null,
        WorldPickup? Pickup = null,
        Critter? Critter = null,
        Npc? Npc = null);

    public bool IsPlayerCarrying => HeldByPlayer(_player.PlayerId) is not null;
    public float HeldCarryWeight => HeldByPlayer(_player.PlayerId)?.Def.Weight ?? 0f;
    public IReadOnlyList<ThrownObject> ActiveThrownObjects => _thrown;

    private ThrownObject? HeldByPlayer(int playerId)
    {
        for (var i = 0; i < _thrown.Count; i++)
        {
            var o = _thrown[i];
            if (o.Phase == ThrowPhase.Held && o.HolderPlayerId == playerId)
                return o;
        }

        return null;
    }

    private ThrownObject? HeldByNpc(string npcId)
    {
        for (var i = 0; i < _thrown.Count; i++)
        {
            var o = _thrown[i];
            if (o.Phase == ThrowPhase.Held && string.Equals(o.HolderNpcId, npcId, StringComparison.OrdinalIgnoreCase))
                return o;
        }

        return null;
    }

    /// <summary>Gently drops whatever the player holds (entering modals, sleeping, dying, detention).</summary>
    private void DropPlayerHeldIfAny()
    {
        if (HeldByPlayer(_player.PlayerId) is { } held)
            SetDownHeld(held, _player.X + Player.BodyWidth * 0.5f, _player.Y + Player.BodyHeight, _player.Facing);
    }

    /// <summary>
    /// Runs once per free-roam frame: handles grab/set-down/throw input, advances held &amp; airborne objects,
    /// resolves impacts/breaks/landings, and ticks NPC throwing AI. Returns true when <paramref name="intent"/>
    /// click was consumed by a throw.
    /// </summary>
    private bool UpdateThrowing(in PlayerIntent intent, float dt)
    {
        var consumedClick = false;
        if (_throwables.All.Count == 0)
            return false;

        var playerDown = _player.Health.IsDead || IsPlayerDowned || IsEncounterPlayerDown ||
                         (IsAquariumDefenseActive && _defense.IsPlayerRespawning);
        if (playerDown)
            DropPlayerHeldIfAny();

        // Right mouse also drives melee's grab; when that took an awake person this frame, don't lift as well.
        var grabPressed = intent.Grab && !_meleeConsumedGrab;
        if (!playerDown && !IsArenaMatchActive && _cutscene is not { Active: true })
        {
            var held = HeldByPlayer(intent.PlayerId);
            if (held is not null)
            {
                if (grabPressed || intent.Undo)
                {
                    SetDownHeld(held, _player.X + Player.BodyWidth * 0.5f, _player.Y + Player.BodyHeight, _player.Facing);
                }
                else if (intent.Click)
                {
                    ThrowHeldByPlayer(held, intent);
                    consumedClick = true;
                }
            }
            else if (grabPressed)
            {
                TryLiftForPlayer(intent.PlayerId);
            }
        }

        SyncHeldPositions(dt);
        StepMovingThrownObjects(dt);
        if (!_netGuest && !IsArenaMatchActive && _cutscene is not { Active: true })
            UpdateNpcThrowing(dt);

        UpdateBrokenPieces(dt);
        UpdateCritterCaptions(dt);
        RefreshNearbyGrabLabel();
        return consumedClick;
    }

    private void RefreshNearbyGrabLabel()
    {
        _nearbyGrabLabel = null;
        if (IsPlayerCarrying || IsArenaMatchActive || _throwables.All.Count == 0)
            return;
        if (FindBestGrabCandidate(_player.X + Player.BodyWidth * 0.5f, _player.Y + Player.BodyHeight * 0.65f,
                _player.Facing, includeProps: true, includeBodies: true, includeCritters: true) is { } best)
            _nearbyGrabLabel = best.Thing.Label;
    }

    private bool TryLiftForPlayer(int playerId)
    {
        var cx = _player.X + Player.BodyWidth * 0.5f;
        var cy = _player.Y + Player.BodyHeight * 0.65f;
        if (FindBestGrabCandidate(cx, cy, _player.Facing, includeProps: true, includeBodies: true, includeCritters: true) is not { } pick)
            return false;
        if (!TryClaimForLift(pick.Thing, out var claimKey, out var objectId))
            return false;   // LAN host: someone else holds it already

        var obj = MaterializeCandidate(pick.Thing);
        if (obj is null)
            return false;
        obj.Hold(playerId, null);
        AnnounceThrowHold(obj, pick.Thing, claimKey, objectId, holderNpcId: "");
        PositionHeldOverActor(obj, _player.X + Player.BodyWidth * 0.5f, _player.Y + Player.BodyHeight, _player.Facing, 0f);
        _player.Anim.Reach();
        PlayThrowSfx(obj.Def.LiftSfx, obj.X, 0.85f);
        return true;
    }

    private void ThrowHeldByPlayer(ThrownObject held, in PlayerIntent intent)
    {
        var tuning = _throwables.Tuning;
        var (fx, fy) = FacingVector(_player.Facing);
        var fromX = _player.X + Player.BodyWidth * 0.5f;
        var fromY = _player.Y + Player.BodyHeight;
        var aimX = intent.PointerActive ? intent.AimX : fromX + fx * ThrowPhysics.MaxRange(held.Def.Weight, tuning) * 0.8f;
        var aimY = intent.PointerActive ? intent.AimY : fromY + fy * ThrowPhysics.MaxRange(held.Def.Weight, tuning) * 0.8f;

        held.X = fromX;
        held.Y = fromY;
        held.Z = tuning.HoldHeight;
        var launch = ThrowPhysics.Aim(fromX, fromY, tuning.HoldHeight, aimX, aimY, held.Def.Weight, tuning, fx, fy);
        var spin = SpinFor(held, launch.Vx);
        held.Release(launch, spin);
        AnnounceThrowLaunch(held);
        _player.Anim.Reach();
        PlayThrowSfx(held.Def.ThrowSfx, fromX, 0.9f);
        if (launch.Range > 1f)
        {
            var dx = (launch.LandX - fromX) / launch.Range;
            var dy = (launch.LandY - fromY) / launch.Range;
            _combat.Fx.Camera.Kick(dx, dy, Math.Clamp(held.Def.Weight * 0.12f, 0.8f, 2.2f));
        }
    }

    private void SetDownHeld(ThrownObject held, float footX, float footY, Facing facing)
    {
        var (fx, fy) = FacingVector(facing);
        var tx = footX + fx * 11f;
        var ty = footY + fy * 8f;
        if (IsThrowSolid(tx, ty))
        {
            tx = footX;
            ty = footY;
        }

        held.X = tx;
        held.Y = ty;
        held.SetDown();
        PlayThrowSfx(held.Def.LandSfx, tx, 0.65f);
        AnnounceThrowSettle(held, RestKindFor(held), tx, ty);
        SettleRestingObject(held, wasThrown: false);
    }

    private LiftCandidate<GrabCandidate>? FindBestGrabCandidate(
        float px,
        float py,
        Facing facing,
        bool includeProps,
        bool includeBodies,
        bool includeCritters,
        string? excludeNpcId = null)
    {
        var tuning = _throwables.Tuning;
        var (fx, fy) = FacingVector(facing);
        var candidates = new List<LiftCandidate<GrabCandidate>>(16);

        // 1. Existing loose resting throwables (previously lifted/thrown or console-spawned props).
        foreach (var o in _thrown)
        {
            if (o.Phase != ThrowPhase.Resting)
                continue;
            candidates.Add(new LiftCandidate<GrabCandidate>(
                new GrabCandidate(CandidateKind.RestingThrown, o.Def, DisplayNameFor(o), Thrown: o),
                o.X, o.Y));
        }

        // 2. Dropped non-cash pickups on the ground.
        foreach (var p in _pickups)
        {
            if (!p.Alive || p.IsCash || !p.Landed)
                continue;
            if (_throwables.ForItem(p.ItemId) is not { } def)
                continue;
            var name = _items.GetOrFallback(p.ItemId).NameEn;
            candidates.Add(new LiftCandidate<GrabCandidate>(
                new GrabCandidate(CandidateKind.Pickup, def, name, Pickup: p),
                p.X + 3f, p.Y + 4f));
        }

        // 3. Live small animals (chickens).
        if (includeCritters && _flock is { } flock && _throwables.Critter is { } critterDef)
        {
            var ts = _map.TileSize;
            foreach (var c in flock.Critters)
            {
                if (!c.Alive)
                    continue;
                candidates.Add(new LiftCandidate<GrabCandidate>(
                    new GrabCandidate(CandidateKind.Critter, critterDef, "Chicken", Critter: c),
                    c.X * ts, c.Y * ts));
            }
        }

        // 4. Carryable bodies (dead, unconscious, or knocked flat NPCs).
        if (includeBodies && _throwables.Body is { } bodyDef)
        {
            foreach (var npc in _npcs)
            {
                if (!npc.IsCarryableBody)
                    continue;
                if (excludeNpcId is not null && string.Equals(npc.Id, excludeNpcId, StringComparison.OrdinalIgnoreCase))
                    continue;
                var label = string.IsNullOrWhiteSpace(npc.NameEn) ? "Body" : npc.NameEn;
                candidates.Add(new LiftCandidate<GrabCandidate>(
                    new GrabCandidate(CandidateKind.Body, bodyDef, label, Npc: npc),
                    npc.X + Npc.BodyWidth * 0.5f, npc.Y + Npc.BodyHeight));
            }
        }

        // 5. Loose static map props (excluding apartment _decor.Placed, story/readable/vendor/usable props).
        if (includeProps)
        {
            foreach (var prop in _map.Objects)
            {
                if (prop.Flat || prop.Readable || !string.IsNullOrEmpty(prop.Use) || _liftedProps.Contains(prop))
                    continue;
                var id = EffectivePropId(prop.PropId);
                if (_vendors is not null && _vendors.TryGetForProp(id, out _))
                    continue;
                if (id is BlackjackTableProp or RouletteTableProp or SlotMachineProp)
                    continue;
                if (_throwables.ForProp(id) is not { } def)
                    continue;
                candidates.Add(new LiftCandidate<GrabCandidate>(
                    new GrabCandidate(CandidateKind.Prop, def, FriendlyPropName(id), Prop: prop),
                    prop.X, prop.Y));
            }
        }

        return ThrowRules.PickNearest(candidates, px, py, fx, fy, tuning.Reach);
    }

    private ThrownObject? MaterializeCandidate(in GrabCandidate c)
    {
        switch (c.Kind)
        {
            case CandidateKind.RestingThrown:
                return c.Thrown;

            case CandidateKind.Prop when c.Prop is { } prop:
            {
                _liftedProps.Add(prop);
                RebuildMapObjectsAfterLift();
                var id = EffectivePropId(prop.PropId);
                var obj = new ThrownObject(_nextThrownId++, c.Def, ThrowSource.Prop, id)
                {
                    X = prop.X,
                    Y = prop.Y,
                    Variant = prop.FlipX ? "flip" : ""
                };
                _thrown.Add(obj);
                return obj;
            }

            case CandidateKind.Pickup when c.Pickup is { } pickup:
            {
                pickup.Alive = false;
                var obj = new ThrownObject(_nextThrownId++, c.Def, ThrowSource.Item, pickup.ItemId)
                {
                    X = pickup.X + 3f,
                    Y = pickup.Y + 4f,
                    Count = pickup.Count
                };
                _thrown.Add(obj);
                return obj;
            }

            case CandidateKind.Critter when c.Critter is { } critter && _flock is not null:
            {
                if (_flock.TakeById(critter.Id) is null)
                    return null;
                var ts = _map.TileSize;
                Feathers(critter.X * ts, critter.Y * ts, 6, critter.Variant);
                var obj = new ThrownObject(_nextThrownId++, c.Def, ThrowSource.Critter, critter.Id.ToString())
                {
                    X = critter.X * ts,
                    Y = critter.Y * ts,
                    Variant = critter.Variant
                };
                _thrown.Add(obj);
                return obj;
            }

            case CandidateKind.Body when c.Npc is { } npc:
            {
                npc.BeingCarried = true;
                npc.ResetVelocity();
                var obj = new ThrownObject(_nextThrownId++, c.Def, ThrowSource.Body, npc.Id)
                {
                    X = npc.X + Npc.BodyWidth * 0.5f,
                    Y = npc.Y + Npc.BodyHeight,
                    Variant = npc.SpriteId
                };
                _thrown.Add(obj);
                return obj;
            }

            default:
                return null;
        }
    }

    private void RebuildMapObjectsAfterLift()
    {
        var remaining = new List<MapProp>(_map.Objects.Count);
        var boxes = new List<WorldSolidBox>(_map.Objects.Count);
        foreach (var o in _map.Objects)
        {
            if (_liftedProps.Contains(o))
                continue;
            remaining.Add(o);
            if (o.Solid)
                boxes.Add(MapLoader.SolidBoxFor(o.PropId, o.X, o.Y, _props.Defs));
        }

        _map.ReplaceObjects(remaining, boxes);
        _npcWorld.InvalidateMapNav(_map.Id);
        BakeLights();
    }

    /// <summary>A prop this visit has lifted, matched by id and spot (a story swap builds fresh instances).</summary>
    private bool IsLiftedProp(MapProp prop)
    {
        foreach (var lifted in _liftedProps)
        {
            if (string.Equals(lifted.PropId, prop.PropId, StringComparison.OrdinalIgnoreCase) &&
                MathF.Abs(lifted.X - prop.X) < 0.5f && MathF.Abs(lifted.Y - prop.Y) < 0.5f)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Leaving the map: every lifted prop goes back where it stood. The map object is cached between visits, so
    /// without this a thrown chair would stay gone for the rest of the session.
    /// </summary>
    private void RestoreLiftedProps()
    {
        if (_liftedProps.Count == 0)
            return;
        var objects = new List<MapProp>(_map.Objects);
        foreach (var lifted in _liftedProps)
        {
            if (!objects.Any(o => ReferenceEquals(o, lifted) ||
                                  (string.Equals(o.PropId, lifted.PropId, StringComparison.OrdinalIgnoreCase) &&
                                   MathF.Abs(o.X - lifted.X) < 0.5f && MathF.Abs(o.Y - lifted.Y) < 0.5f)))
                objects.Add(lifted);
        }

        _liftedProps.Clear();
        var boxes = new List<WorldSolidBox>(objects.Count);
        foreach (var o in objects)
        {
            if (o.Solid)
                boxes.Add(MapLoader.SolidBoxFor(o.PropId, o.X, o.Y, _props.Defs));
        }

        _map.ReplaceObjects(objects, boxes);
        _npcWorld.InvalidateMapNav(_map.Id);
    }

    private List<ThrownObject>? _wokeWhileCarried;
    private List<ThrownObject>? _wokeOnGuest;

    private void SyncHeldPositions(float dt)
    {
        _wokeWhileCarried?.Clear();
        for (var i = 0; i < _thrown.Count; i++)
        {
            var o = _thrown[i];
            if (o.Phase != ThrowPhase.Held)
                continue;
            o.Age += dt;

            if (o.NetMirror)
            {
                if (SyncMirrorHeld(o))
                    continue;
            }
            else if (o.HolderPlayerId == _player.PlayerId)
            {
                var bob = _player.IsMoving ? ((_player.AnimFrame & 1) == 1 ? 1f : 0f) : 0f;
                PositionHeldOverActor(o, _player.X + Player.BodyWidth * 0.5f, _player.Y + Player.BodyHeight, _player.Facing, bob);
            }
            else if (o.HolderNpcId is { } holderId)
            {
                var npc = _npcs.FirstOrDefault(n => string.Equals(n.Id, holderId, StringComparison.OrdinalIgnoreCase));
                if (npc is null || npc.IsDead || npc.IsProneAlive || npc.BeingCarried)
                {
                    // Holder went down: drop what they held.
                    o.SetDown();
                    AnnounceThrowSettle(o, RestKindFor(o), o.X, o.Y);
                    SettleRestingObject(o, wasThrown: false);
                    continue;
                }

                var bob = npc.IsMoving ? ((npc.Anim.Phase & 1) == 1 ? 1f : 0f) : 0f;
                PositionHeldOverActor(o, npc.X + Npc.BodyWidth * 0.5f, npc.Y + Npc.BodyHeight, npc.Facing, bob);
            }

            if (o.Source == ThrowSource.Body && FindNpcForBody(o.Key) is { } carried)
            {
                carried.X = o.X - Npc.BodyWidth * 0.5f;
                carried.Y = o.Y - Npc.BodyHeight;
                // Came round on the player's shoulder (melee knockout ran out): they wriggle free. The host decides
                // that for everyone (a guest's copy of the NPC is the host's), and tells a guest carrying them.
                var awake = !carried.IsDead && !carried.IsUnconscious && carried.KnockdownTimer <= 0f;
                if (awake && o.HolderPlayerId == _player.PlayerId && !o.NetMirror && !_netGuest)
                    (_wokeWhileCarried ??= new List<ThrownObject>()).Add(o);
                else if (awake && o.NetMirror && NetActive && !_netGuest && o.HolderNpcId is null)
                    (_wokeOnGuest ??= new List<ThrownObject>()).Add(o);
            }
            else if (o.Source == ThrowSource.Critter && dt > 0f && _throwRng.NextDouble() < dt * 2.2f)
            {
                Feathers(o.X, o.Y - o.Z + 4f, 1, o.Variant);
            }
        }

        if (_wokeWhileCarried is { Count: > 0 } woke)
        {
            foreach (var o in woke)
                SetDownHeld(o, _player.X + Player.BodyWidth * 0.5f, _player.Y + Player.BodyHeight, _player.Facing);
            woke.Clear();
        }

        if (_wokeOnGuest is { Count: > 0 } wokeRemote)
        {
            // Host: a body a guest carries woke up. Put it down here and tell the guest (and everyone) where.
            foreach (var o in wokeRemote)
            {
                var (wx, wy) = ResolveWalkableGroundPoint(o.X, o.Y);
                o.X = wx;
                o.Y = wy;
                o.SetDown();
                NetOutbox.Add(new ThrowSettleMessage(NetId, _map.Id, o.NetId, ThrowSettleKind.Rest, (byte)o.Source,
                    o.Key, o.Def.Id, o.Variant, wx, wy));
                SettleRestingObject(o, wasThrown: false);
            }
            wokeRemote.Clear();
        }
    }

    private void PositionHeldOverActor(ThrownObject o, float footX, float footY, Facing facing, float bob)
    {
        var (fx, fy) = FacingVector(facing);
        o.X = footX + fx * 2f;
        o.Y = footY + (fy > 0f ? 1f : 0f);
        o.Z = _throwables.Tuning.HoldHeight + bob;
    }

    private void StepMovingThrownObjects(float dt)
    {
        var tuning = _throwables.Tuning;
        _throwTargets.Clear();
        foreach (var npc in _npcs)
        {
            if (npc.IsDead || npc.OffStage || npc.BeingCarried || npc.InBed)
                continue;
            _throwTargets.Add(new ThrowTarget(npc.Id, npc.X + Npc.BodyWidth * 0.5f, npc.Y + Npc.BodyHeight, 8.5f));
        }

        if (!_player.Health.IsDead && !IsPlayerDowned)
        {
            _throwTargets.Add(new ThrowTarget(
                "__player",
                _player.X + Player.BodyWidth * 0.5f,
                _player.Y + Player.BodyHeight,
                7.5f,
                _player.PlayerId));
        }

        for (var i = 0; i < _thrown.Count; i++)
        {
            var o = _thrown[i];
            if (!o.Moving)
                continue;

            var prevPhase = o.Phase;
            _throwImpacts.Clear();
            ThrowPhysics.Step(o, dt, tuning, IsThrowSolid, _throwTargets, _throwImpacts);

            if (o.Source == ThrowSource.Body && FindNpcForBody(o.Key) is { } bodyNpc)
            {
                bodyNpc.X = o.X - Npc.BodyWidth * 0.5f;
                bodyNpc.Y = o.Y - Npc.BodyHeight;
            }
            else if (o.Source == ThrowSource.Critter && o.Airborne && _throwRng.NextDouble() < dt * 10f)
            {
                Feathers(o.X, o.Y - o.Z, 1, o.Variant);
            }

            foreach (var imp in _throwImpacts)
                HandleThrowImpact(o, imp);

            if (o.Phase == ThrowPhase.Resting && prevPhase != ThrowPhase.Resting)
            {
                AnnounceThrowSettle(o, RestKindFor(o), o.X, o.Y);
                SettleRestingObject(o, wasThrown: true);
            }
        }

        for (var i = _thrown.Count - 1; i >= 0; i--)
        {
            if (_thrown[i].Phase == ThrowPhase.Gone)
                _thrown.RemoveAt(i);
        }
    }

    private void HandleThrowImpact(ThrownObject o, in ThrowImpact imp)
    {
        var tuning = _throwables.Tuning;
        switch (imp.Kind)
        {
            case ThrowImpactKind.Target:
            {
                var dmg = ThrowRules.Damage(o.Def, imp.Speed, tuning);
                var kb = ThrowRules.Knockback(o.Def, imp.Speed, tuning);
                var kd = ThrowRules.KnockdownSeconds(o.Def, imp.Speed, tuning);

                if (imp.TargetPlayerId == _player.PlayerId)
                {
                    _combat.System.ApplyBluntPlayerHit(_player, dmg, kb, imp.DirX, imp.DirY, o.ThrowerNpcId);
                }
                else if (imp.TargetId is not null && FindNpcForBody(imp.TargetId) is { } hitNpc && !o.NetMirror)
                {
                    // A copy of someone else's throw leaves NPCs alone: its owner reports the hit to the host.
                    _combat.System.ApplyBluntNpcHit(hitNpc, dmg, kb, kd, imp.DirX, imp.DirY, o.ThrowerPlayerId, o.ThrowerNpcId);
                    if (o.ThrowerPlayerId == _player.PlayerId)
                        ReportThrowHit(hitNpc, dmg, kb, kd, imp.DirX, imp.DirY);
                }

                PlayThrowSfx(o.Def.HitSfx, imp.X, 0.95f);
                if (o.Source == ThrowSource.Critter)
                    Feathers(imp.X, imp.Y - 6f, 8, o.Variant, imp.DirX, imp.DirY);
                if (imp.Broke)
                    ShatterObject(o, imp.X, imp.Y, imp.DirX, imp.DirY);
                break;
            }

            case ThrowImpactKind.Wall:
            {
                if (imp.Broke)
                {
                    ShatterObject(o, imp.X, imp.Y, -imp.DirX, -imp.DirY);
                }
                else
                {
                    var vol = Math.Clamp(imp.Speed / 180f, 0.3f, 0.85f);
                    PlayThrowSfx(o.Def.LandSfx, imp.X, vol);
                    SpawnThrowDust(imp.X, imp.Y, 3);
                }

                break;
            }

            case ThrowImpactKind.Ground:
            {
                if (imp.Broke)
                {
                    ShatterObject(o, imp.X, imp.Y, imp.DirX, imp.DirY);
                }
                else
                {
                    var vol = Math.Clamp(imp.Speed / 160f, 0.25f, 0.85f);
                    PlayThrowSfx(o.Def.LandSfx, imp.X, vol);
                    SpawnThrowDust(imp.X, imp.Y, 4);
                }

                break;
            }
        }
    }

    private void ShatterObject(ThrownObject o, float x, float y, float dirX, float dirY)
    {
        AnnounceThrowSettle(o, ThrowSettleKind.Broke, x, y);
        PlayThrowSfx(o.Def.BreakSfx, x, 0.95f);
        _combat.Fx.Camera.AddTrauma(Math.Clamp(o.Def.Weight * 0.015f, 0.06f, 0.18f));

        var colors = o.Def.Debris.Count > 0 ? o.Def.Debris : new[] { "wood", "sawdust", "ash" };
        for (var i = 0; i < o.Def.DebrisCount; i++)
        {
            var a = (float)_throwRng.NextDouble() * MathF.Tau;
            var sp = 28f + (float)_throwRng.NextDouble() * 88f;
            var col = Palette.Named(colors[i % colors.Count]);
            _combat.Fx.Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Debris,
                X = x + ((float)_throwRng.NextDouble() - 0.5f) * 4f,
                Y = y + ((float)_throwRng.NextDouble() - 0.5f) * 3f,
                Z = 4f + (float)_throwRng.NextDouble() * 8f,
                Vx = MathF.Cos(a) * sp + dirX * 26f,
                Vy = MathF.Sin(a) * sp * 0.7f + dirY * 26f,
                Vz = 45f + (float)_throwRng.NextDouble() * 75f,
                Gravity = 340f,
                Drag = 1.4f,
                Life = 1.6f + (float)_throwRng.NextDouble() * 2.2f,
                MaxLife = 3.8f,
                Size = 1f,
                Color = col
            });
        }

        for (var i = 0; i < o.Def.Pieces; i++)
        {
            var a = (float)_throwRng.NextDouble() * MathF.Tau;
            var r = 3f + (float)_throwRng.NextDouble() * 11f;
            var life = 14f + (float)_throwRng.NextDouble() * 8f;
            _brokenPieces.Add(new BrokenPiece
            {
                X = x + MathF.Cos(a) * r,
                Y = y + MathF.Sin(a) * r * 0.65f,
                W = _throwRng.Next(2, 4),
                H = _throwRng.Next(1, 3),
                Color = Palette.Named(colors[i % colors.Count]),
                Life = life,
                MaxLife = life
            });
        }

        while (_brokenPieces.Count > 120)
            _brokenPieces.RemoveAt(0);

        SpawnThrowDust(x, y, 5);

        // Configured drops (e.g. a smashed crate dropping bread or kvass). Only where the throw is owned: a copy
        // dropping them too would put a second loaf on the ground.
        foreach (var drop in o.NetMirror ? Array.Empty<ThrowDrop>() : o.Def.Drops)
        {
            if (_throwRng.NextDouble() > drop.Chance)
                continue;
            var a = (float)_throwRng.NextDouble() * MathF.Tau;
            var sp = 18f + (float)_throwRng.NextDouble() * 26f;
            _pickups.Add(new WorldPickup(x - 3f, y - 4f, drop.ItemId, drop.Count, delay: 0.4f)
            {
                Vx = MathF.Cos(a) * sp,
                Vy = MathF.Sin(a) * sp,
                Z = 6f,
                Vz = 55f + (float)_throwRng.NextDouble() * 35f
            });
        }

        // Loud shatter alerts nearby bystanders.
        if (!_netGuest && o.ThrowerPlayerId >= 0)
        {
            _npcWorld.PushStimulus(new WorldStimulus(
                WorldStimulusKind.BulletNearMiss,
                _map.Id,
                x,
                y,
                Radius: 96f,
                SourcePlayerId: o.ThrowerPlayerId));
        }
    }

    private void SettleRestingObject(ThrownObject o, bool wasThrown)
    {
        switch (o.Source)
        {
            case ThrowSource.Prop:
                // Stays in _thrown as ThrowPhase.Resting so it can be picked up again.
                o.Z = 0f;
                o.Angle = 0f;
                break;

            case ThrowSource.Item:
            case ThrowSource.Critter when o.NetMirror:
                // Items and chickens are each machine's own: a copy just goes, the owner makes the real one.
                if (!o.NetMirror)
                    _pickups.Add(new WorldPickup(o.X - 3f, o.Y - 4f, o.Key, o.Count, delay: 0.55f));
                o.Phase = ThrowPhase.Gone;
                break;

            case ThrowSource.Critter:
            {
                var ts = _map.TileSize;
                var (tx, ty) = ResolveWalkableGroundPoint(o.X, o.Y);
                EnsureFlockForThrownCritter(tx / ts, ty / ts);
                Critter? released = null;
                if (int.TryParse(o.Key, out var cid))
                    released = _flock!.ReleaseAt(cid, tx / ts, ty / ts, fleeing: wasThrown);
                released ??= _flock!.SpawnAt(tx / ts, ty / ts, o.Variant, fleeing: wasThrown);

                Feathers(tx, ty, wasThrown ? 12 : 4, o.Variant);
                if (wasThrown)
                {
                    PlayThrowSfx("chicken_squawk", tx, 0.9f);
                    _critterCaptions.Add(new CritterCaption
                    {
                        CritterId = released.Id,
                        X = tx,
                        Y = ty,
                        Text = ChickenComplaints[_throwRng.Next(ChickenComplaints.Length)],
                        Life = 1.6f
                    });
                }

                o.Phase = ThrowPhase.Gone;
                break;
            }

            case ThrowSource.Body:
            {
                if (FindNpcForBody(o.Key) is { } npc)
                {
                    var (wx, wy) = ResolveWalkableGroundPoint(o.X, o.Y);
                    npc.BeingCarried = false;
                    npc.X = wx - Npc.BodyWidth * 0.5f;
                    npc.Y = wy - Npc.BodyHeight;
                    npc.ResetVelocity();
                    if (npc.IsDead)
                    {
                        _combat.Fx.EnsureCorpse(npc.Id, wx, wy);
                    }
                    else if (wasThrown && !o.NetMirror)
                    {
                        // Tossing an unconscious/downed person bruises them and keeps them flat briefly.
                        npc.KnockdownTimer = MathF.Max(npc.KnockdownTimer, 2.2f);
                        _combat.System.ApplyBluntNpcHit(npc, 6, 30f, 2.2f, 0f, 1f, o.ThrowerPlayerId, o.ThrowerNpcId);
                        if (o.ThrowerPlayerId == _player.PlayerId)
                            ReportThrowHit(npc, 6, 30f, 2.2f, 0f, 1f);
                    }
                }

                o.Phase = ThrowPhase.Gone;
                break;
            }
        }
    }

    private void EnsureFlockForThrownCritter(float tileX, float tileY)
    {
        if (_flock is not null)
            return;
        var def = new FlockDef(
            Id: "thrown_chickens",
            Map: _map.Id,
            Sprite: "critter_chicken",
            Variants: new[] { "white", "brown", "speckled", "rooster" },
            Count: 0,
            AreaX: MathF.Max(1f, tileX - 4f),
            AreaY: MathF.Max(1f, tileY - 4f),
            AreaW: 8f,
            AreaH: 8f,
            ItemId: "chicken",
            When: StoryCondition.Always,
            FreePlay: true,
            WalkSpeed: 0.9f,
            RunSpeed: 6.8f,
            Scare: 2.6f,
            ScareSprint: 4.4f,
            StaminaSeconds: 3.2f,
            Reach: 0.95f,
            Goal: 0,
            CounterEn: "Chickens",
            PromptEn: "Grab the chicken",
            CaughtEn: "Caught the chicken.",
            EscapedEn: "No room in your bag.");
        _flock = new Flock(def, _throwRng.Next(), CritterWalkable);
        _adhocFlock = true;
    }

    // ------------------------------------------------------------------ NPC throwing

    private void UpdateNpcThrowing(float dt)
    {
        if (_player.Health.IsDead || IsPlayerDowned)
            return;

        // Tick down cooldowns.
        foreach (var id in _npcThrowCooldown.Keys.ToList())
        {
            var next = _npcThrowCooldown[id] - dt;
            if (next <= 0f)
                _npcThrowCooldown.Remove(id);
            else
                _npcThrowCooldown[id] = next;
        }

        var px = _player.X + Player.BodyWidth * 0.5f;
        var py = _player.Y + Player.BodyHeight;
        var tuning = _throwables.Tuning;

        foreach (var npc in _npcs)
        {
            if (npc.IsDead || npc.OffStage || npc.BeingCarried || npc.IsProneAlive || npc.InBed || npc.IsMissionAlly)
                continue;

            var held = HeldByNpc(npc.Id);
            if (held is not null)
            {
                var windup = _npcThrowWindup.GetValueOrDefault(npc.Id) - dt;
                if (windup > 0f)
                {
                    _npcThrowWindup[npc.Id] = windup;
                    npc.Facing = WalkAnim.FromDelta(px - (npc.X + Npc.BodyWidth * 0.5f), py - (npc.Y + Npc.BodyHeight), npc.Facing);
                    continue;
                }

                _npcThrowWindup.Remove(npc.Id);
                LaunchNpcThrow(npc, held, px, py);
                continue;
            }

            if (!npc.Alerted || npc.Panic != PanicKind.Fight)
                continue;

            var armed = !npc.WeaponHolstered && !npc.BodyDamage.IsDisarmed;
            var nx = npc.X + Npc.BodyWidth * 0.5f;
            var ny = npc.Y + Npc.BodyHeight;
            var dist = MathF.Sqrt((px - nx) * (px - nx) + (py - ny) * (py - ny));
            var cooldown = _npcThrowCooldown.GetValueOrDefault(npc.Id);

            if (!ThrowRules.NpcWantsToThrow(npc.Alerted, armed, cooldown, dist, tuning.MaxRange))
                continue;

            if (FindBestGrabCandidate(nx, ny, npc.Facing, includeProps: true, includeBodies: false, includeCritters: false, excludeNpcId: npc.Id) is not { } pick)
                continue;
            if (pick.Thing.Def.Weight > 16f)
                continue;
            if (dist > ThrowPhysics.MaxRange(pick.Thing.Def.Weight, tuning))
                continue;

            if (!TryClaimForLift(pick.Thing, out var npcClaim, out var npcObjectId, npcHolder: true))
                continue;   // a player holds it
            var obj = MaterializeCandidate(pick.Thing);
            if (obj is null)
                continue;
            obj.Hold(-1, npc.Id);
            AnnounceThrowHold(obj, pick.Thing, npcClaim, npcObjectId, holderNpcId: npc.Id);
            PositionHeldOverActor(obj, nx, ny, npc.Facing, 0f);
            _npcThrowWindup[npc.Id] = 0.45f;
            _npcThrowCooldown[npc.Id] = 4.5f;
            PlayThrowSfx(obj.Def.LiftSfx, nx, 0.7f);
        }
    }

    private void LaunchNpcThrow(Npc npc, ThrownObject held, float targetX, float targetY)
    {
        var tuning = _throwables.Tuning;
        var fromX = npc.X + Npc.BodyWidth * 0.5f;
        var fromY = npc.Y + Npc.BodyHeight;
        var (fx, fy) = FacingVector(npc.Facing);
        held.X = fromX;
        held.Y = fromY;
        held.Z = tuning.HoldHeight;
        var launch = ThrowPhysics.Aim(fromX, fromY, tuning.HoldHeight, targetX, targetY, held.Def.Weight, tuning, fx, fy);
        held.Release(launch, SpinFor(held, launch.Vx));
        AnnounceThrowLaunch(held);
        npc.Anim.Reach();
        PlayThrowSfx(held.Def.ThrowSfx, fromX, 0.8f);
    }

    // ------------------------------------------------------------------ rendering

    private void DrawThrowShadows(SpriteBatch sb, Color tint)
    {
        // Resting broken floor pieces draw in the ground pass so actors walk over them.
        for (var i = 0; i < _brokenPieces.Count; i++)
        {
            var piece = _brokenPieces[i];
            var alpha = piece.Life < 2f ? Math.Clamp(piece.Life / 2f, 0f, 1f) : 1f;
            var px = PixelSnap.ToScreen(piece.X, _camera.X);
            var py = PixelSnap.ToScreen(piece.Y, _camera.Y);
            sb.Draw(_sprites.WhitePixel, new Rectangle(px, py, piece.W, piece.H), piece.Color * alpha);
        }

        // Prone knocked-down / unconscious NPC shadows.
        foreach (var npc in _npcs)
        {
            if (!npc.IsProneAlive || npc.OffStage)
                continue;
            DrawBlobAt(sb, npc.X + Npc.BodyWidth * 0.5f + 4f, npc.Y + Npc.BodyHeight, 16f, 6f, tint);
        }

        // Ground shadows beneath all active thrown / held / resting objects.
        for (var i = 0; i < _thrown.Count; i++)
        {
            var o = _thrown[i];
            if (o.Phase == ThrowPhase.Gone || o.Phase == ThrowPhase.Held)
                continue;
            var heightScale = 1f / (1f + MathF.Max(0f, o.Z) / 36f);
            var baseW = o.Source switch
            {
                ThrowSource.Body => 14f,
                ThrowSource.Prop => 12f,
                ThrowSource.Critter => 8f,
                _ => 7f
            };
            var w = MathF.Max(4f, baseW * heightScale);
            var h = MathF.Max(2f, w * 0.45f);
            DrawBlobAt(sb, o.X, o.Y, w, h, tint * Math.Clamp(heightScale * 1.1f, 0.35f, 1f));
        }
    }

    private void AddThrowDrawables(List<(float sortY, Action draw)> drawables, SpriteBatch sb)
    {
        // Prone living NPCs (unconscious or knocked flat) drawn lying horizontally without blood pools.
        foreach (var npc in _npcs)
        {
            if (!npc.IsProneAlive || npc.OffStage || OverviewPass)
                continue;
            var captured = npc;
            drawables.Add((npc.Y + Npc.BodyHeight - 3f, () => DrawProneNpc(sb, captured)));
        }

        for (var i = 0; i < _thrown.Count; i++)
        {
            var o = _thrown[i];
            if (o.Phase == ThrowPhase.Gone)
                continue;
            var captured = o;
            var sortY = o.Phase == ThrowPhase.Held ? o.Y + 1.2f : o.Y + 0.05f;
            drawables.Add((sortY, () => DrawThrownObject(sb, captured)));
        }
    }

    private void DrawProneNpc(SpriteBatch sb, Npc npc)
    {
        if (!_sprites.TryGetCharacter(npc.SpriteId, out var sheet, out var tex))
            return;
        var footX = npc.X + Npc.BodyWidth * 0.5f;
        var footY = npc.Y + Npc.BodyHeight;
        var src = sheet.SourceRect(Facing.South, BodyFrames.Walk);
        var pos = new Vector2(PixelSnap.ToScreen(footX, _camera.X), PixelSnap.ToScreen(footY - 2f, _camera.Y));
        var origin = new Vector2(sheet.FrameWidth * 0.5f, sheet.FrameHeight - 2f);
        var dir = (StableHash.Of(npc.Id) & 1) == 0 ? 1f : -1f;
        sb.Draw(tex, pos, src, Color.White, dir * MathHelper.PiOver2, origin, 1f, SpriteEffects.None, 0f);
    }

    private void DrawThrownObject(SpriteBatch sb, ThrownObject o)
    {
        var sx = PixelSnap.ToScreen(o.X, _camera.X);
        var sy = PixelSnap.ToScreen(o.Y - o.Z, _camera.Y);

        switch (o.Source)
        {
            case ThrowSource.Prop when _props.TryGet(o.Key, out var def, out var propTex):
            {
                var flip = string.Equals(o.Variant, "flip", StringComparison.OrdinalIgnoreCase);
                if (o.Phase == ThrowPhase.Resting && MathF.Abs(o.Angle) < 0.01f)
                {
                    var origin = new Vector2(def.AnchorX, def.AnchorY);
                    sb.Draw(propTex, new Vector2(sx, sy), null, Color.White, 0f, origin, 1f,
                        flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
                }
                else
                {
                    var origin = new Vector2(def.Width * 0.5f, def.Height * 0.5f);
                    var liftY = o.Phase == ThrowPhase.Held ? sy - def.Height * 0.35f : sy - def.Height * 0.35f;
                    sb.Draw(propTex, new Vector2(sx, liftY), null, Color.White, o.Angle, origin, 1f,
                        flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
                }
                return;
            }

            case ThrowSource.Item:
            {
                var spriteId = !string.IsNullOrEmpty(o.Def.Sprite)
                    ? o.Def.Sprite
                    : _items.GetOrFallback(o.Key).Icon;
                if (!_sprites.TryGet(spriteId, out var tex))
                    return;
                var origin = new Vector2(tex.Width * 0.5f, tex.Height * 0.5f);
                sb.Draw(tex, new Vector2(sx, sy - tex.Height * 0.4f), null, Color.White, o.Angle, origin, 1f, SpriteEffects.None, 0f);
                return;
            }

            case ThrowSource.Critter:
            {
                var baseSprite = _flock?.Def.Sprite ?? "critter_chicken";
                var spriteId = o.Variant.Length > 0 ? $"{baseSprite}_{o.Variant}" : baseSprite;
                if (!_sprites.TryGet(spriteId, out var tex) && !_sprites.TryGet("critter_chicken_white", out tex))
                    return;
                var flapFrame = 6 + ((int)((o.Age + _bobTime) * 14f) & 1);
                var src = new Rectangle(flapFrame * CritterFrame, 0, CritterFrame, CritterFrame);
                var origin = new Vector2(CritterFrame * 0.5f, CritterFrame * 0.6f);
                var flip = o.Vx < -1f ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                sb.Draw(tex, new Vector2(sx, sy - 4f), src, Color.White, o.Angle * 0.25f, origin, 1f, flip, 0f);
                return;
            }

            case ThrowSource.Body:
            {
                var spriteId = string.IsNullOrEmpty(o.Variant) ? "civilian_a" : o.Variant;
                if (!_sprites.TryGetCharacter(spriteId, out var sheet, out var tex))
                    return;
                var src = sheet.SourceRect(Facing.South, BodyFrames.Walk);
                var origin = new Vector2(sheet.FrameWidth * 0.5f, sheet.FrameHeight * 0.5f);
                var angle = MathHelper.PiOver2 + o.Angle;
                sb.Draw(tex, new Vector2(sx, sy - 4f), src, Color.White, angle, origin, 1f, SpriteEffects.None, 0f);
                return;
            }
        }
    }

    /// <summary>Parabolic throw trajectory dots and landing reticle while the player carries an object, plus chicken complaint captions.</summary>
    private void DrawThrowOverlays(SpriteBatch sb)
    {
        var px = _sprites.WhitePixel;

        // Parabolic aim preview while carrying.
        if (HeldByPlayer(_player.PlayerId) is { } held && !IsCutsceneActive && !HasClickableUi)
        {
            var tuning = _throwables.Tuning;
            var (fx, fy) = FacingVector(_player.Facing);
            var fromX = _player.X + Player.BodyWidth * 0.5f;
            var fromY = _player.Y + Player.BodyHeight;
            var aimX = _combat.HasAim ? _combat.AimX : fromX + fx * ThrowPhysics.MaxRange(held.Def.Weight, tuning) * 0.8f;
            var aimY = _combat.HasAim ? _combat.AimY : fromY + fy * ThrowPhysics.MaxRange(held.Def.Weight, tuning) * 0.8f;
            var launch = ThrowPhysics.Aim(fromX, fromY, tuning.HoldHeight, aimX, aimY, held.Def.Weight, tuning, fx, fy);

            const int dots = 10;
            for (var i = 1; i < dots; i++)
            {
                var t = launch.FlightTime * (i / (float)dots);
                var (wx, wy, wz) = ThrowPhysics.PointAt(fromX, fromY, tuning.HoldHeight, launch, t, tuning);
                var dx = PixelSnap.ToScreen(wx, _camera.X);
                var dy = PixelSnap.ToScreen(wy - wz, _camera.Y);
                var gy = PixelSnap.ToScreen(wy, _camera.Y);
                sb.Draw(px, new Rectangle(dx, gy, 1, 1), Palette.Ink * 0.45f);
                sb.Draw(px, new Rectangle(dx - 1, dy - 1, 2, 2), Palette.Ink * 0.7f);
                sb.Draw(px, new Rectangle(dx, dy, 1, 1), Palette.Cream * 0.9f);
            }

            // Landing reticle on the ground at (LandX, LandY).
            var lx = PixelSnap.ToScreen(launch.LandX, _camera.X);
            var ly = PixelSnap.ToScreen(launch.LandY, _camera.Y);
            var ring = Palette.Gold * 0.85f;
            sb.Draw(px, new Rectangle(lx - 4, ly - 1, 9, 3), Palette.Ink * 0.45f);
            sb.Draw(px, new Rectangle(lx - 3, ly - 2, 7, 1), ring);
            sb.Draw(px, new Rectangle(lx - 3, ly + 2, 7, 1), ring);
            sb.Draw(px, new Rectangle(lx - 4, ly - 1, 1, 3), ring);
            sb.Draw(px, new Rectangle(lx + 4, ly - 1, 1, 3), ring);
        }

        // Brief pixel captions over thrown chickens complaining as they flee.
        for (var i = 0; i < _critterCaptions.Count; i++)
        {
            var cap = _critterCaptions[i];
            var alpha = cap.Life < 0.4f ? Math.Clamp(cap.Life / 0.4f, 0f, 1f) : 1f;
            var w = _throwFont.MeasureWidth(cap.Text) + 4;
            var cx = PixelSnap.ToScreen(cap.X, _camera.X) - w / 2;
            var cy = PixelSnap.ToScreen(cap.Y - 18f, _camera.Y) - 9;
            sb.Draw(px, new Rectangle(cx - 1, cy - 1, w + 2, 11), Palette.Gold * (0.85f * alpha));
            sb.Draw(px, new Rectangle(cx, cy, w, 9), Palette.Ink * (0.88f * alpha));
            _throwFont.Draw(sb, cap.Text, cx + 2, cy + 1, Palette.Cream * alpha, 1);
        }
    }

    private void AppendThrowHints(List<HudHint> hints)
    {
        if (IsArenaMatchActive || _throwables.All.Count == 0)
            return;
        if (HeldByPlayer(_player.PlayerId) is { } held)
        {
            hints.Add(new HudHint("LMB", $"Throw {DisplayNameFor(held)}"));
            hints.Add(new HudHint("E", "Set down"));
        }
        else if (_nearbyGrabLabel is { } grab)
        {
            hints.Add(new HudHint("E", $"Grab {grab}"));
        }
    }

    // ------------------------------------------------------------------ helpers

    private void UpdateBrokenPieces(float dt)
    {
        for (var i = _brokenPieces.Count - 1; i >= 0; i--)
        {
            _brokenPieces[i].Life -= dt;
            if (_brokenPieces[i].Life <= 0f)
                _brokenPieces.RemoveAt(i);
        }
    }

    private void UpdateCritterCaptions(float dt)
    {
        var ts = _map.TileSize;
        for (var i = _critterCaptions.Count - 1; i >= 0; i--)
        {
            var cap = _critterCaptions[i];
            cap.Life -= dt;
            if (cap.Life <= 0f)
            {
                _critterCaptions.RemoveAt(i);
                continue;
            }

            if (_flock?.Critters.FirstOrDefault(c => c.Id == cap.CritterId && c.Alive) is { } live)
            {
                cap.X = live.X * ts;
                cap.Y = live.Y * ts;
            }
        }
    }

    private bool IsThrowSolid(float wx, float wy)
    {
        var tx = (int)MathF.Floor(wx / _map.TileSize);
        var ty = (int)MathF.Floor(wy / _map.TileSize);
        if (_map.IsBlocked(tx, ty))
            return true;
        foreach (var b in _map.SolidBoxes)
        {
            if (wx >= b.X && wx < b.Right && wy >= b.Y && wy < b.Bottom)
                return true;
        }

        return false;
    }

    private (float X, float Y) ResolveWalkableGroundPoint(float wx, float wy)
    {
        if (!IsThrowSolid(wx, wy))
            return (wx, wy);
        for (var r = 4f; r <= 24f; r += 4f)
        {
            foreach (var (dx, dy) in new[] { (r, 0f), (-r, 0f), (0f, r), (0f, -r), (r, r), (-r, r), (r, -r), (-r, -r) })
            {
                if (!IsThrowSolid(wx + dx, wy + dy))
                    return (wx + dx, wy + dy);
            }
        }

        return (_player.X + Player.BodyWidth * 0.5f, _player.Y + Player.BodyHeight);
    }

    private Npc? FindNpcForBody(string npcId) =>
        _npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.OrdinalIgnoreCase));

    private void SpawnThrowDust(float x, float y, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var a = (float)_throwRng.NextDouble() * MathF.Tau;
            var sp = 8f + (float)_throwRng.NextDouble() * 18f;
            _combat.Fx.Particles.Spawn(new Particle
            {
                Kind = ParticleKind.Dust,
                X = x,
                Y = y,
                Z = 2f,
                Vx = MathF.Cos(a) * sp,
                Vy = MathF.Sin(a) * sp * 0.6f,
                Vz = 6f + (float)_throwRng.NextDouble() * 10f,
                Gravity = 20f,
                Drag = 4f,
                Life = 0.25f + (float)_throwRng.NextDouble() * 0.25f,
                MaxLife = 0.5f,
                Size = 1.5f,
                Color = Palette.Named("dust")
            });
        }
    }

    private void PlayThrowSfx(string sfxId, float worldX, float volume)
    {
        if (string.IsNullOrEmpty(sfxId))
            return;
        _sfx?.Play(sfxId, volume, pitch: (float)_throwRng.NextDouble() * 0.14f - 0.07f, pan: PanForWorldX(worldX));
    }

    private static float SpinFor(ThrownObject o, float vx)
    {
        var sign = vx >= 0f ? 1f : -1f;
        return o.Source switch
        {
            ThrowSource.Critter => 0f,
            ThrowSource.Body => sign * 2.8f,
            _ => sign * (o.Def.Weight < 4f ? 11f : 6.2f)
        };
    }

    private string DisplayNameFor(ThrownObject o) => o.Source switch
    {
        ThrowSource.Critter => "Chicken",
        ThrowSource.Body => FindNpcForBody(o.Key) is { NameEn.Length: > 0 } n ? n.NameEn : "Body",
        ThrowSource.Item => _items.GetOrFallback(o.Key).NameEn,
        _ => FriendlyPropName(o.Key)
    };

    private static string FriendlyPropName(string propId)
    {
        if (string.IsNullOrWhiteSpace(propId))
            return "Object";
        var cleaned = propId
            .Replace("_side", "", StringComparison.OrdinalIgnoreCase)
            .Replace("_back", "", StringComparison.OrdinalIgnoreCase)
            .Replace("como_", "", StringComparison.OrdinalIgnoreCase)
            .Replace('_', ' ')
            .Trim();
        return cleaned.Length == 0 ? "Object" : char.ToUpperInvariant(cleaned[0]) + cleaned[1..];
    }

    // ------------------------------------------------------------------ console & screenshot harness

    /// <summary>
    /// Debug console command <c>throw</c>:
    /// <c>throw spawn &lt;kind|propId|itemId|chicken|all&gt;</c> | <c>throw ko [npcId|nearest]</c> | <c>throw npcthrow</c> | <c>throw list</c> | <c>throw clear</c>.
    /// </summary>
    public string ConsoleThrow(string[] args)
    {
        if (args.Length == 0)
            return "usage: throw spawn <kind|prop|item|chicken|all> | ko [npc|nearest] | npcthrow | list | clear";

        var sub = args[0].ToLowerInvariant();
        switch (sub)
        {
            case "list":
                return "kinds: " + string.Join(", ", _throwables.All.Select(d => d.Id));

            case "clear":
            {
                DropPlayerHeldIfAny();
                var n = _thrown.Count;
                _thrown.Clear();
                _brokenPieces.Clear();
                return $"cleared {n} throwable(s)";
            }

            case "ko":
            {
                var px = _player.X + Player.BodyWidth * 0.5f;
                var py = _player.Y + Player.BodyHeight;
                Npc? target;
                if (args.Length >= 2 && !string.Equals(args[1], "nearest", StringComparison.OrdinalIgnoreCase))
                {
                    target = _npcs.FirstOrDefault(n =>
                        string.Equals(n.Id, args[1], StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(n.NameEn, args[1], StringComparison.OrdinalIgnoreCase));
                }
                else
                {
                    target = _npcs
                        .Where(n => !n.IsDead && !n.OffStage && !n.BeingCarried)
                        .OrderBy(n => (n.X - px) * (n.X - px) + (n.Y - py) * (n.Y - py))
                        .FirstOrDefault();
                }

                if (target is null)
                    return "no npc found on this map";
                if (target.IsUnconscious)
                    target.Consciousness.Reset();
                else
                    target.Consciousness.KnockOut(_meleeSim.Config.Daze.KnockoutMaxSeconds, _meleeSim.Config.Daze);
                target.KnockdownTimer = 0f;
                if (!target.IsUnconscious)
                    target.Anim.GetUp();
                return $"{target.NameEn} ({target.Id}) unconscious={(target.IsUnconscious ? "on" : "off")}";
            }

            case "npcthrow":
            {
                var px = _player.X + Player.BodyWidth * 0.5f;
                var py = _player.Y + Player.BodyHeight;
                var npc = _npcs
                    .Where(n => !n.IsDead && !n.OffStage && !n.BeingCarried && !n.IsProneAlive)
                    .OrderBy(n => (n.X - px) * (n.X - px) + (n.Y - py) * (n.Y - py))
                    .FirstOrDefault();
                if (npc is null)
                    return "no standing npc on this map";
                var def = _throwables.ById("chair") ?? _throwables.All.FirstOrDefault();
                if (def is null)
                    return "no throwables loaded";
                var propKey = def.Props.Count > 0 ? def.Props[0] : "chair";
                var obj = new ThrownObject(_nextThrownId++, def, ThrowSource.Prop, propKey);
                _thrown.Add(obj);
                obj.Hold(-1, npc.Id);
                PositionHeldOverActor(obj, npc.X + Npc.BodyWidth * 0.5f, npc.Y + Npc.BodyHeight, npc.Facing, 0f);
                _npcThrowWindup[npc.Id] = 0.45f;
                return $"{npc.NameEn} hoisted a {FriendlyPropName(propKey)}";
            }

            case "spawn":
            {
                var what = args.Length >= 2 ? args[1] : "all";
                return SpawnThrowableNearPlayer(what);
            }

            default:
                return SpawnThrowableNearPlayer(sub);
        }
    }

    private string SpawnThrowableNearPlayer(string what)
    {
        var baseX = _player.X + Player.BodyWidth * 0.5f;
        var baseY = _player.Y + Player.BodyHeight + 14f;
        var ts = _map.TileSize;

        if (string.Equals(what, "all", StringComparison.OrdinalIgnoreCase))
        {
            var presets = new[] { "chair", "crate", "pot", "stool", "bottle", "chicken" };
            var spawned = 0;
            for (var i = 0; i < presets.Length; i++)
            {
                var angle = -MathF.PI * 0.15f + i * (MathF.PI * 0.26f);
                var sx = baseX + MathF.Cos(angle) * 26f;
                var sy = baseY - 14f + MathF.Sin(angle) * 20f;
                var (wx, wy) = ResolveWalkableGroundPoint(sx, sy);
                if (SpawnSingleThrowable(presets[i], wx, wy))
                    spawned++;
            }

            return $"spawned {spawned} throwables around player";
        }

        var (rx, ry) = ResolveWalkableGroundPoint(baseX, baseY);
        if (SpawnSingleThrowable(what, rx, ry))
            return $"spawned throwable '{what}' at ({rx / ts:0.#},{ry / ts:0.#})";
        return $"unknown throwable '{what}' (try: chair, stool, crate, pot, bottle, barrel, armchair, chicken, all)";
    }

    private bool SpawnSingleThrowable(string what, float wx, float wy)
    {
        if (string.Equals(what, "chicken", StringComparison.OrdinalIgnoreCase))
        {
            var ts = _map.TileSize;
            EnsureFlockForThrownCritter(wx / ts, wy / ts);
            _flock!.SpawnAt(wx / ts, wy / ts, fleeing: false);
            return true;
        }

        if (string.Equals(what, "bottle", StringComparison.OrdinalIgnoreCase))
        {
            _pickups.Add(new WorldPickup(wx - 3f, wy - 4f, "kvass", 1, delay: 999f));
            return true;
        }

        if (_throwables.ById(what) is { } byKind)
        {
            if (byKind.Props.Count > 0)
            {
                _thrown.Add(new ThrownObject(_nextThrownId++, byKind, ThrowSource.Prop, byKind.Props[0]) { X = wx, Y = wy });
                return true;
            }
            if (byKind.Items.Count > 0)
            {
                _pickups.Add(new WorldPickup(wx - 3f, wy - 4f, byKind.Items[0], 1, delay: 999f));
                return true;
            }
        }

        if (_throwables.ForProp(what) is { } propDef)
        {
            _thrown.Add(new ThrownObject(_nextThrownId++, propDef, ThrowSource.Prop, what) { X = wx, Y = wy });
            return true;
        }

        if (_items.TryGet(what, out _))
        {
            _pickups.Add(new WorldPickup(wx - 3f, wy - 4f, what, 1, delay: 999f));
            return true;
        }

        return false;
    }

    /// <summary>
    /// Screenshot harness: stage a grab/throw scenario (<c>carry</c>, <c>hit</c>, <c>chicken</c>, <c>body</c>).
    /// </summary>
    public bool DebugStageThrow(string mode, float centerX, float centerY)
    {
        _player.SetPosition(centerX - Player.BodyWidth * 0.5f, centerY - Player.BodyHeight * 0.5f);
        var px = _player.X + Player.BodyWidth * 0.5f;
        var py = _player.Y + Player.BodyHeight;

        var target = _npcs
            .Where(n => !n.IsDead && !n.OffStage)
            .OrderBy(n => (n.X - px) * (n.X - px) + (n.Y - py) * (n.Y - py))
            .FirstOrDefault();
        if (target is null)
        {
            target = new Npc("throw_dummy", "", "Bystander", _map.Id, 0, 0, _map.TileSize, "", "steel", spriteId: "civilian_a")
            {
                IsDynamic = true
            };
            _npcWorld.AddDynamicNpc(target);
            RefreshVisibleNpcs();
        }

        // Place target cleanly to the east of the player so the arc & impact frame nicely in 480x270.
        var (tx, ty) = ResolveWalkableGroundPoint(px + 68f, py);
        target.X = tx - Npc.BodyWidth * 0.5f;
        target.Y = ty - Npc.BodyHeight;
        target.Facing = Facing.West;

        const float dt = 1f / 60f;
        var kind = mode.Trim().ToLowerInvariant();
        if (kind.StartsWith("lan_", StringComparison.Ordinal))
            return DebugStageThrowLan(kind, px, py);
        switch (kind)
        {
            case "carry":
            {
                var def = _throwables.ById("chair") ?? _throwables.All.FirstOrDefault();
                if (def is null)
                    return false;
                var obj = new ThrownObject(_nextThrownId++, def, ThrowSource.Prop, def.Props.FirstOrDefault() ?? "chair");
                _thrown.Add(obj);
                obj.Hold(_player.PlayerId, null);
                // Also scatter a crate & bottle nearby for visual richness.
                SpawnSingleThrowable("crate", px - 26f, py + 12f);
                SpawnSingleThrowable("bottle", px + 20f, py + 16f);
                PositionHeldOverActor(obj, px, py, Facing.East, 0f);
                CenterCamera(px + 20f, py);
                var camX = PixelSnap.SnapCamera(_camera.X);
                var camY = PixelSnap.SnapCamera(_camera.Y);
                var intent = new PlayerIntent(_player.PlayerId, 0, 0, false, tx, ty,
                    pointerX: tx - camX, pointerY: ty - camY, pointerActive: true);
                _combat.UpdatePointer(intent);
                StepCombat(intent, dt, Facing.East);
                UpdateThrowing(intent, dt);
                TickBodies(dt, _npcWorld.All);
                return true;
            }

            case "hit":
            {
                var def = _throwables.ById("chair") ?? _throwables.All.FirstOrDefault();
                if (def is null)
                    return false;
                var obj = new ThrownObject(_nextThrownId++, def, ThrowSource.Prop, def.Props.FirstOrDefault() ?? "chair");
                _thrown.Add(obj);
                obj.Hold(_player.PlayerId, null);
                CenterCamera(px + 34f, py);
                var camX = PixelSnap.SnapCamera(_camera.X);
                var camY = PixelSnap.SnapCamera(_camera.Y);
                var throwIntent = new PlayerIntent(_player.PlayerId, 0, 0, false, tx, ty,
                    pointerX: tx - camX, pointerY: ty - camY, pointerActive: true, click: true);
                _combat.UpdatePointer(throwIntent);
                UpdateThrowing(throwIntent, dt);
                StepCombat(PlayerIntent.None(_player.PlayerId), dt, Facing.East);

                // Advance until just after impact (shatter particles + knocked-down target!).
                for (var i = 0; i < 60; i++)
                {
                    UpdateThrowing(PlayerIntent.None(_player.PlayerId), dt);
                    StepCombat(PlayerIntent.None(_player.PlayerId), dt, Facing.East);
                    TickBodies(dt, _npcWorld.All);
                    if (target.KnockdownTimer > 0f && i > 4)
                    {
                        // Run 4 more frames so shards fan out cleanly in mid-air.
                        for (var k = 0; k < 4; k++)
                        {
                            UpdateThrowing(PlayerIntent.None(_player.PlayerId), dt);
                            StepCombat(PlayerIntent.None(_player.PlayerId), dt, Facing.East);
                        }
                        break;
                    }
                }
                return true;
            }

            case "midflight":
            {
                var def = _throwables.ById("crate") ?? _throwables.All.FirstOrDefault();
                if (def is null)
                    return false;
                var obj = new ThrownObject(_nextThrownId++, def, ThrowSource.Prop, def.Props.FirstOrDefault() ?? "crate");
                _thrown.Add(obj);
                obj.Hold(_player.PlayerId, null);
                CenterCamera(px + 34f, py);
                var camX = PixelSnap.SnapCamera(_camera.X);
                var camY = PixelSnap.SnapCamera(_camera.Y);
                var throwIntent = new PlayerIntent(_player.PlayerId, 0, 0, false, tx, ty,
                    pointerX: tx - camX, pointerY: ty - camY, pointerActive: true, click: true);
                _combat.UpdatePointer(throwIntent);
                UpdateThrowing(throwIntent, dt);
                for (var i = 0; i < 11; i++)
                {
                    UpdateThrowing(PlayerIntent.None(_player.PlayerId), dt);
                    StepCombat(PlayerIntent.None(_player.PlayerId), dt, Facing.East);
                    TickBodies(dt, _npcWorld.All);
                }
                return true;
            }

            case "chicken":
            {
                var def = _throwables.Critter;
                if (def is null)
                    return false;
                var ts = _map.TileSize;
                EnsureFlockForThrownCritter(px / ts, py / ts);
                var c = _flock!.SpawnAt(px / ts, py / ts, "white", fleeing: false);
                _flock.TakeById(c.Id);
                var obj = new ThrownObject(_nextThrownId++, def, ThrowSource.Critter, c.Id.ToString()) { Variant = "white" };
                _thrown.Add(obj);
                obj.Hold(_player.PlayerId, null);
                CenterCamera(px + 30f, py);
                var camX = PixelSnap.SnapCamera(_camera.X);
                var camY = PixelSnap.SnapCamera(_camera.Y);
                var throwIntent = new PlayerIntent(_player.PlayerId, 0, 0, false, px + 56f, py,
                    pointerX: px + 56f - camX, pointerY: py - camY, pointerActive: true, click: true);
                UpdateThrowing(throwIntent, dt);
                // Step until the chicken lands and squawks/flees.
                for (var i = 0; i < 50; i++)
                {
                    UpdateThrowing(PlayerIntent.None(_player.PlayerId), dt);
                    UpdateCritters(dt);
                    TickBodies(dt, _npcWorld.All);
                    if (_critterCaptions.Count > 0)
                        break;
                }
                return true;
            }

            case "body":
            {
                var def = _throwables.Body;
                if (def is null)
                    return false;
                target.Consciousness.KnockOut(_meleeSim.Config.Daze.KnockoutMaxSeconds, _meleeSim.Config.Daze);
                target.BeingCarried = true;
                var obj = new ThrownObject(_nextThrownId++, def, ThrowSource.Body, target.Id) { Variant = target.SpriteId };
                _thrown.Add(obj);
                obj.Hold(_player.PlayerId, null);
                PositionHeldOverActor(obj, px, py, Facing.East, 0f);
                CenterCamera(px + 20f, py);
                var camX = PixelSnap.SnapCamera(_camera.X);
                var camY = PixelSnap.SnapCamera(_camera.Y);
                var intent = new PlayerIntent(_player.PlayerId, 0, 0, false, px + 46f, py,
                    pointerX: px + 46f - camX, pointerY: py - camY, pointerActive: true);
                _combat.UpdatePointer(intent);
                UpdateThrowing(intent, dt);
                TickBodies(dt, _npcWorld.All);
                return true;
            }

            default:
                return false;
        }
    }
}
