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

    public int PlayerId { get; }
    public float X { get; private set; }
    public float Y { get; private set; }
    public Health Health { get; }
    public Facing Facing { get; private set; } = Facing.South;
    public int AnimFrame { get; private set; }
    public bool IsMoving { get; private set; }

    private float _animTime;

    public Player(int playerId, float x, float y, int maxHealth = 5)
    {
        PlayerId = playerId;
        X = x;
        Y = y;
        Health = new Health(maxHealth);
    }

    public int TileX(int tileSize) => (int)((X + BodyWidth / 2f) / tileSize);
    public int TileY(int tileSize) => (int)((Y + BodyHeight / 2f) / tileSize);

    public void SetPosition(float x, float y)
    {
        X = x;
        Y = y;
    }

    public void Update(TileMap map, in PlayerIntent intent, float dt)
    {
        if (intent.PlayerId != PlayerId)
            return;

        var dx = intent.MoveX * Speed * dt;
        var dy = intent.MoveY * Speed * dt;
        Facing = WalkAnim.FromIntent(intent.MoveX, intent.MoveY, Facing);

        if (dx == 0 && dy == 0)
        {
            IsMoving = false;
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
        var f = AnimFrame;
        var t = _animTime;
        WalkAnim.Step(IsMoving, dt, ref t, ref f);
        _animTime = t;
        AnimFrame = f;
    }
}
