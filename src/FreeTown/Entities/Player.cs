using FreeTown.Combat;
using FreeTown.Core;
using FreeTown.Rendering;
using FreeTown.World;

namespace FreeTown.Entities;

public sealed class Player
{
    public const float BodyWidth = 12f;
    public const float BodyHeight = 12f;
    public const float Speed = 70f;
    public const int DefaultMaxHealth = 100;
    /// <summary>Moderate Shift-sprint speed multiplier (~103.6 px/s).</summary>
    public const float SprintMultiplier = 1.48f;
    public const float SprintAnimScale = 1.38f;

    public int PlayerId { get; }
    public float X { get; private set; }
    public float Y { get; private set; }
    public Health Health { get; }
    /// <summary>Player wounds and active bleeding state.</summary>
    public BodyDamageState BodyDamage { get; } = new();
    public Facing Facing { get; private set; } = Facing.South;
    public int AnimFrame { get; private set; }
    public bool IsMoving { get; private set; }
    public bool IsSprinting { get; private set; }

    private float _animTime;

    public Player(int playerId, float x, float y, int maxHealth = DefaultMaxHealth)
    {
        PlayerId = playerId;
        X = x;
        Y = y;
        Health = new Health(maxHealth);
        Health.Revived += BodyDamage.Reset;
    }

    public int TileX(int tileSize) => (int)((X + BodyWidth / 2f) / tileSize);
    public int TileY(int tileSize) => (int)((Y + BodyHeight / 2f) / tileSize);

    public void SetPosition(float x, float y)
    {
        X = x;
        Y = y;
    }

    public void SetCutscenePose(float x, float y, Facing facing, bool moving, float dt)
    {
        X = x;
        Y = y;
        Facing = facing;
        IsMoving = moving;
        var frame = AnimFrame;
        var anim = _animTime;
        WalkAnim.Step(moving, dt, ref anim, ref frame);
        _animTime = anim;
        AnimFrame = frame;
    }

    /// <summary>Moves by a collision-checked offset (knockback, recoil). Does not animate.</summary>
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

        var wantsSprint = intent.Sprint && !intent.Fire && speedScale >= 0.99f && (intent.MoveX != 0 || intent.MoveY != 0);
        var sprintScale = wantsSprint ? SprintMultiplier : 1f;
        var dx = intent.MoveX * Speed * speedScale * sprintScale * dt;
        var dy = intent.MoveY * Speed * speedScale * sprintScale * dt;
        Facing = lookFacing ?? WalkAnim.FromIntent(intent.MoveX, intent.MoveY, Facing);

        if (dx == 0 && dy == 0)
        {
            IsMoving = false;
            IsSprinting = false;
            var frame = AnimFrame;
            var anim = _animTime;
            WalkAnim.Step(false, dt, ref anim, ref frame);
            _animTime = anim;
            AnimFrame = frame;
            return;
        }

        var beforeX = X;
        var beforeY = Y;
        var x = X;
        var y = Y;
        Collision.Move(map, ref x, ref y, BodyWidth, BodyHeight, dx, dy);
        X = x;
        Y = y;

        IsMoving = MathF.Abs(X - beforeX) > 0.001f || MathF.Abs(Y - beforeY) > 0.001f;
        IsSprinting = IsMoving && wantsSprint;
        var f = AnimFrame;
        var t = _animTime;
        WalkAnim.Step(IsMoving, dt * (IsSprinting ? SprintAnimScale : 1f), ref t, ref f);
        _animTime = t;
        AnimFrame = f;
    }
}
