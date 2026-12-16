using FreeTown.Entities;
using FreeTown.Rendering;
using FreeTown.World;

namespace FreeTown.NpcAi;

public static class NpcMover
{
    public const float WalkSpeed = 45f;
    public const float ArriveEpsilon = 1.5f;

    /// <summary>Advance along npc.Path.</summary>
    public static void Step(Entities.Npc npc, TileMap map, float dt)
    {
        if (npc.Path.Count == 0 || npc.PathIndex >= npc.Path.Count)
        {
            npc.IsMoving = false;
            return;
        }

        var (tx, ty) = npc.Path[npc.PathIndex];
        var ts = map.TileSize;
        var targetX = tx * ts + (ts - Entities.Npc.BodyWidth) / 2f;
        var targetY = ty * ts + (ts - Entities.Npc.BodyHeight) / 2f;

        var dx = targetX - npc.X;
        var dy = targetY - npc.Y;
        var dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist <= ArriveEpsilon)
        {
            npc.X = targetX;
            npc.Y = targetY;
            npc.PathIndex++;
            if (npc.PathIndex >= npc.Path.Count)
            {
                npc.Path.Clear();
                npc.PathIndex = 0;
                npc.IsMoving = false;
            }

            return;
        }

        dx /= dist;
        dy /= dist;
        float mx = 0f, my = 0f;
        var speed = WalkSpeed * npc.BodyDamage.MoveSpeedScale;
        if (MathF.Abs(dx) >= MathF.Abs(dy))
            mx = MathF.Sign(dx) * speed * dt;
        else
            my = MathF.Sign(dy) * speed * dt;

        npc.Facing = WalkAnim.FromDelta(mx, my, npc.Facing);
        var beforeX = npc.X;
        var beforeY = npc.Y;
        var x = npc.X;
        var y = npc.Y;
        Collision.Move(map, ref x, ref y, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight, mx, my);
        npc.X = x;
        npc.Y = y;
        npc.IsMoving = MathF.Abs(npc.X - beforeX) > 0.001f || MathF.Abs(npc.Y - beforeY) > 0.001f;

        var frame = npc.AnimFrame;
        var anim = npc.AnimTime;
        WalkAnim.Step(npc.IsMoving, dt, ref anim, ref frame);
        npc.AnimTime = anim;
        npc.AnimFrame = frame;

        if (!npc.IsMoving)
            npc.StuckFrames++;
        else
            npc.StuckFrames = 0;
    }

    public static void SetPath(Entities.Npc npc, List<(int X, int Y)> path)
    {
        npc.Path.Clear();
        npc.Path.AddRange(path);
        npc.PathIndex = 0;
        npc.StuckFrames = 0;
    }

    public static void ClearPath(Entities.Npc npc)
    {
        npc.Path.Clear();
        npc.PathIndex = 0;
        npc.IsMoving = false;
        npc.StuckFrames = 0;
    }
}
