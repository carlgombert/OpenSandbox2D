using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

public static class NpcMover
{
    public const float WalkSpeed = 45f;
    public const float ArriveEpsilon = 1.5f;

    /// <summary>Advance along npc.Path.</summary>
    public static void Step(Entities.Npc npc, TileMap map, float dt)
    {
        if (dt <= 0f)
        {
            npc.SteppedThisTick = true;
            return;
        }

        if (npc.Path.Count == 0 || npc.PathIndex >= npc.Path.Count)
        {
            NpcLocomotion.StepStop(npc, map, dt);
            return;
        }

        var ts = map.TileSize;
        while (npc.PathIndex < npc.Path.Count)
        {
            var (tx, ty) = npc.Path[npc.PathIndex];
            var targetX = tx * ts + (ts - Entities.Npc.BodyWidth) / 2f;
            var targetY = ty * ts + (ts - Entities.Npc.BodyHeight) / 2f;

            var dx = targetX - npc.X;
            var dy = targetY - npc.Y;
            var dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist <= ArriveEpsilon)
            {
                npc.PathIndex++;
                if (npc.PathIndex >= npc.Path.Count)
                {
                    npc.Path.Clear();
                    npc.PathIndex = 0;
                    NpcLocomotion.StepStop(npc, map, dt);
                    NpcLocomotion.StepAnim(npc, false, dt);
                    return;
                }

                continue;
            }

            dx /= dist;
            dy /= dist;
            float tvx = 0f, tvy = 0f;
            var speed = WalkSpeed * npc.BodyDamage.MoveSpeedScale;
            if (MathF.Abs(dx) >= MathF.Abs(dy))
                tvx = MathF.Sign(dx) * speed;
            else
                tvy = MathF.Sign(dy) * speed;

            NpcLocomotion.StepVelocity(npc, tvx, tvy, speed, dt);
            var mx = npc.VelX * dt;
            var my = npc.VelY * dt;

            npc.Facing = WalkAnim.FromDelta(tvx, tvy, npc.Facing);
            var beforeX = npc.X;
            var beforeY = npc.Y;
            var x = npc.X;
            var y = npc.Y;
            Collision.Move(map, ref x, ref y, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight, mx, my);
            npc.X = x;
            npc.Y = y;
            NpcLocomotion.SoakBlockedVelocity(npc, beforeX, beforeY, mx, my);
            npc.SteppedThisTick = true;
            npc.IsMoving = MathF.Abs(npc.X - beforeX) > 0.001f || MathF.Abs(npc.Y - beforeY) > 0.001f;

            NpcLocomotion.StepAnim(npc, npc.IsMoving, dt);

            if (!npc.IsMoving)
                npc.StuckFrames++;
            else
                npc.StuckFrames = 0;
            return;
        }

        NpcLocomotion.StepStop(npc, map, dt);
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
