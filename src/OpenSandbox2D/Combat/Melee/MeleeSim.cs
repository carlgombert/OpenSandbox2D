namespace OpenSandbox2D.Combat.Melee;

/// <summary>
/// Host-authoritative melee simulation: ticks consciousness, state machines, combos, clinches, throws,
/// wall slams, dodges and guards for every active fighter (players and NPCs). Pure C# (no MonoGame types).
/// </summary>
public sealed class MeleeSim
{
    private readonly Dictionary<string, MeleeActor> _actors = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<MeleeActor> _order = new();
    private readonly List<MeleeEvent> _events = new();
    private readonly HashSet<string> _bowledThisFlight = new(StringComparer.OrdinalIgnoreCase);

    public MeleeConfig Config { get; }
    public IReadOnlyList<MeleeEvent> Events => _events;
    public IReadOnlyList<MeleeActor> Actors => _order;

    public MeleeSim(MeleeConfig? config = null)
    {
        Config = config ?? new MeleeConfig();
    }

    public void ClearEvents() => _events.Clear();

    /// <summary>How long a remote holder's pose may show it not holding before the held body is let go.</summary>
    public const float RemoteHoldGraceSeconds = 0.6f;

    public MeleeActor? Get(string id) =>
        _actors.TryGetValue(id, out var actor) ? actor : null;

    /// <summary>Begins a frame of actor sync. Actors not synced before <see cref="Step"/> are pruned.</summary>
    public void BeginFrame()
    {
        for (var i = 0; i < _order.Count; i++)
            _order[i].Seen = false;
    }

    /// <summary>Registers or refreshes one fighter's ground position, facing and input for this tick.</summary>
    public MeleeActor SyncActor(
        string id,
        Consciousness mind,
        Health health,
        float x,
        float y,
        float faceX,
        float faceY,
        in MeleeInput input,
        int playerId = -1)
    {
        if (!_actors.TryGetValue(id, out var actor) || !ReferenceEquals(actor.Mind, mind) || !ReferenceEquals(actor.Health, health))
        {
            if (actor is not null)
            {
                ReleaseClinchOf(actor, emitEvent: false);
                _order.Remove(actor);
            }

            actor = new MeleeActor(id, mind, health, playerId);
            _actors[id] = actor;
            _order.Add(actor);
        }

        actor.X = x;
        actor.Y = y;
        actor.IsRemote = false;
        var (fx, fy) = Normalize(faceX, faceY, actor.FaceX, actor.FaceY);
        actor.FaceX = fx;
        actor.FaceY = fy;
        actor.Input = input;
        actor.Seen = true;
        return actor;
    }

    /// <summary>
    /// Registers or refreshes a LAN-replicated fighter (remote player, or a guest's copy of a host-owned NPC).
    /// Allows local fighters to strike, grab, clinch and throw them while keeping remote defense states accurate.
    /// </summary>
    public MeleeActor SyncRemoteActor(
        string id,
        Consciousness mind,
        Health health,
        float x,
        float y,
        float faceX,
        float faceY,
        FighterState state,
        MeleeMove move,
        float progress,
        float dirX,
        float dirY,
        float z,
        float angle,
        int lieDir,
        bool rearHold,
        float dazeFraction,
        bool unconscious,
        bool groggy,
        float escape,
        int playerId = -1)
    {
        if (!_actors.TryGetValue(id, out var actor) || !ReferenceEquals(actor.Mind, mind) || !ReferenceEquals(actor.Health, health))
        {
            if (actor is not null)
            {
                ReleaseClinchOf(actor, emitEvent: false);
                _order.Remove(actor);
            }

            actor = new MeleeActor(id, mind, health, playerId) { IsRemote = true };
            _actors[id] = actor;
            _order.Add(actor);
        }

        actor.IsRemote = true;
        actor.X = x;
        actor.Y = y;
        var (fx, fy) = Normalize(faceX, faceY, actor.FaceX, actor.FaceY);
        actor.FaceX = fx;
        actor.FaceY = fy;
        actor.Input = default;
        actor.Seen = true;

        mind.Set(dazeFraction * Config.Daze.Max, unconscious ? MathF.Max(1f, mind.KnockoutTimer) : 0f, groggy ? 1f : 0f);

        var f = actor.Fighter;
        var heldByLocal = f.HeldById is not null &&
                          _actors.TryGetValue(f.HeldById, out var localHolder) &&
                          !localHolder.IsRemote &&
                          string.Equals(localHolder.Fighter.HoldingId, actor.Id, StringComparison.OrdinalIgnoreCase);

        if (!heldByLocal)
        {
            f.State = unconscious && state != FighterState.Airborne ? FighterState.Unconscious : state;
            f.Move = move;
            f.Length = 1f;
            f.Timer = Math.Clamp(1f - progress, 0f, 1f);
            f.Invulnerable = state == FighterState.Dodge && progress < 0.8f ? 0.05f : 0f;
            f.Z = z;
            f.Angle = angle;
            f.LieDir = lieDir < 0 ? -1 : 1;
            f.RearHold = rearHold;
            f.Escape = escape;
        }

        var (dx, dy) = Normalize(dirX, dirY, fx, fy);
        f.DirX = dx;
        f.DirY = dy;
        return actor;
    }

    /// <summary>Applies an authoritative remote strike onto a locally simulated actor (PvP or host NPC).</summary>
    public HitResult ApplyRemoteStrike(
        string attackerId,
        string targetId,
        MeleeMove move,
        float dirX,
        float dirY,
        float daze,
        int damage,
        float knockback,
        float stagger,
        float knockdown,
        float hitStop,
        float trauma,
        HitResult claimedResult = HitResult.Hit)
    {
        if (!_actors.TryGetValue(targetId, out var defender) || defender.IsRemote || defender.Health.IsDead)
            return HitResult.Whiff;

        var df = defender.Fighter;
        var data = Config.Move(move);
        var (nx, ny) = Normalize(dirX, dirY, -defender.FaceX, -defender.FaceY);

        if (df.Invulnerable > 0f || df.State == FighterState.Dodge)
        {
            _events.Add(new MeleeEvent(MeleeEventKind.Dodged, defender.Id, attackerId, move,
                defender.X, defender.Y, nx, ny, Result: HitResult.Evaded));
            return HitResult.Evaded;
        }

        var behind = MeleeResolver.IsBehind(defender.FaceX, defender.FaceY, nx, ny);
        if (df.State == FighterState.Guard && !data.Unblockable && !behind &&
            MeleeResolver.GuardCovers(defender.FaceX, defender.FaceY, nx, ny, Config.GuardArc))
        {
            var chip = daze * Config.GuardChip;
            df.HitStop = hitStop * 0.6f;
            df.KnockVx += nx * (knockback * Config.GuardPush);
            df.KnockVy += ny * (knockback * Config.GuardPush);
            defender.Mind.AddDaze(chip, Config.Daze);
            _events.Add(new MeleeEvent(MeleeEventKind.Blocked, attackerId, defender.Id, move,
                defender.X, defender.Y, nx, ny, Daze: chip, Result: HitResult.Blocked, Trauma: 0.04f));
            return HitResult.Blocked;
        }

        var res = df.State == FighterState.Windup ? HitResult.Counter : (claimedResult == HitResult.Counter ? HitResult.Counter : HitResult.Hit);
        df.HitStop = MathF.Max(df.HitStop, hitStop);

        if (df.HoldingId is not null)
            ReleaseClinchOf(defender, emitEvent: true);

        var heldByAttacker = move == MeleeMove.Knee &&
                             string.Equals(df.HeldById, attackerId, StringComparison.OrdinalIgnoreCase);
        if (heldByAttacker)
            df.Escape = MathF.Max(0f, df.Escape - Config.EscapeKneeLoss);
        else if (df.HeldById is not null)
            ReleaseClinchOf(defender, emitEvent: true);

        ApplyDamageNonLethal(defender, damage);
        var knockedOut = defender.Mind.AddDaze(daze, Config.Daze);
        df.LieDir = nx >= 0f ? 1 : -1;

        _events.Add(new MeleeEvent(MeleeEventKind.Hit, attackerId, defender.Id, move,
            defender.X, defender.Y, nx, ny, Daze: daze, Damage: damage, Result: res, Trauma: trauma));

        if (knockedOut)
        {
            ReleaseClinchOf(defender, emitEvent: true);
            df.ClearMove();
            df.KnockVx = nx * MathF.Max(55f, knockback);
            df.KnockVy = ny * MathF.Max(55f, knockback);
            df.Enter(FighterState.Unconscious, defender.Mind.KnockoutTimer);
            df.Angle = df.LieDir * MathF.PI * 0.5f;
            _events.Add(new MeleeEvent(MeleeEventKind.KnockedOut, defender.Id, attackerId, move,
                defender.X, defender.Y, nx, ny, Daze: daze, Damage: damage, Result: res, Trauma: MathF.Max(trauma, 0.24f)));
            return res;
        }

        if (heldByAttacker)
            return res;

        if (!df.OnGround)
        {
            df.KnockVx = nx * knockback;
            df.KnockVy = ny * knockback;
            if (knockdown > 0f)
            {
                df.ClearMove();
                df.Enter(FighterState.Down, knockdown);
                df.Angle = df.LieDir * MathF.PI * 0.5f;
                _events.Add(new MeleeEvent(MeleeEventKind.KnockedDown, defender.Id, attackerId, move,
                    defender.X, defender.Y, nx, ny, Daze: daze, Damage: damage));
            }
            else if (stagger > 0f)
            {
                df.ClearMove();
                df.Enter(FighterState.Stagger, stagger);
            }
        }

        return res;
    }

    /// <summary>Applies a remote grab onto a locally simulated fighter (enters Held linked to the remote holder).</summary>
    public bool ApplyRemoteGrab(string attackerId, string targetId, float dirX, float dirY, bool rearHold)
    {
        if (!_actors.TryGetValue(targetId, out var defender) || defender.IsRemote || defender.Health.IsDead)
            return false;
        var df = defender.Fighter;
        if (df.State is FighterState.Airborne or FighterState.Down or FighterState.Unconscious
            or FighterState.Dodge or FighterState.Clinch or FighterState.Held || df.Invulnerable > 0f)
            return false;

        var (nx, ny) = Normalize(dirX, dirY, -defender.FaceX, -defender.FaceY);
        df.ClearMove();
        df.HeldById = attackerId;
        df.RearHold = rearHold;
        df.Escape = 0f;
        df.RemoteHoldLost = 0f;
        df.State = FighterState.Held;
        df.Timer = 0f;
        df.Length = 0f;
        df.DirX = nx;
        df.DirY = ny;
        if (!rearHold)
        {
            defender.FaceX = -nx;
            defender.FaceY = -ny;
        }

        if (_actors.TryGetValue(attackerId, out var holder))
        {
            holder.Fighter.HoldingId = defender.Id;
            holder.Fighter.DirX = nx;
            holder.Fighter.DirY = ny;
        }

        _events.Add(new MeleeEvent(MeleeEventKind.Grabbed, attackerId, defender.Id, MeleeMove.Grab,
            defender.X, defender.Y, nx, ny, Result: HitResult.Grabbed, Trauma: 0.05f));
        return true;
    }

    /// <summary>Launches a locally simulated fighter into a throw, suplex, or takedown initiated by a remote peer.</summary>
    public bool ApplyRemoteSlam(
        string attackerId,
        string targetId,
        MeleeMove move,
        float dirX,
        float dirY,
        float daze,
        int damage,
        float knockdown,
        float trauma)
    {
        if (!_actors.TryGetValue(targetId, out var held) || held.IsRemote || held.Health.IsDead)
            return false;

        var df = held.Fighter;
        if (_actors.TryGetValue(attackerId, out var holder) &&
            string.Equals(holder.Fighter.HoldingId, held.Id, StringComparison.OrdinalIgnoreCase))
        {
            ClearHoldLinks(holder, held);
        }
        else
        {
            df.HeldById = null;
            df.RearHold = false;
            df.Escape = 0f;
        }

        var (nx, ny) = Normalize(dirX, dirY, df.DirX, df.DirY);
        var holderX = _actors.TryGetValue(attackerId, out var h) ? h.X : held.X - nx * Config.ClinchDistance;
        var holderY = h is not null ? h.Y : held.Y - ny * Config.ClinchDistance;

        df.ClearMove();
        df.AirFromX = held.X;
        df.AirFromY = held.Y;
        df.AirTime = 0f;
        df.ThrownById = attackerId;
        df.ThrownBy = move;
        df.Landing = new HitOutcome(HitResult.Hit, daze, damage, 0f, 0f, 0f, knockdown);

        if (move == MeleeMove.Throw)
        {
            df.AirToX = held.X + nx * Config.ThrowDistance;
            df.AirToY = held.Y + ny * Config.ThrowDistance;
            df.AirDuration = Config.ThrowSeconds;
            df.AirPeak = Config.ThrowHeight;
            df.LieDir = nx >= 0f ? 1 : -1;
            df.AirSpin = df.LieDir * MathF.PI * 0.5f;
        }
        else if (move == MeleeMove.Suplex)
        {
            df.AirToX = holderX - nx * 18f;
            df.AirToY = holderY - ny * 18f;
            df.AirDuration = Config.SuplexSeconds;
            df.AirPeak = Config.SuplexHeight;
            df.LieDir = nx >= 0f ? -1 : 1;
            df.AirSpin = df.LieDir * MathF.PI * 1.5f;
        }
        else
        {
            df.AirToX = holderX + nx * 14f;
            df.AirToY = holderY + ny * 14f;
            df.AirDuration = Config.TakedownSeconds;
            df.AirPeak = 5f;
            df.LieDir = nx >= 0f ? 1 : -1;
            df.AirSpin = df.LieDir * MathF.PI * 0.5f;
        }

        df.Enter(FighterState.Airborne, df.AirDuration);
        _events.Add(new MeleeEvent(MeleeEventKind.Thrown, attackerId, held.Id, move,
            held.X, held.Y, nx, ny, Trauma: trauma));
        return true;
    }

    /// <summary>Frees a locally held fighter when their remote holder releases or gets interrupted.</summary>
    public void ApplyRemoteRelease(string attackerId, string targetId, float dirX, float dirY, bool shove)
    {
        if (!_actors.TryGetValue(targetId, out var held) || held.IsRemote)
            return;
        if (!string.Equals(held.Fighter.HeldById, attackerId, StringComparison.OrdinalIgnoreCase))
            return;

        var (nx, ny) = Normalize(dirX, dirY, 1f, 0f);
        held.Fighter.HeldById = null;
        held.Fighter.RearHold = false;
        held.Fighter.Escape = 0f;
        if (held.Fighter.State == FighterState.Held)
        {
            held.Fighter.State = FighterState.Idle;
            held.Fighter.Timer = 0f;
            held.Fighter.Length = 0f;
        }

        if (shove)
        {
            var rel = Config.Move(MeleeMove.Release);
            held.Fighter.KnockVx = nx * rel.Knockback;
            held.Fighter.KnockVy = ny * rel.Knockback;
            if (rel.Stagger > 0f)
                held.Fighter.Enter(FighterState.Stagger, rel.Stagger);
        }

        _events.Add(new MeleeEvent(MeleeEventKind.Released, attackerId, held.Id, MeleeMove.Release,
            held.X, held.Y, nx, ny));
    }

    /// <summary>Applies a remote held victim breaking out of a local holder's clinch.</summary>
    public void ApplyRemoteBreakFree(string breakerId, string holderId, float dirX, float dirY)
    {
        if (!_actors.TryGetValue(holderId, out var holder) || holder.IsRemote)
            return;
        if (!string.Equals(holder.Fighter.HoldingId, breakerId, StringComparison.OrdinalIgnoreCase))
            return;

        if (_actors.TryGetValue(breakerId, out var breaker))
            ClearHoldLinks(holder, breaker);
        else
        {
            holder.Fighter.HoldingId = null;
            holder.Fighter.RearHold = false;
            holder.Fighter.ClinchTime = 0f;
        }

        var (nx, ny) = Normalize(dirX, dirY, holder.Fighter.DirX, holder.Fighter.DirY);
        holder.Fighter.ClearMove();
        holder.Fighter.Enter(FighterState.Stagger, Config.BreakStagger);
        holder.Fighter.KnockVx = -nx * 75f;
        holder.Fighter.KnockVy = -ny * 75f;
        _events.Add(new MeleeEvent(MeleeEventKind.BreakFree, breakerId, holder.Id, MeleeMove.None,
            holder.X, holder.Y, nx, ny));
    }

    /// <summary>True when the melee state machine owns this body's movement this frame.</summary>
    public bool ControlsMovement(string id)
    {
        if (!_actors.TryGetValue(id, out var actor))
            return false;
        return actor.Fighter.IsGettingUp ||
               actor.Fighter.State is not (FighterState.Idle or FighterState.Guard or FighterState.Clinch);
    }

    /// <summary>Walking speed multiplier from guard, clinch or grogginess (0 when movement-locked).</summary>
    public float MoveSpeedScale(string id)
    {
        if (!_actors.TryGetValue(id, out var actor))
            return 1f;
        if (actor.Fighter.IsGettingUp)
            return 0f;
        var s = actor.Fighter.State;
        if (s is not (FighterState.Idle or FighterState.Guard or FighterState.Clinch))
            return 0f;
        var scale = actor.Mind.SpeedScale(Config.Daze);
        if (s == FighterState.Guard)
            scale *= Config.GuardSpeed;
        else if (s == FighterState.Clinch)
            scale *= Config.ClinchWalkSpeed;
        return scale;
    }

    /// <summary>True if the actor is currently in any non-idle melee pose or knocked out.</summary>
    public bool IsBusy(string id) =>
        _actors.TryGetValue(id, out var a) && (a.Fighter.State != FighterState.Idle || a.Mind.IsUnconscious);

    /// <summary>True when any player fighter is in hit-stop (optional scene freeze / impact feel).</summary>
    public bool AnyPlayerHitStop()
    {
        for (var i = 0; i < _order.Count; i++)
        {
            if (_order[i].IsPlayer && _order[i].Fighter.HitStop > 0f)
                return true;
        }

        return false;
    }

    /// <summary>Resets a single actor's melee state (respawn, revive, teleport, detention).</summary>
    public void ResetActor(string id, bool clearConsciousness = true)
    {
        if (!_actors.TryGetValue(id, out var actor))
            return;
        ReleaseClinchOf(actor, emitEvent: false);
        var f = actor.Fighter;
        f.State = FighterState.Idle;
        f.Timer = 0f;
        f.Length = 0f;
        f.HitStop = 0f;
        f.GetUpTimer = 0f;
        f.Invulnerable = 0f;
        f.KnockVx = 0f;
        f.KnockVy = 0f;
        f.Z = 0f;
        f.Angle = 0f;
        f.Buffered = MeleeButton.None;
        f.BufferTimer = 0f;
        f.ComboStep = 0;
        f.ComboTimer = 0f;
        f.ClearMove();
        if (clearConsciousness)
            actor.Mind.Reset();
    }

    /// <summary>Removes all actors and clears transient melee state (map switch).</summary>
    public void Reset()
    {
        _actors.Clear();
        _order.Clear();
        _events.Clear();
    }

    public void Step(float dt, IMeleeWorld world)
    {
        if (dt <= 0f)
            return;

        PruneUnseen();

        for (var i = 0; i < _order.Count; i++)
            StepActor(_order[i], dt, world);
    }

    private void PruneUnseen()
    {
        for (var i = _order.Count - 1; i >= 0; i--)
        {
            var actor = _order[i];
            if (actor.Seen)
                continue;
            ReleaseClinchOf(actor, emitEvent: false);
            _actors.Remove(actor.Id);
            _order.RemoveAt(i);
        }
    }

    private void StepActor(MeleeActor actor, float dt, IMeleeWorld world)
    {
        var f = actor.Fighter;

        if (actor.IsRemote)
            return;

        if (actor.Health.IsDead)
        {
            if (f.State != FighterState.Idle || f.HoldingId is not null || f.HeldById is not null)
                ResetActor(actor.Id, clearConsciousness: false);
            return;
        }

        // 1. Consciousness & unconscious timer
        var mindChange = actor.Mind.Tick(dt, Config.Daze);
        if (mindChange == ConsciousnessChange.WokeUp)
        {
            _events.Add(new MeleeEvent(MeleeEventKind.WokeUp, actor.Id, null, MeleeMove.None, actor.X, actor.Y));
            if (f.State == FighterState.Unconscious)
            {
                f.State = FighterState.Idle;
                f.Timer = 0f;
                f.Length = 0f;
                f.Angle = 0f;
                f.Z = 0f;
                f.GetUpTimer = MathF.Max(0f, Config.GetUpSeconds);
                f.ClearMove();
                _events.Add(new MeleeEvent(MeleeEventKind.GotUp, actor.Id, null, MeleeMove.None, actor.X, actor.Y));
            }
        }
        else if (actor.Mind.IsUnconscious && f.State != FighterState.Unconscious && f.State != FighterState.Airborne)
        {
            ReleaseClinchOf(actor, emitEvent: true);
            f.ClearMove();
            f.Enter(FighterState.Unconscious, actor.Mind.KnockoutTimer);
            f.Angle = f.LieDir * MathF.PI * 0.5f;
            f.Z = 0f;
        }

        // 2. Hit-stop freeze
        if (f.HitStop > 0f)
        {
            f.HitStop = MathF.Max(0f, f.HitStop - dt);
            CaptureInputBuffer(actor, dt);
            return;
        }

        // 3. Passive timers & input buffering
        f.GetUpTimer = MathF.Max(0f, f.GetUpTimer - dt);
        f.Invulnerable = MathF.Max(0f, f.Invulnerable - dt);
        f.DodgeCooldown = MathF.Max(0f, f.DodgeCooldown - dt);
        if (f.ComboTimer > 0f)
        {
            f.ComboTimer = MathF.Max(0f, f.ComboTimer - dt);
            if (f.ComboTimer <= 0f)
                f.ComboStep = 0;
        }

        CaptureInputBuffer(actor, dt);

        // 4. Knockback slide
        if (f.State is not (FighterState.Airborne or FighterState.Held) &&
            (MathF.Abs(f.KnockVx) > 0.5f || MathF.Abs(f.KnockVy) > 0.5f))
        {
            world.Move(actor, f.KnockVx * dt, f.KnockVy * dt);
            var decay = MathF.Exp(-Config.KnockbackDecay * dt);
            f.KnockVx *= decay;
            f.KnockVy *= decay;
            if (f.KnockVx * f.KnockVx + f.KnockVy * f.KnockVy < 1f)
            {
                f.KnockVx = 0f;
                f.KnockVy = 0f;
            }
        }

        // 5. State machine
        switch (f.State)
        {
            case FighterState.Unconscious:
                f.Timer = actor.Mind.KnockoutTimer;
                f.Length = MathF.Max(f.Length, actor.Mind.KnockoutDuration);
                f.Angle = f.LieDir * MathF.PI * 0.5f;
                f.Z = 0f;
                break;

            case FighterState.Airborne:
                StepAirborne(actor, dt, world);
                break;

            case FighterState.Down:
                f.Angle = f.LieDir * MathF.PI * 0.5f;
                f.Z = 0f;
                f.Timer -= dt;
                if (f.Timer <= 0f)
                {
                    if (actor.Mind.IsUnconscious)
                    {
                        f.Enter(FighterState.Unconscious, actor.Mind.KnockoutTimer);
                    }
                    else
                    {
                        f.State = FighterState.Idle;
                        f.Timer = 0f;
                        f.Length = 0f;
                        f.Angle = 0f;
                        f.GetUpTimer = MathF.Max(0f, Config.GetUpSeconds);
                        f.ClearMove();
                        _events.Add(new MeleeEvent(MeleeEventKind.GotUp, actor.Id, null, MeleeMove.None, actor.X, actor.Y));
                    }
                }
                break;

            case FighterState.Stagger:
                f.Timer -= dt;
                if (f.Timer <= 0f)
                {
                    f.State = FighterState.Idle;
                    f.Timer = 0f;
                    f.Length = 0f;
                    f.ClearMove();
                }
                break;

            case FighterState.Dodge:
                StepDodge(actor, dt, world);
                break;

            case FighterState.Held:
                StepHeld(actor, dt, world);
                break;

            case FighterState.Windup:
                StepWindup(actor, dt, world);
                break;

            case FighterState.Active:
                StepActive(actor, dt, world);
                break;

            case FighterState.Recovery:
                StepRecovery(actor, dt);
                break;

            case FighterState.Clinch:
                StepClinch(actor, dt, world);
                break;

            case FighterState.Guard:
            case FighterState.Idle:
                StepReady(actor, world);
                break;
        }
    }

    private void CaptureInputBuffer(MeleeActor actor, float dt)
    {
        var f = actor.Fighter;
        var inp = actor.Input;
        var guardPressed = inp.Guard && !f.GuardWasDown;
        f.GuardWasDown = inp.Guard;

        if (f.BufferTimer > 0f)
        {
            f.BufferTimer = MathF.Max(0f, f.BufferTimer - dt);
            if (f.BufferTimer <= 0f)
                f.Buffered = MeleeButton.None;
        }

        if (inp.Attack)
        {
            f.Buffered = MeleeButton.Attack;
            f.BufferTimer = Config.InputBuffer;
        }
        else if (inp.Grab)
        {
            f.Buffered = MeleeButton.Grab;
            f.BufferTimer = Config.InputBuffer;
        }
        else if (guardPressed && (f.State == FighterState.Clinch || HasMoveInput(inp)))
        {
            f.Buffered = MeleeButton.Guard;
            f.BufferTimer = Config.InputBuffer;
        }
    }

    private void StepReady(MeleeActor actor, IMeleeWorld world)
    {
        var f = actor.Fighter;
        if (f.IsGettingUp)
            return;
        var inp = actor.Input;

        if (f.Buffered != MeleeButton.None)
        {
            var btn = f.Buffered;
            if (TryStartMove(actor, btn, world))
            {
                f.Buffered = MeleeButton.None;
                f.BufferTimer = 0f;
                return;
            }
        }

        if (inp.Guard)
        {
            if (f.State != FighterState.Guard)
            {
                f.State = FighterState.Guard;
                f.Timer = 0f;
                f.Length = 0f;
            }

            if (HasVec(inp.AimX, inp.AimY))
            {
                var (ax, ay) = Normalize(inp.AimX, inp.AimY, actor.FaceX, actor.FaceY);
                f.DirX = ax;
                f.DirY = ay;
                actor.FaceX = ax;
                actor.FaceY = ay;
            }
            else
            {
                f.DirX = actor.FaceX;
                f.DirY = actor.FaceY;
            }
        }
        else if (f.State == FighterState.Guard)
        {
            f.State = FighterState.Idle;
            f.Timer = 0f;
            f.Length = 0f;
        }
    }

    private void StepClinch(MeleeActor actor, float dt, IMeleeWorld world)
    {
        var f = actor.Fighter;
        var held = ValidateHeldTarget(actor);
        if (held is null)
            return;

        f.ClinchTime += dt;
        if (f.ClinchTime >= Config.ClinchMaxSeconds || (held.IsRemote && Distance(actor, held) > 42f))
        {
            ReleaseClinch(actor, held, shove: false);
            return;
        }

        // Keep held actor locked in front of holder
        PositionHeldActor(actor, held, world);

        if (f.Buffered != MeleeButton.None)
        {
            var btn = f.Buffered;
            if (TryStartMove(actor, btn, world))
            {
                f.Buffered = MeleeButton.None;
                f.BufferTimer = 0f;
            }
        }
    }

    private void StepHeld(MeleeActor actor, float dt, IMeleeWorld world)
    {
        var f = actor.Fighter;
        if (f.HeldById is null || !_actors.TryGetValue(f.HeldById, out var holder) || holder.Health.IsDead)
        {
            f.HeldById = null;
            f.RearHold = false;
            f.Escape = 0f;
            f.State = FighterState.Idle;
            f.Timer = 0f;
            f.Length = 0f;
            return;
        }

        if (!holder.IsRemote && holder.Fighter.HoldingId != actor.Id)
        {
            f.HeldById = null;
            f.RearHold = false;
            f.Escape = 0f;
            f.State = FighterState.Idle;
            f.Timer = 0f;
            f.Length = 0f;
            return;
        }

        // A remote holder whose own machine has stopped holding (its release never arrived, or the grab never
        // landed there) shows it in its pose: past a short grace for the pose to catch up, let go here too.
        if (holder.IsRemote)
        {
            var holderHolding = holder.Fighter.State is FighterState.Clinch or FighterState.Windup
                or FighterState.Active or FighterState.Recovery;
            f.RemoteHoldLost = holderHolding ? 0f : f.RemoteHoldLost + dt;
        }

        // If a remote holder drifted far away (teleported/left) or is knocked down/out, release cleanly
        if (holder.IsRemote && (holder.Fighter.OnGround || holder.Fighter.State == FighterState.Stagger ||
                                Distance(holder, actor) > 42f || f.RemoteHoldLost > RemoteHoldGraceSeconds))
        {
            f.RemoteHoldLost = 0f;
            f.HeldById = null;
            f.RearHold = false;
            f.Escape = 0f;
            f.State = FighterState.Idle;
            f.Timer = 0f;
            f.Length = 0f;
            return;
        }

        // Decay struggle, add on any melee button press
        f.Escape = MathF.Max(0f, f.Escape - Config.EscapeDecay * dt);
        var inp = actor.Input;
        var struggled = inp.Attack || inp.Grab || (inp.Guard && f.BufferTimer >= Config.InputBuffer - dt * 1.5f);
        if (struggled)
            f.Escape += Config.EscapePerPress;

        // Can break free while holder isn't mid-slam Active frame
        var holderMidSlam = !holder.IsRemote && holder.Fighter.State == FighterState.Active && MeleeMoves.IsSlam(holder.Fighter.Move);
        if (f.Escape >= 1f && !holderMidSlam)
        {
            var (dx, dy) = DirectionBetween(holder, actor);
            ClearHoldLinks(holder, actor);
            if (!holder.IsRemote)
            {
                holder.Fighter.ClearMove();
                holder.Fighter.Enter(FighterState.Stagger, Config.BreakStagger);
                holder.Fighter.KnockVx = -dx * 75f;
                holder.Fighter.KnockVy = -dy * 75f;
            }
            f.State = FighterState.Idle;
            f.Timer = 0f;
            f.Length = 0f;
            f.KnockVx = dx * 85f;
            f.KnockVy = dy * 85f;
            _events.Add(new MeleeEvent(MeleeEventKind.BreakFree, actor.Id, holder.Id, MeleeMove.None,
                actor.X, actor.Y, dx, dy));
            return;
        }

        // Keep synced if holder is winding up a clinch move (knee/takedown/throw/suplex)
        PositionHeldActor(holder, actor, world);
    }

    private void StepDodge(MeleeActor actor, float dt, IMeleeWorld world)
    {
        var f = actor.Fighter;
        var dur = MathF.Max(0.05f, Config.DodgeSeconds);
        var speed = Config.DodgeDistance / dur;
        world.Move(actor, f.DirX * speed * dt, f.DirY * speed * dt);
        f.Timer -= dt;
        if (f.Timer <= 0f)
        {
            var rec = Config.Move(MeleeMove.Dodge).Recovery;
            if (rec > 0f)
            {
                f.Move = MeleeMove.Dodge;
                f.Enter(FighterState.Recovery, rec);
            }
            else
            {
                f.State = FighterState.Idle;
                f.Timer = 0f;
                f.Length = 0f;
                f.ClearMove();
            }
        }
    }

    private void StepWindup(MeleeActor actor, float dt, IMeleeWorld world)
    {
        var f = actor.Fighter;
        var data = Config.Move(f.Move);

        // If executing a clinch move, verify held partner is still held
        if (f.HoldingId is not null)
        {
            var held = ValidateHeldTarget(actor);
            if (held is null)
            {
                f.ClearMove();
                return;
            }
            PositionHeldActor(actor, held, world);
        }

        StepLunge(actor, data, dt, world);

        f.Timer -= dt;
        if (f.Timer > 0f)
            return;

        f.Enter(FighterState.Active, MathF.Max(0.01f, data.Active));
        _events.Add(new MeleeEvent(MeleeEventKind.Swing, actor.Id, f.TargetId, f.Move,
            actor.X, actor.Y, f.DirX, f.DirY));

        // Clinch finishers resolve immediately on entering Active
        if (f.HoldingId is not null)
        {
            var held = ValidateHeldTarget(actor);
            if (held is null)
                return;

            if (f.Move == MeleeMove.Release)
            {
                f.Connected = true;
                ReleaseClinch(actor, held, shove: true);
                f.Enter(FighterState.Recovery, data.Recovery);
            }
            else if (MeleeMoves.IsSlam(f.Move))
            {
                f.Connected = true;
                ExecuteSlam(actor, held, f.Move, data);
                f.Enter(FighterState.Recovery, data.Recovery);
            }
        }
    }

    private void StepActive(MeleeActor actor, float dt, IMeleeWorld world)
    {
        var f = actor.Fighter;
        var data = Config.Move(f.Move);
        StepLunge(actor, data, dt, world);

        if (!f.Connected)
        {
            if (f.Move == MeleeMove.Knee && f.HoldingId is not null)
            {
                var held = ValidateHeldTarget(actor);
                if (held is not null)
                    ResolveStrikeOnTarget(actor, held, f.Move, data, f.DirX, f.DirY, world);
            }
            else if (MeleeMoves.IsStrike(f.Move) || MeleeMoves.IsGrabAttempt(f.Move) || f.Move == MeleeMove.Shove)
            {
                TryConnectConeMove(actor, f.Move, data, world);
            }
        }

        // If Grab succeeded, actor already transitioned to Clinch
        if (f.State != FighterState.Active)
            return;

        f.Timer -= dt;
        if (f.Timer > 0f)
            return;

        if (!f.Connected && (MeleeMoves.IsStrike(f.Move) || MeleeMoves.IsGrabAttempt(f.Move) || f.Move == MeleeMove.Shove))
        {
            _events.Add(new MeleeEvent(MeleeEventKind.Whiff, actor.Id, null, f.Move,
                actor.X, actor.Y, f.DirX, f.DirY));
        }

        f.Enter(FighterState.Recovery, MathF.Max(0f, data.Recovery));
    }

    private void StepRecovery(MeleeActor actor, float dt)
    {
        var f = actor.Fighter;
        f.Timer -= dt;
        if (f.Timer > 0f)
            return;

        var stillHolding = f.HoldingId is not null &&
                           _actors.TryGetValue(f.HoldingId, out var h) &&
                           !h.Health.IsDead &&
                           h.Fighter.HeldById == actor.Id;

        f.ClearMove();
        if (stillHolding)
        {
            f.State = FighterState.Clinch;
            f.Timer = 0f;
            f.Length = 0f;
        }
        else
        {
            f.State = FighterState.Idle;
            f.Timer = 0f;
            f.Length = 0f;
        }
    }

    private void StepAirborne(MeleeActor actor, float dt, IMeleeWorld world)
    {
        var f = actor.Fighter;
        f.AirTime += dt;
        var dur = MathF.Max(0.05f, f.AirDuration);
        var t = Math.Clamp(f.AirTime / dur, 0f, 1f);

        var targetX = f.AirFromX + (f.AirToX - f.AirFromX) * t;
        var targetY = f.AirFromY + (f.AirToY - f.AirFromY) * t;
        var dx = targetX - actor.X;
        var dy = targetY - actor.Y;
        var wantDist = MathF.Sqrt(dx * dx + dy * dy);
        var moved = world.Move(actor, dx, dy);

        // Wall slam mid-flight
        var hitWall = wantDist > 0.45f && moved < wantDist * 0.35f && t < 0.92f;
        if (hitWall)
        {
            f.Landing = f.Landing with
            {
                Daze = f.Landing.Daze + Config.WallSlamDaze,
                KnockdownSeconds = MathF.Max(f.Landing.KnockdownSeconds, 1.3f)
            };
            LandAirborne(actor, wallSlam: true);
            return;
        }

        f.Z = 4f * f.AirPeak * t * (1f - t);
        f.Angle = f.AirSpin * t;

        // Bowl over standing bystanders along throw trajectory
        if (f.ThrownBy == MeleeMove.Throw && Config.BowlRadius > 0f && t is > 0.1f and < 0.95f)
        {
            var r2 = Config.BowlRadius * Config.BowlRadius;
            for (var i = 0; i < _order.Count; i++)
            {
                var other = _order[i];
                if (ReferenceEquals(other, actor) || other.Health.IsDead ||
                    string.Equals(other.Id, f.ThrownById, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (other.Fighter.State is FighterState.Down or FighterState.Unconscious or FighterState.Airborne)
                    continue;
                if (other.Fighter.Invulnerable > 0f || other.Fighter.State == FighterState.Dodge)
                    continue;
                var bx = other.X - actor.X;
                var by = other.Y - actor.Y;
                if (bx * bx + by * by > r2)
                    continue;
                var bowlKey = $"{actor.Id}->{other.Id}:{f.AirFromX:F0}";
                if (!_bowledThisFlight.Add(bowlKey))
                    continue;
                if (_bowledThisFlight.Count > 64)
                    _bowledThisFlight.Clear();

                ReleaseClinchOf(other, emitEvent: true);
                var (pdx, pdy) = Normalize(dx, dy, 1f, 0f);
                other.Fighter.ClearMove();
                other.Fighter.KnockVx = pdx * 95f;
                other.Fighter.KnockVy = pdy * 95f;
                other.Fighter.LieDir = pdx >= 0f ? 1 : -1;
                var ko = other.Mind.AddDaze(10f, Config.Daze);
                if (ko)
                {
                    other.Fighter.Enter(FighterState.Unconscious, other.Mind.KnockoutTimer);
                    _events.Add(new MeleeEvent(MeleeEventKind.KnockedOut, other.Id, f.ThrownById, MeleeMove.Throw,
                        other.X, other.Y, pdx, pdy, Daze: 10f, Trauma: 0.16f));
                }
                else
                {
                    other.Fighter.Enter(FighterState.Down, 0.85f);
                    _events.Add(new MeleeEvent(MeleeEventKind.KnockedDown, other.Id, f.ThrownById, MeleeMove.Throw,
                        other.X, other.Y, pdx, pdy, Daze: 10f, Trauma: 0.1f));
                }
            }
        }

        if (t >= 1f)
            LandAirborne(actor, wallSlam: false);
    }

    private void LandAirborne(MeleeActor actor, bool wallSlam)
    {
        var f = actor.Fighter;
        f.Z = 0f;
        f.Angle = f.LieDir * MathF.PI * 0.5f;

        var outcome = f.Landing;
        var attackerId = f.ThrownById;
        var move = f.ThrownBy;
        f.ThrownById = null;
        f.ThrownBy = MeleeMove.None;
        f.Landing = default;

        ApplyDamageNonLethal(actor, outcome.Damage);
        var ko = actor.Mind.AddDaze(outcome.Daze, Config.Daze);
        var trauma = wallSlam ? 0.3f : Config.Move(move).Trauma;

        _events.Add(new MeleeEvent(MeleeEventKind.Landed, actor.Id, attackerId, move,
            actor.X, actor.Y, f.DirX, f.DirY, Daze: outcome.Daze, Damage: outcome.Damage, Trauma: trauma));

        if (ko || actor.Mind.IsUnconscious)
        {
            f.Enter(FighterState.Unconscious, actor.Mind.KnockoutTimer);
            if (ko)
            {
                _events.Add(new MeleeEvent(MeleeEventKind.KnockedOut, actor.Id, attackerId, move,
                    actor.X, actor.Y, f.DirX, f.DirY, Daze: outcome.Daze, Damage: outcome.Damage, Trauma: MathF.Max(trauma, 0.25f)));
            }
        }
        else
        {
            var downTime = MathF.Max(0.4f, outcome.KnockdownSeconds);
            f.Enter(FighterState.Down, downTime);
            _events.Add(new MeleeEvent(MeleeEventKind.KnockedDown, actor.Id, attackerId, move,
                actor.X, actor.Y, f.DirX, f.DirY, Daze: outcome.Daze, Damage: outcome.Damage));
        }
    }

    private bool TryStartMove(MeleeActor actor, MeleeButton button, IMeleeWorld world)
    {
        var f = actor.Fighter;
        var inp = actor.Input;
        var holding = f.State == FighterState.Clinch && f.HoldingId is not null;
        MeleeActor? target = holding ? ValidateHeldTarget(actor) : FindBestTarget(actor, world);
        if (holding && target is null)
            return false;

        var (aimX, aimY) = ResolveAimDir(actor, target, inp);
        var moveLen = MathF.Sqrt(inp.MoveX * inp.MoveX + inp.MoveY * inp.MoveY);
        var moving = moveLen > 0.15f;
        float mx = moving ? inp.MoveX / moveLen : 0f;
        float my = moving ? inp.MoveY / moveLen : 0f;

        var dist = target is not null ? Distance(actor, target) : float.MaxValue;
        var (toTx, toTy) = target is not null ? DirectionBetween(actor, target) : (aimX, aimY);
        var moveDot = moving ? mx * toTx + my * toTy : 0f;

        var ctx = new MeleeContext
        {
            HasTarget = target is not null,
            Distance = dist,
            Holding = holding,
            Held = f.State == FighterState.Held,
            TargetDown = target is not null && target.Fighter.OnGround,
            TargetUnconscious = target is not null && target.Mind.IsUnconscious,
            Behind = target is not null && MeleeResolver.IsBehind(target.FaceX, target.FaceY, toTx, toTy),
            MovingToward = moving && moveDot >= 0.45f,
            MovingAway = moving && moveDot <= -0.45f,
            Moving = moving,
            Sprinting = inp.Sprint,
            ComboStep = f.ComboStep,
            DodgeReady = f.DodgeCooldown <= 0f
        };

        var move = MoveSelector.Select(button, in ctx, Config);
        if (move == MeleeMove.None)
            return false;

        if (move == MeleeMove.Dodge)
        {
            var (dx, dy) = moving ? (mx, my) : (-actor.FaceX, -actor.FaceY);
            f.Move = MeleeMove.Dodge;
            f.DirX = dx;
            f.DirY = dy;
            f.Invulnerable = Config.DodgeInvulnerable;
            f.DodgeCooldown = Config.DodgeCooldown;
            f.Enter(FighterState.Dodge, MathF.Max(0.05f, Config.DodgeSeconds));
            _events.Add(new MeleeEvent(MeleeEventKind.Dodged, actor.Id, null, MeleeMove.Dodge,
                actor.X, actor.Y, dx, dy));
            return true;
        }

        // Choose attack direction: for throws/takedowns use movement direction if moving, else facing/aim
        var (dirX, dirY) = move == MeleeMove.Throw && moving
            ? (mx, my)
            : (target is not null && dist <= Config.TargetRange + 8f ? (toTx, toTy) : (aimX, aimY));

        var data = Config.Move(move);
        f.Move = move;
        f.DirX = dirX;
        f.DirY = dirY;
        actor.FaceX = dirX;
        actor.FaceY = dirY;
        f.TargetId = target?.Id;
        f.Connected = false;
        f.LungeLeft = data.Lunge;

        if (move is MeleeMove.Jab or MeleeMove.Cross or MeleeMove.Hook)
        {
            f.ComboStep = move == MeleeMove.Jab ? 1 : move == MeleeMove.Cross ? 2 : 0;
            f.ComboTimer = Config.ComboWindow + data.Windup + data.Active + data.Recovery;
        }
        else if (move != MeleeMove.Knee)
        {
            f.ComboStep = 0;
            f.ComboTimer = 0f;
        }

        f.Enter(FighterState.Windup, MathF.Max(0.01f, data.Windup));
        return true;
    }

    private void TryConnectConeMove(MeleeActor attacker, MeleeMove move, MoveData data, IMeleeWorld world)
    {
        var f = attacker.Fighter;
        var halfArcCos = MathF.Cos(Math.Clamp(data.Arc, 10f, 360f) * 0.5f * MathF.PI / 180f);
        MeleeActor? best = null;
        var bestScore = float.MaxValue;

        for (var i = 0; i < _order.Count; i++)
        {
            var candidate = _order[i];
            if (ReferenceEquals(candidate, attacker) || candidate.Health.IsDead)
                continue;
            if (!world.CanHit(attacker, candidate))
                continue;

            var dx = candidate.X - attacker.X;
            var dy = candidate.Y - attacker.Y;
            var dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist > data.Reach)
                continue;

            var (nx, ny) = dist > 0.001f ? (dx / dist, dy / dist) : (f.DirX, f.DirY);
            var dot = nx * f.DirX + ny * f.DirY;
            if (dist > 4f && dot < halfArcCos)
                continue;

            if (world.Blocked(attacker.X, attacker.Y, candidate.X, candidate.Y))
                continue;

            var preferredBonus = string.Equals(candidate.Id, f.TargetId, StringComparison.OrdinalIgnoreCase) ? -6f : 0f;
            var score = dist + preferredBonus;
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        if (best is null)
            return;

        var (hitDx, hitDy) = DirectionBetween(attacker, best);
        ResolveStrikeOnTarget(attacker, best, move, data, hitDx, hitDy, world);
    }

    private void ResolveStrikeOnTarget(
        MeleeActor attacker,
        MeleeActor defender,
        MeleeMove move,
        MoveData data,
        float dirX,
        float dirY,
        IMeleeWorld world)
    {
        var af = attacker.Fighter;
        var df = defender.Fighter;

        var view = new DefenderView(
            df.State,
            defender.FaceX,
            defender.FaceY,
            df.Invulnerable > 0f,
            defender.Mind.DazeFraction(Config.Daze));

        var outcome = MeleeResolver.Resolve(move, data, dirX, dirY, in view, Config);
        if (outcome.Result == HitResult.Whiff)
            return;

        if (outcome.Result == HitResult.Evaded)
        {
            af.Connected = true;
            _events.Add(new MeleeEvent(MeleeEventKind.Dodged, defender.Id, attacker.Id, move,
                defender.X, defender.Y, dirX, dirY, Result: HitResult.Evaded));
            return;
        }

        af.Connected = true;
        var midX = (attacker.X + defender.X) * 0.5f;
        var midY = (attacker.Y + defender.Y) * 0.5f;

        if (outcome.Result == HitResult.Grabbed)
        {
            // Interrupt defender's windup/guard/stagger and establish clinch
            ReleaseClinchOf(defender, emitEvent: true);
            df.ClearMove();
            af.HoldingId = defender.Id;
            af.ClinchTime = 0f;
            af.RearHold = MeleeResolver.IsBehind(defender.FaceX, defender.FaceY, dirX, dirY);
            af.DirX = dirX;
            af.DirY = dirY;
            af.HitStop = outcome.HitStop;
            af.ClearMove();
            af.State = FighterState.Clinch;
            af.Timer = 0f;
            af.Length = 0f;

            df.HeldById = attacker.Id;
            df.RearHold = af.RearHold;
            df.Escape = 0f;
            df.HitStop = outcome.HitStop;
            df.State = FighterState.Held;
            df.Timer = 0f;
            df.Length = 0f;
            if (!af.RearHold)
            {
                defender.FaceX = -dirX;
                defender.FaceY = -dirY;
            }
            PositionHeldActor(attacker, defender, world);

            _events.Add(new MeleeEvent(MeleeEventKind.Grabbed, attacker.Id, defender.Id, move,
                midX, midY, dirX, dirY, Result: HitResult.Grabbed, Trauma: 0.05f));
            return;
        }

        if (outcome.Result == HitResult.Blocked)
        {
            af.HitStop = outcome.HitStop;
            if (!defender.IsRemote)
            {
                df.HitStop = outcome.HitStop;
                df.KnockVx += dirX * outcome.Knockback;
                df.KnockVy += dirY * outcome.Knockback;
                defender.Mind.AddDaze(outcome.Daze, Config.Daze);
            }
            _events.Add(new MeleeEvent(MeleeEventKind.Blocked, attacker.Id, defender.Id, move,
                midX, midY, dirX, dirY, Daze: outcome.Daze, Result: HitResult.Blocked, Trauma: 0.04f));
            return;
        }

        // Clean hit or counter hit
        af.HitStop = outcome.HitStop;
        var trauma = data.Trauma * (outcome.Result == HitResult.Counter ? 1.4f : 1f);

        // Remote defender (LAN peer or guest hitting host-owned NPC): emit event for network relay without local authority mutation
        if (defender.IsRemote)
        {
            _events.Add(new MeleeEvent(MeleeEventKind.Hit, attacker.Id, defender.Id, move,
                midX, midY, dirX, dirY, Daze: outcome.Daze, Damage: outcome.Damage, Result: outcome.Result, Trauma: trauma));
            return;
        }

        df.HitStop = outcome.HitStop;

        // If defender was holding someone else, getting hit breaks their hold!
        if (df.HoldingId is not null)
            ReleaseClinchOf(defender, emitEvent: true);

        // Knee inside clinch drains held victim's struggle meter instead of breaking the clinch
        var inAttackerClinch = move == MeleeMove.Knee &&
                               string.Equals(af.HoldingId, defender.Id, StringComparison.OrdinalIgnoreCase);
        if (inAttackerClinch)
        {
            df.Escape = MathF.Max(0f, df.Escape - Config.EscapeKneeLoss);
        }
        else if (df.HeldById is not null)
        {
            // Third party hitting a held target frees them
            ReleaseClinchOf(defender, emitEvent: true);
        }

        ApplyDamageNonLethal(defender, outcome.Damage);
        var knockedOut = defender.Mind.AddDaze(outcome.Daze, Config.Daze);
        df.LieDir = dirX >= 0f ? 1 : -1;

        _events.Add(new MeleeEvent(MeleeEventKind.Hit, attacker.Id, defender.Id, move,
            midX, midY, dirX, dirY, Daze: outcome.Daze, Damage: outcome.Damage, Result: outcome.Result, Trauma: trauma));

        if (knockedOut)
        {
            ReleaseClinchOf(defender, emitEvent: true);
            df.ClearMove();
            df.KnockVx = dirX * MathF.Max(55f, outcome.Knockback);
            df.KnockVy = dirY * MathF.Max(55f, outcome.Knockback);
            df.Enter(FighterState.Unconscious, defender.Mind.KnockoutTimer);
            df.Angle = df.LieDir * MathF.PI * 0.5f;
            _events.Add(new MeleeEvent(MeleeEventKind.KnockedOut, defender.Id, attacker.Id, move,
                defender.X, defender.Y, dirX, dirY, Daze: outcome.Daze, Damage: outcome.Damage, Result: outcome.Result,
                Trauma: MathF.Max(trauma, 0.24f)));
            return;
        }

        if (inAttackerClinch)
            return;

        if (!df.OnGround)
        {
            df.KnockVx = dirX * outcome.Knockback;
            df.KnockVy = dirY * outcome.Knockback;

            if (outcome.KnockdownSeconds > 0f)
            {
                df.ClearMove();
                df.Enter(FighterState.Down, outcome.KnockdownSeconds);
                df.Angle = df.LieDir * MathF.PI * 0.5f;
                _events.Add(new MeleeEvent(MeleeEventKind.KnockedDown, defender.Id, attacker.Id, move,
                    defender.X, defender.Y, dirX, dirY, Daze: outcome.Daze, Damage: outcome.Damage));
            }
            else if (outcome.Stagger > 0f)
            {
                df.ClearMove();
                df.Enter(FighterState.Stagger, outcome.Stagger);
            }
        }
    }

    private void ExecuteSlam(MeleeActor holder, MeleeActor held, MeleeMove move, MoveData data)
    {
        var hf = holder.Fighter;
        var df = held.Fighter;
        var (dirX, dirY) = (hf.DirX, hf.DirY);

        ClearHoldLinks(holder, held);
        df.ClearMove();

        var view = new DefenderView(FighterState.Held, held.FaceX, held.FaceY, false, held.Mind.DazeFraction(Config.Daze));
        var outcome = MeleeResolver.Resolve(move, data, dirX, dirY, in view, Config);

        if (held.IsRemote)
        {
            hf.HitStop = data.HitStop * 0.5f;
            _events.Add(new MeleeEvent(MeleeEventKind.Thrown, holder.Id, held.Id, move,
                held.X, held.Y, dirX, dirY, Daze: outcome.Daze, Damage: outcome.Damage, Trauma: data.Trauma * 0.5f));
            return;
        }

        df.AirFromX = held.X;
        df.AirFromY = held.Y;
        df.AirTime = 0f;
        df.ThrownById = holder.Id;
        df.ThrownBy = move;
        df.Landing = outcome;

        if (move == MeleeMove.Throw)
        {
            df.AirToX = held.X + dirX * Config.ThrowDistance;
            df.AirToY = held.Y + dirY * Config.ThrowDistance;
            df.AirDuration = Config.ThrowSeconds;
            df.AirPeak = Config.ThrowHeight;
            df.LieDir = dirX >= 0f ? 1 : -1;
            df.AirSpin = df.LieDir * MathF.PI * 0.5f;
        }
        else if (move == MeleeMove.Suplex)
        {
            // Overhead arch landing behind the thrower!
            df.AirToX = holder.X - dirX * 18f;
            df.AirToY = holder.Y - dirY * 18f;
            df.AirDuration = Config.SuplexSeconds;
            df.AirPeak = Config.SuplexHeight;
            df.LieDir = dirX >= 0f ? -1 : 1;
            df.AirSpin = df.LieDir * MathF.PI * 1.5f;
        }
        else // Takedown
        {
            df.AirToX = holder.X + dirX * 14f;
            df.AirToY = holder.Y + dirY * 14f;
            df.AirDuration = Config.TakedownSeconds;
            df.AirPeak = 5f;
            df.LieDir = dirX >= 0f ? 1 : -1;
            df.AirSpin = df.LieDir * MathF.PI * 0.5f;
        }

        hf.HitStop = data.HitStop * 0.5f;
        df.Enter(FighterState.Airborne, df.AirDuration);

        _events.Add(new MeleeEvent(MeleeEventKind.Thrown, holder.Id, held.Id, move,
            held.X, held.Y, dirX, dirY, Trauma: data.Trauma * 0.5f));
    }

    private void ReleaseClinch(MeleeActor holder, MeleeActor held, bool shove)
    {
        var (dx, dy) = DirectionBetween(holder, held);
        ClearHoldLinks(holder, held);
        if (holder.Fighter.State == FighterState.Clinch)
        {
            holder.Fighter.State = FighterState.Idle;
            holder.Fighter.Timer = 0f;
            holder.Fighter.Length = 0f;
        }

        if (held.Fighter.State == FighterState.Held)
        {
            held.Fighter.State = FighterState.Idle;
            held.Fighter.Timer = 0f;
            held.Fighter.Length = 0f;
        }

        if (shove)
        {
            var rel = Config.Move(MeleeMove.Release);
            held.Fighter.KnockVx = dx * rel.Knockback;
            held.Fighter.KnockVy = dy * rel.Knockback;
            if (rel.Stagger > 0f)
                held.Fighter.Enter(FighterState.Stagger, rel.Stagger);
        }

        _events.Add(new MeleeEvent(MeleeEventKind.Released, holder.Id, held.Id, MeleeMove.Release,
            held.X, held.Y, dx, dy));
    }

    private void ReleaseClinchOf(MeleeActor actor, bool emitEvent)
    {
        var f = actor.Fighter;
        if (f.HoldingId is not null)
        {
            if (_actors.TryGetValue(f.HoldingId, out var held))
            {
                ClearHoldLinks(actor, held);
                if (held.Fighter.State == FighterState.Held)
                {
                    held.Fighter.State = FighterState.Idle;
                    held.Fighter.Timer = 0f;
                    held.Fighter.Length = 0f;
                }
                if (emitEvent)
                    _events.Add(new MeleeEvent(MeleeEventKind.Released, actor.Id, held.Id, MeleeMove.Release, held.X, held.Y));
            }
            else
            {
                f.HoldingId = null;
                f.RearHold = false;
            }
        }

        if (f.HeldById is not null)
        {
            if (_actors.TryGetValue(f.HeldById, out var holder))
            {
                ClearHoldLinks(holder, actor);
                if (holder.Fighter.State == FighterState.Clinch)
                {
                    holder.Fighter.State = FighterState.Idle;
                    holder.Fighter.Timer = 0f;
                    holder.Fighter.Length = 0f;
                }
                if (emitEvent)
                    _events.Add(new MeleeEvent(MeleeEventKind.Released, holder.Id, actor.Id, MeleeMove.Release, actor.X, actor.Y));
            }
            else
            {
                f.HeldById = null;
                f.RearHold = false;
            }
        }
    }

    private static void ClearHoldLinks(MeleeActor holder, MeleeActor held)
    {
        holder.Fighter.HoldingId = null;
        holder.Fighter.RearHold = false;
        holder.Fighter.ClinchTime = 0f;
        held.Fighter.HeldById = null;
        held.Fighter.RearHold = false;
        held.Fighter.Escape = 0f;
    }

    private MeleeActor? ValidateHeldTarget(MeleeActor holder)
    {
        var f = holder.Fighter;
        if (f.HoldingId is null || !_actors.TryGetValue(f.HoldingId, out var held) ||
            held.Health.IsDead || held.Fighter.HeldById != holder.Id)
        {
            f.HoldingId = null;
            f.RearHold = false;
            f.ClinchTime = 0f;
            if (f.State == FighterState.Clinch)
            {
                f.State = FighterState.Idle;
                f.Timer = 0f;
                f.Length = 0f;
            }
            return null;
        }

        return held;
    }

    private void PositionHeldActor(MeleeActor holder, MeleeActor held, IMeleeWorld world)
    {
        if (held.IsRemote)
            return;
        var desiredX = holder.X + holder.Fighter.DirX * Config.ClinchDistance;
        var desiredY = holder.Y + holder.Fighter.DirY * Config.ClinchDistance;
        world.Move(held, desiredX - held.X, desiredY - held.Y);
    }

    private void StepLunge(MeleeActor actor, MoveData data, float dt, IMeleeWorld world)
    {
        var f = actor.Fighter;
        if (f.LungeLeft <= 0.01f)
            return;
        var total = MathF.Max(0.04f, data.Windup + data.Active);
        var step = MathF.Min(f.LungeLeft, data.Lunge * (dt / total));
        world.Move(actor, f.DirX * step, f.DirY * step);
        f.LungeLeft = MathF.Max(0f, f.LungeLeft - step);
    }

    private void ApplyDamageNonLethal(MeleeActor target, int damage)
    {
        if (damage <= 0)
            return;
        var floor = Config.Lethal ? 0 : 1;
        target.Health.Damage(damage, minHealth: floor);
    }

    private MeleeActor? FindBestTarget(MeleeActor attacker, IMeleeWorld world)
    {
        var inp = attacker.Input;
        if (!string.IsNullOrWhiteSpace(inp.TargetId) &&
            _actors.TryGetValue(inp.TargetId, out var explicitTarget) &&
            !explicitTarget.Health.IsDead &&
            !ReferenceEquals(explicitTarget, attacker) &&
            world.CanHit(attacker, explicitTarget) &&
            Distance(attacker, explicitTarget) <= Config.TargetRange * 1.4f &&
            !world.Blocked(attacker.X, attacker.Y, explicitTarget.X, explicitTarget.Y))
        {
            return explicitTarget;
        }

        var (aimX, aimY) = HasVec(inp.AimX, inp.AimY)
            ? Normalize(inp.AimX, inp.AimY, attacker.FaceX, attacker.FaceY)
            : (attacker.FaceX, attacker.FaceY);

        MeleeActor? best = null;
        var bestScore = float.MaxValue;
        var range = Config.TargetRange;

        for (var i = 0; i < _order.Count; i++)
        {
            var candidate = _order[i];
            if (ReferenceEquals(candidate, attacker) || candidate.Health.IsDead)
                continue;
            if (!world.CanHit(attacker, candidate))
                continue;
            if (candidate.Fighter.State == FighterState.Airborne)
                continue;

            var dx = candidate.X - attacker.X;
            var dy = candidate.Y - attacker.Y;
            var dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist > range)
                continue;

            var (nx, ny) = dist > 0.001f ? (dx / dist, dy / dist) : (aimX, aimY);
            var dot = nx * aimX + ny * aimY;
            if (dist > 10f && dot < -0.15f)
                continue;

            if (world.Blocked(attacker.X, attacker.Y, candidate.X, candidate.Y))
                continue;

            // Prefer standing targets slightly over already-KO'd bodies unless right on top of them
            var koPenalty = candidate.Mind.IsUnconscious ? 12f : 0f;
            var score = dist - dot * 8f + koPenalty;
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    private static (float X, float Y) ResolveAimDir(MeleeActor actor, MeleeActor? target, in MeleeInput inp)
    {
        if (HasVec(inp.AimX, inp.AimY))
            return Normalize(inp.AimX, inp.AimY, actor.FaceX, actor.FaceY);
        if (target is not null)
            return DirectionBetween(actor, target);
        return (actor.FaceX, actor.FaceY);
    }

    private static bool HasMoveInput(in MeleeInput inp) =>
        inp.MoveX * inp.MoveX + inp.MoveY * inp.MoveY > 0.04f;

    private static bool HasVec(float x, float y) => x * x + y * y > 0.0001f;

    private static float Distance(MeleeActor a, MeleeActor b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static (float X, float Y) DirectionBetween(MeleeActor from, MeleeActor to) =>
        Normalize(to.X - from.X, to.Y - from.Y, from.FaceX, from.FaceY);

    private static (float X, float Y) Normalize(float x, float y, float fallbackX, float fallbackY)
    {
        var len = MathF.Sqrt(x * x + y * y);
        if (len > 0.0001f)
            return (x / len, y / len);
        var fl = MathF.Sqrt(fallbackX * fallbackX + fallbackY * fallbackY);
        return fl > 0.0001f ? (fallbackX / fl, fallbackY / fl) : (0f, 1f);
    }
}
