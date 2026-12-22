using OpenSandbox2D.Combat;
using OpenSandbox2D.Combat.Melee;
using OpenSandbox2D.Core;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Entities;

public sealed class Player
{
    public const float BodyWidth = 12f;
    public const float BodyHeight = 12f;
    public const float Speed = 70f;
    public const int DefaultMaxHealth = 100;
    /// <summary>Moderate Shift-sprint speed multiplier (~103.6 px/s).</summary>
    public const float SprintMultiplier = 1.48f;
    /// <summary>Seconds from standing to full speed, and from full speed to a stop.</summary>
    public const float StartTime = 0.08f;
    public const float StopTime = 0.06f;

    public int PlayerId { get; }
    public float X { get; private set; }
    public float Y { get; private set; }
    public Health Health { get; }
    /// <summary>Non-lethal consciousness and daze state, separate from lethal health.</summary>
    public Consciousness Consciousness { get; } = new();
    /// <summary>True while knocked out cold (non-lethal). Exposed for melee and carry/throw systems.</summary>
    public bool IsUnconscious => Consciousness.IsUnconscious;
    /// <summary>Player wounds and active bleeding state.</summary>
    public BodyDamageState BodyDamage { get; } = new();
    /// <summary>How the body is drawn this frame; ticked once a frame by the world.</summary>
    public BodyAnimator Anim { get; }
    public Facing Facing { get; private set; } = Facing.South;
    /// <summary>Step phase 0..3 of the walk or run cycle (footsteps).</summary>
    public int AnimFrame => Anim.Phase;
    public bool IsMoving { get; private set; }
    public bool IsSprinting { get; private set; }
    /// <summary>Facing follows the crosshair this frame (gun drawn).</summary>
    public bool IsAiming { get; private set; }
    /// <summary>Drawn seated (a table or stool) until cleared.</summary>
    public bool IsSeated { get; set; }

    private float _vx;
    private float _vy;

    public Player(int playerId, float x, float y, int maxHealth = DefaultMaxHealth)
    {
        PlayerId = playerId;
        X = x;
        Y = y;
        Health = new Health(maxHealth);
        Health.Revived += BodyDamage.Reset;
        Health.Revived += Consciousness.Reset;
        Anim = new BodyAnimator(playerId * 97 + 13);
        Health.Revived += Anim.GetUp;
    }

    public int TileX(int tileSize) => (int)((X + BodyWidth / 2f) / tileSize);
    public int TileY(int tileSize) => (int)((Y + BodyHeight / 2f) / tileSize);

    public void SetPosition(float x, float y)
    {
        X = x;
        Y = y;
        _vx = _vy = 0f;
        Anim.ResetMotion();
    }

    public void SetCutscenePose(float x, float y, Facing facing, bool moving, float dt)
    {
        X = x;
        Y = y;
        Facing = facing;
        IsMoving = moving;
        IsSprinting = false;
        IsAiming = false;
        _vx = _vy = 0f;
    }

    /// <summary>Animation input for this frame.</summary>
    public BodyAnimInput AnimInput => new(
        X, Y, Facing, IsMoving, IsSprinting, BodyDamage.Gait, IsAiming, IsSeated);

    public void SetFacing(Facing facing) => Facing = facing;

    /// <summary>Moves by a collision-checked offset (knockback, recoil). Does not animate.</summary>
    public float PushDistance(TileMap map, float dx, float dy)
    {
        var beforeX = X;
        var beforeY = Y;
        Push(map, dx, dy);
        var mx = X - beforeX;
        var my = Y - beforeY;
        return MathF.Sqrt(mx * mx + my * my);
    }

    public void Push(TileMap map, float dx, float dy)
    {
        var x = X;
        var y = Y;
        Collision.Move(map, ref x, ref y, BodyWidth, BodyHeight, dx, dy);
        X = x;
        Y = y;
    }

    /// <param name="lookFacing">While a gun is drawn the body faces the crosshair, not the walk direction.</param>
    /// <param name="speedScale">Movement multiplier (heavy guns slow you while firing).</param>
    public void Update(TileMap map, in PlayerIntent intent, float dt, Facing? lookFacing = null, float speedScale = 1f)
    {
        if (intent.PlayerId != PlayerId)
            return;

        var mx = (float)intent.MoveX;
        var my = (float)intent.MoveY;
        var len = MathF.Sqrt(mx * mx + my * my);
        if (len > 0f)
        {
            mx /= len;   // diagonals are no faster than straight lines
            my /= len;
        }

        if (Anim.IsGettingUp)
            mx = my = 0f;

        var wantsSprint = intent.Sprint && !intent.Fire && speedScale >= 0.99f && len > 0f && BodyDamage.CanSprint;
        var top = Speed * speedScale * BodyDamage.MoveSpeedScale * (wantsSprint ? SprintMultiplier : 1f);
        StepVelocity(mx * top, my * top, top, dt);

        IsAiming = lookFacing is not null;
        Facing = lookFacing ?? WalkAnim.FromIntent(intent.MoveX, intent.MoveY, Facing);

        var dx = _vx * dt;
        var dy = _vy * dt;
        if (MathF.Abs(dx) < 0.0001f && MathF.Abs(dy) < 0.0001f)
        {
            IsMoving = false;
            IsSprinting = false;
            return;
        }

        var beforeX = X;
        var beforeY = Y;
        var x = X;
        var y = Y;
        Collision.Move(map, ref x, ref y, BodyWidth, BodyHeight, dx, dy);
        X = x;
        Y = y;

        // a wall soaks up speed on its axis: no running start stored up against it
        if (MathF.Abs(X - beforeX) < MathF.Abs(dx) * 0.5f)
            _vx = 0f;
        if (MathF.Abs(Y - beforeY) < MathF.Abs(dy) * 0.5f)
            _vy = 0f;

        IsMoving = len > 0f && (MathF.Abs(X - beforeX) > 0.001f || MathF.Abs(Y - beforeY) > 0.001f);
        IsSprinting = IsMoving && wantsSprint;
    }

    /// <summary>Velocity eases toward the target: a quick start and a quicker stop.</summary>
    private void StepVelocity(float tx, float ty, float top, float dt)
    {
        var stopping = tx == 0f && ty == 0f;
        var rate = MathF.Max(Speed, top) / (stopping ? StopTime : StartTime);
        var ex = tx - _vx;
        var ey = ty - _vy;
        var err = MathF.Sqrt(ex * ex + ey * ey);
        var step = rate * dt;
        if (err <= step || err < 0.0001f)
        {
            _vx = tx;
            _vy = ty;
            return;
        }

        _vx += ex / err * step;
        _vy += ey / err * step;
    }
}
