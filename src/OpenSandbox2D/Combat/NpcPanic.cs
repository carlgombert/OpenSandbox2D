using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Combat;

public static class NpcPanic
{
    public const float AlertRadius = 96f;
    public const float FleeSpeed = 55f;
    public const float FightInterval = 0.9f;

    public static void AlertNearby(IEnumerable<Npc> npcs, float worldX, float worldY, float radius = AlertRadius)
    {
        var r2 = radius * radius;
        foreach (var npc in npcs)
        {
            if (npc.IsDead || npc.Panic == PanicKind.Ignore)
                continue;
            var cx = npc.X + Npc.BodyWidth / 2f;
            var cy = npc.Y + Npc.BodyHeight / 2f;
            var dx = cx - worldX;
            var dy = cy - worldY;
            if (dx * dx + dy * dy <= r2)
            {
                npc.Alerted = true;
                npc.Mode = OpenSandbox2D.NpcAi.NpcMode.Panic;
                npc.CalmTimer = 0f;
            }
        }
    }

    public static void UpdateFlee(Npc npc, float threatX, float threatY, TileMap map, float dt)
    {
        if (!npc.Alerted || npc.Panic != PanicKind.Flee || npc.IsDead)
            return;

        var cx = npc.X + Npc.BodyWidth / 2f;
        var cy = npc.Y + Npc.BodyHeight / 2f;
        var dx = cx - threatX;
        var dy = cy - threatY;
        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f)
        {
            dx = 1f;
            dy = 0f;
            len = 1f;
        }

        dx /= len;
        dy /= len;
        // Prefer axis-aligned flee for tile collision stability.
        var fleeSpeed = FleeSpeed * npc.BodyDamage.MoveSpeedScale;
        float tvx = 0f, tvy = 0f;
        if (MathF.Abs(dx) >= MathF.Abs(dy))
            tvx = MathF.Sign(dx) * fleeSpeed;
        else
            tvy = MathF.Sign(dy) * fleeSpeed;

        OpenSandbox2D.NpcAi.NpcLocomotion.StepVelocity(npc, tvx, tvy, fleeSpeed, dt);
        var mx = npc.VelX * dt;
        var my = npc.VelY * dt;

        npc.Facing = WalkAnim.FromDelta(tvx, tvy, npc.Facing);

        var beforeX = npc.X;
        var beforeY = npc.Y;
        var x = npc.X;
        var y = npc.Y;
        Collision.Move(map, ref x, ref y, Npc.BodyWidth, Npc.BodyHeight, mx, my);
        npc.X = x;
        npc.Y = y;
        OpenSandbox2D.NpcAi.NpcLocomotion.SoakBlockedVelocity(npc, beforeX, beforeY, mx, my);
        npc.SteppedThisTick = true;

        npc.IsMoving = MathF.Abs(npc.X - beforeX) > 0.001f || MathF.Abs(npc.Y - beforeY) > 0.001f;
        var frame = npc.AnimFrame;
        var anim = npc.AnimTime;
        WalkAnim.Step(npc.IsMoving, dt, ref anim, ref frame);
        npc.AnimTime = anim;
        npc.AnimFrame = frame;
    }

    public static void FaceToward(Npc npc, float targetX, float targetY)
    {
        var cx = npc.X + Npc.BodyWidth / 2f;
        var cy = npc.Y + Npc.BodyHeight / 2f;
        npc.Facing = WalkAnim.FromDelta(targetX - cx, targetY - cy, npc.Facing);
        npc.IsMoving = false;
        npc.AnimFrame = 0;
        npc.AnimTime = 0f;
    }

    public static void TickIdleAnim(Npc npc, float dt)
    {
        if (npc.IsMoving)
            return;
        var frame = npc.AnimFrame;
        var anim = npc.AnimTime;
        WalkAnim.Step(false, dt, ref anim, ref frame);
        npc.AnimTime = anim;
        npc.AnimFrame = frame;
    }

    public static bool MovedAwayFromThreat(float beforeX, float beforeY, float afterX, float afterY, float threatX, float threatY)
    {
        var before = Dist2(beforeX, beforeY, threatX, threatY);
        var after = Dist2(afterX, afterY, threatX, threatY);
        return after >= before;
    }

    private static float Dist2(float ax, float ay, float bx, float by)
    {
        var dx = ax - bx;
        var dy = ay - by;
        return dx * dx + dy * dy;
    }
}
