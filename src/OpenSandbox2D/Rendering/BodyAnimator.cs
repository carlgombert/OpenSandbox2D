using OpenSandbox2D.Combat;

namespace OpenSandbox2D.Rendering;

/// <summary>What a body did this frame, as its animator sees it.</summary>
/// <param name="X">Body position (any fixed point on the body): speed is measured from how far it moved.</param>
/// <param name="Facing">The direction the body logic chose (walk direction, or the crosshair while aiming).</param>
/// <param name="Moving">The body moved under its own power this frame (not knockback).</param>
/// <param name="Running">Explicit sprint (the player); null lets speed decide (NPCs).</param>
/// <param name="Aiming">Facing follows the crosshair: moving against it plays the walk backwards.</param>
public readonly record struct BodyAnimInput(
    float X,
    float Y,
    Facing Facing,
    bool Moving,
    bool? Running = null,
    Gait Gait = Gait.Normal,
    bool Aiming = false,
    bool Seated = false);

/// <summary>
/// Picks the sheet column and shown facing for one body (player or NPC) from how it moves and what happened to it.
/// Pure C#: no MonoGame types. Movement code keeps deciding where bodies go; this only decides how they look.
/// </summary>
public sealed class BodyAnimator
{
    public const float WalkFrameTime = 0.12f;
    public const float RunFrameTime = 0.085f;
    /// <summary>NPCs moving faster than this (px/s) run; the player runs only when sprinting.</summary>
    public const float RunSpeed = 54f;
    public const float PlantTime = 0.1f;
    public const float FlinchTime = 0.16f;
    public const float ReachTime = 0.24f;
    public const float GetUpTime = 0.55f;
    public const float TurnTime = 0.07f;
    public const float BreathPeriod = 1.8f;
    public const float BreathHold = 0.6f;
    public const float IdleBeforeBreath = 0.4f;
    public const float HopLandTime = 0.13f;
    public const float HopAirTime = 0.16f;
    public const float CrawlFrameTime = 0.26f;
    /// <summary>A jump bigger than this in one frame is a teleport (door, respawn), not movement.</summary>
    public const float TeleportDistance = 12f;

    private readonly float _breathOffset;
    private bool _hasLast;
    private float _lastX;
    private float _lastY;
    private float _vx;
    private float _vy;
    private float _phaseTime;
    private float _moveTime;
    private float _idleTime;
    private float _plant;
    private float _flinch;
    private float _reach;
    private float _getUp;
    private float _turn;
    private Facing _turnVia;
    private Facing _logical = Facing.South;
    private bool _wasMoving;

    /// <param name="seed">Spreads idle breathing so a crowd does not breathe in unison.</param>
    public BodyAnimator(int seed = 0)
    {
        _breathOffset = (seed & 0xff) / 255f * BreathPeriod;
    }

    /// <summary>The facing to draw (a turn passes through a side view for a moment).</summary>
    public Facing Facing { get; private set; } = Facing.South;
    /// <summary>Sheet column, see <see cref="BodyFrames"/>.</summary>
    public int Column { get; private set; }
    /// <summary>Pixels to draw the body above its feet (run strides, hops).</summary>
    public int Lift { get; private set; }
    /// <summary>Step phase 0..3 (walk and run); 1 and 3 are footfalls.</summary>
    public int Phase { get; private set; }
    public bool Running { get; private set; }
    public bool Moving { get; private set; }
    /// <summary>A foot (or a hop) landed this frame.</summary>
    public bool Footfall { get; private set; }
    /// <summary>Smoothed ground speed in px/s.</summary>
    public float Speed { get; private set; }
    /// <summary>Direction of travel (unit vector, zero when still).</summary>
    public float DirX => Speed > 0.5f ? _vx / Speed : 0f;
    public float DirY => Speed > 0.5f ? _vy / Speed : 0f;
    /// <summary>Getting up off the ground: the body should not move yet.</summary>
    public bool IsGettingUp => _getUp > 0f;
    /// <summary>Column and facing come from the LAN host, not from local motion.</summary>
    public bool IsRemote { get; private set; }

    /// <summary>Packed column + lift for LAN snapshots.</summary>
    public byte Packed => BodyFrames.Pack(Column, Lift);

    public void Flinch() => _flinch = FlinchTime;

    public void Reach() => _reach = ReachTime;

    /// <summary>Kneel, then stand: after a respawn or revive.</summary>
    public void GetUp()
    {
        _getUp = GetUpTime;
        _flinch = 0f;
        _reach = 0f;
        _plant = 0f;
    }

    /// <summary>Forget motion history (teleports, map changes) so no fake speed is measured.</summary>
    public void ResetMotion()
    {
        _hasLast = false;
        _vx = _vy = 0f;
        Speed = 0f;
    }

    /// <summary>LAN guest: show what the host sent.</summary>
    public void SetRemote(byte packed, Facing facing)
    {
        IsRemote = true;
        (Column, Lift) = BodyFrames.Unpack(packed);
        Facing = facing;
    }

    public void Tick(float dt, in BodyAnimInput input)
    {
        Footfall = false;
        if (dt <= 0f)
            return;

        MeasureSpeed(dt, input.X, input.Y);
        TickTimers(dt);
        UpdateFacing(input.Facing);

        var gait = input.Gait;
        var moving = input.Moving;
        Running = moving && gait == Gait.Normal && (input.Running ?? Speed > RunSpeed);

        if (moving)
        {
            _moveTime += dt;
            _idleTime = 0f;
            AdvancePhase(dt, gait, Backpedalling(input));
        }
        else
        {
            if (_wasMoving && _moveTime > 0.2f && gait == Gait.Normal)
                _plant = PlantTime + (Running || Speed > RunSpeed ? 0.04f : 0f);
            _moveTime = 0f;
            _idleTime += dt;
            _phaseTime = 0f;
            Phase = 0;
        }

        _wasMoving = moving;
        Moving = moving;
        Pick(input, gait, moving);
    }

    private void MeasureSpeed(float dt, float x, float y)
    {
        var vx = 0f;
        var vy = 0f;
        if (_hasLast)
        {
            var dx = x - _lastX;
            var dy = y - _lastY;
            if (dx * dx + dy * dy < TeleportDistance * TeleportDistance)
            {
                vx = dx / dt;
                vy = dy / dt;
            }
        }

        _hasLast = true;
        _lastX = x;
        _lastY = y;
        var k = MathF.Min(1f, dt * 14f);
        _vx += (vx - _vx) * k;
        _vy += (vy - _vy) * k;
        Speed = MathF.Sqrt(_vx * _vx + _vy * _vy);
    }

    private void TickTimers(float dt)
    {
        _plant = MathF.Max(0f, _plant - dt);
        _flinch = MathF.Max(0f, _flinch - dt);
        _reach = MathF.Max(0f, _reach - dt);
        _getUp = MathF.Max(0f, _getUp - dt);
        _turn = MathF.Max(0f, _turn - dt);
    }

    private void UpdateFacing(Facing next)
    {
        if (next != _logical && IsOpposite(next, _logical))
        {
            _turn = TurnTime;
            _turnVia = next is Facing.North or Facing.South
                ? (_vx < 0f ? Facing.West : Facing.East)
                : Facing.South;
        }
        else if (next != _logical)
        {
            _turn = 0f;
        }

        _logical = next;
        Facing = _turn > 0f ? _turnVia : _logical;
    }

    private bool Backpedalling(in BodyAnimInput input)
    {
        if (!input.Aiming || Speed < 1f)
            return false;
        var (fx, fy) = Vector(input.Facing);
        return (_vx * fx + _vy * fy) < -0.35f * Speed;
    }

    private void AdvancePhase(float dt, Gait gait, bool backwards)
    {
        _phaseTime += dt;
        if (gait == Gait.Hop)
        {
            // phase 0: crouched on the landing, phase 1: in the air
            var hold = Phase == 0 ? HopLandTime : HopAirTime;
            if (_phaseTime >= hold)
            {
                _phaseTime -= hold;
                Phase = Phase == 0 ? 1 : 0;
                Footfall = Phase == 0;
            }

            return;
        }

        var frame = gait == Gait.Crawl ? CrawlFrameTime : Running ? RunFrameTime : WalkFrameTime;
        while (_phaseTime >= frame)
        {
            _phaseTime -= frame;
            if (gait == Gait.Crawl)
            {
                Phase = Phase == 0 ? 1 : 0;
                Footfall = true;
                continue;
            }

            Phase = (Phase + (backwards ? 3 : 1)) % 4;
            if (Phase is 1 or 3)
                Footfall = true;
        }
    }

    private void Pick(in BodyAnimInput input, Gait gait, bool moving)
    {
        Lift = 0;
        if (_getUp > 0f)
        {
            Column = _getUp > GetUpTime * 0.4f ? BodyFrames.Kneel : BodyFrames.Breathe;
            return;
        }

        if (_flinch > 0f)
        {
            Column = gait == Gait.Crawl ? BodyFrames.Crawl : BodyFrames.Flinch;
            return;
        }

        if (gait == Gait.Crawl)
        {
            Column = BodyFrames.Crawl + (moving ? Phase & 1 : 0);
            return;
        }

        if (input.Seated)
        {
            Column = BodyFrames.Sit;
            return;
        }

        if (_reach > 0f && !moving)
        {
            Column = BodyFrames.Reach;
            return;
        }

        if (moving && gait == Gait.Hop)
        {
            Column = Phase == 0 ? BodyFrames.Breathe : BodyFrames.Walk;
            Lift = Phase == 0 ? 0 : 2;
            return;
        }

        if (moving)
        {
            if (Running)
            {
                Column = BodyFrames.Run + Phase;
                Lift = Phase is 0 or 2 ? 1 : 0;
            }
            else
            {
                Column = BodyFrames.Walk + Phase;
            }

            return;
        }

        if (_plant > 0f)
        {
            Column = BodyFrames.Plant;
            return;
        }

        var breathing = _idleTime > IdleBeforeBreath &&
                        (_idleTime + _breathOffset) % BreathPeriod < BreathHold;
        Column = breathing ? BodyFrames.Breathe : BodyFrames.Walk;
    }

    private static bool IsOpposite(Facing a, Facing b) =>
        (a, b) is (Facing.North, Facing.South) or (Facing.South, Facing.North) or
            (Facing.East, Facing.West) or (Facing.West, Facing.East);

    private static (float X, float Y) Vector(Facing f) => f switch
    {
        Facing.North => (0f, -1f),
        Facing.East => (1f, 0f),
        Facing.West => (-1f, 0f),
        _ => (0f, 1f)
    };
}
