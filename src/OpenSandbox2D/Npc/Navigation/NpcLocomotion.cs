using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

public enum MovePace
{
    Stroll,
    Walk,
    Hurry,
    Sprint
}

/// <summary>
/// Smooth 2D waypoint steering, variable pace speeds, soft crowd separation,
/// corner-slide assist, and delta-time stuck detection. Pure C#.
/// </summary>
public static class NpcLocomotion
{
    public const float StrollSpeed = 32f;
    public const float WalkSpeed = 46f;
    public const float HurrySpeed = 58f;
    public const float SprintSpeed = 72f;
    /// <summary>Seconds from standing to full speed, and from full speed to a stop (matching <see cref="Player"/>).</summary>
    public const float StartTime = Player.StartTime;
    public const float StopTime = Player.StopTime;
    public const float ArriveEpsilon = 2.0f;
    public const float SeparationRadius = 14f;
    public const float SeparationWeight = 0.45f;
    public const float PlayerAvoidRadius = 15f;
    public const float StuckRepathSeconds = 0.45f;

    public static float SpeedFor(MovePace pace) => pace switch
    {
        MovePace.Stroll => StrollSpeed,
        MovePace.Hurry => HurrySpeed,
        MovePace.Sprint => SprintSpeed,
        _ => WalkSpeed
    };

    /// <summary>Eases velocity toward the target: a quick start and a quicker stop (matching <see cref="Player"/>).</summary>
    public static void StepVelocity(Entities.Npc npc, float tx, float ty, float top, float dt)
    {
        if (dt <= 0f)
            return;

        var stopping = tx == 0f && ty == 0f;
        var rate = MathF.Max(StrollSpeed, top) / (stopping ? StopTime : StartTime);
        var ex = tx - npc.VelX;
        var ey = ty - npc.VelY;
        var err = MathF.Sqrt(ex * ex + ey * ey);
        var step = rate * dt;
        if (err <= step || err < 0.0001f)
        {
            npc.VelX = tx;
            npc.VelY = ty;
            return;
        }

        npc.VelX += ex / err * step;
        npc.VelY += ey / err * step;
    }

    /// <summary>
    /// Eases residual velocity to zero while sliding cleanly against collision (mirrors <see cref="Player"/>'s stop).
    /// Keeps <see cref="Entities.Npc.IsMoving"/> false so <see cref="BodyAnimator"/> shows the plant pose.
    /// </summary>
    public static void StepStop(Entities.Npc npc, TileMap? map, float dt)
    {
        npc.SteppedThisTick = true;
        npc.IsMoving = false;
        if (dt <= 0f)
            return;
        if (MathF.Abs(npc.VelX) < 0.0001f && MathF.Abs(npc.VelY) < 0.0001f)
        {
            npc.VelX = 0f;
            npc.VelY = 0f;
            return;
        }

        StepVelocity(npc, 0f, 0f, 0f, dt);
        var dx = npc.VelX * dt;
        var dy = npc.VelY * dt;
        if (MathF.Abs(dx) < 0.0001f && MathF.Abs(dy) < 0.0001f)
            return;

        if (map is null)
        {
            npc.ResetVelocity();
            return;
        }

        var beforeX = npc.X;
        var beforeY = npc.Y;
        var x = npc.X;
        var y = npc.Y;
        Collision.Move(map, ref x, ref y, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight, dx, dy);
        npc.X = x;
        npc.Y = y;

        SoakBlockedVelocity(npc, beforeX, beforeY, dx, dy);
    }

    internal static void SoakBlockedVelocity(Entities.Npc npc, float beforeX, float beforeY, float dx, float dy)
    {
        // A wall soaks up speed on its axis: no running start stored up against it.
        if (MathF.Abs(dx) > 0.0001f && MathF.Abs(npc.X - beforeX) < MathF.Abs(dx) * 0.5f)
            npc.VelX = 0f;
        if (MathF.Abs(dy) > 0.0001f && MathF.Abs(npc.Y - beforeY) < MathF.Abs(dy) * 0.5f)
            npc.VelY = 0f;
    }

    /// <summary>
    /// Advances <paramref name="npc"/> along its current path with smooth vector steering and optional
    /// soft separation from peer NPCs on the same map. Returns true if the NPC appears stuck long enough
    /// to warrant repathing.
    /// </summary>
    public static bool StepPath(
        Entities.Npc npc,
        TileMap map,
        float dt,
        MovePace pace = MovePace.Walk,
        IReadOnlyList<Entities.Npc>? peersOnMap = null,
        (float X, float Y)? politeAvoidPos = null,
        bool faceMovement = true,
        float? topSpeed = null)
    {
        if (dt <= 0f)
        {
            npc.SteppedThisTick = true;
            return false;
        }

        if (npc.Path.Count == 0 || npc.PathIndex >= npc.Path.Count)
        {
            StepStop(npc, map, dt);
            npc.StuckFrames = 0;
            return false;
        }

        var ts = map.TileSize;
        var speed = (topSpeed ?? SpeedFor(pace)) * npc.BodyDamage.MoveSpeedScale;
        var maxStep = speed * dt;

        // Consume any already-reached waypoints cleanly (prevents 1-frame pauses at corners).
        while (npc.PathIndex < npc.Path.Count)
        {
            var (tx, ty) = npc.Path[npc.PathIndex];
            var targetX = tx * ts + (ts - Entities.Npc.BodyWidth) * 0.5f;
            var targetY = ty * ts + (ts - Entities.Npc.BodyHeight) * 0.5f;
            var dx = targetX - npc.X;
            var dy = targetY - npc.Y;
            var dist = MathF.Sqrt(dx * dx + dy * dy);

            if (dist <= MathF.Max(ArriveEpsilon, maxStep * 0.75f))
            {
                npc.PathIndex++;
                if (npc.PathIndex >= npc.Path.Count)
                {
                    npc.Path.Clear();
                    npc.PathIndex = 0;
                    npc.StuckFrames = 0;
                    StepStop(npc, map, dt);
                    StepAnim(npc, false, dt);
                    return false;
                }

                continue;
            }

            var vx = dx / dist;
            var vy = dy / dist;

            // Soft separation so crowds don't stack into one sprite.
            if (peersOnMap is not null && peersOnMap.Count > 1)
            {
                ComputeSeparation(npc, peersOnMap, out var sepX, out var sepY);
                vx += sepX * SeparationWeight;
                vy += sepY * SeparationWeight;
            }

            if (politeAvoidPos is { } avoid)
            {
                ComputePointAvoid(npc, avoid.X, avoid.Y, PlayerAvoidRadius, out var avX, out var avY);
                vx += avX * 0.35f;
                vy += avY * 0.35f;
            }

            var vLen = MathF.Sqrt(vx * vx + vy * vy);
            if (vLen > 0.001f)
            {
                vx /= vLen;
                vy /= vLen;
            }
            else
            {
                vx = dx / dist;
                vy = dy / dist;
            }

            StepVelocity(npc, vx * speed, vy * speed, speed, dt);
            var mx = npc.VelX * dt;
            var my = npc.VelY * dt;
            if (MathF.Abs(mx) > MathF.Abs(dx) && MathF.Sign(mx) == MathF.Sign(dx) && MathF.Abs(dy) < ArriveEpsilon)
                mx = dx;
            if (MathF.Abs(my) > MathF.Abs(dy) && MathF.Sign(my) == MathF.Sign(dy) && MathF.Abs(dx) < ArriveEpsilon)
                my = dy;

            var beforeX = npc.X;
            var beforeY = npc.Y;
            var stepLen = MathF.Sqrt(mx * mx + my * my);
            var moved = MoveWithCornerSlide(npc, map, mx, my, dx, dy, stepLen);
            SoakBlockedVelocity(npc, beforeX, beforeY, mx, my);
            npc.SteppedThisTick = true;

            if (faceMovement)
                npc.Facing = WalkAnim.FromDelta(moved ? (npc.X - beforeX) : dx, moved ? (npc.Y - beforeY) : dy, npc.Facing);

            npc.IsMoving = moved;
            StepAnim(npc, moved, dt);

            if (!moved)
            {
                // Track stuck progress in approximate 60Hz ticks for backwards compatibility with StuckFrames.
                npc.StuckFrames += Math.Max(1, (int)MathF.Round(dt * 60f));
                return npc.StuckFrames >= (int)(StuckRepathSeconds * 60f);
            }

            npc.StuckFrames = 0;
            return false;
        }

        StepStop(npc, map, dt);
        return false;
    }

    /// <summary>Direct vector step (used for combat strafing, sidestepping, or fallback fleeing).</summary>
    public static bool StepDirection(
        Entities.Npc npc,
        TileMap map,
        float dirX,
        float dirY,
        float dt,
        MovePace pace,
        bool faceMovement = true,
        float? topSpeed = null)
    {
        if (dt <= 0f)
        {
            npc.SteppedThisTick = true;
            return false;
        }

        var len = MathF.Sqrt(dirX * dirX + dirY * dirY);
        if (len < 0.001f)
        {
            StepStop(npc, map, dt);
            StepAnim(npc, false, dt);
            return false;
        }

        var vx = dirX / len;
        var vy = dirY / len;
        var speed = (topSpeed ?? SpeedFor(pace)) * npc.BodyDamage.MoveSpeedScale;
        StepVelocity(npc, vx * speed, vy * speed, speed, dt);
        var mx = npc.VelX * dt;
        var my = npc.VelY * dt;
        var beforeX = npc.X;
        var beforeY = npc.Y;
        var x = npc.X;
        var y = npc.Y;
        Collision.Move(map, ref x, ref y, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight, mx, my);
        npc.X = x;
        npc.Y = y;
        SoakBlockedVelocity(npc, beforeX, beforeY, mx, my);
        npc.SteppedThisTick = true;

        var moved = MathF.Abs(npc.X - beforeX) > 0.001f || MathF.Abs(npc.Y - beforeY) > 0.001f;
        if (faceMovement)
            npc.Facing = WalkAnim.FromDelta(vx, vy, npc.Facing);
        npc.IsMoving = moved;
        StepAnim(npc, moved, dt);
        return moved;
    }

    private static bool MoveWithCornerSlide(
        Entities.Npc npc,
        TileMap map,
        float mx,
        float my,
        float goalDx,
        float goalDy,
        float maxStep)
    {
        var beforeX = npc.X;
        var beforeY = npc.Y;
        var x = npc.X;
        var y = npc.Y;
        Collision.Move(map, ref x, ref y, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight, mx, my);

        var movedDist = MathF.Abs(x - beforeX) + MathF.Abs(y - beforeY);
        if (movedDist < maxStep * 0.15f && maxStep > 0.01f)
        {
            // Blocked on a doorway or prop corner: try sliding cleanly along the perpendicular axis toward target.
            if (MathF.Abs(mx) >= MathF.Abs(my))
            {
                var slideY = (MathF.Abs(goalDy) > 0.25f ? MathF.Sign(goalDy) : 1f) * maxStep * 0.8f;
                Collision.Move(map, ref x, ref y, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight, 0f, slideY);
                if (MathF.Abs(y - beforeY) < 0.01f)
                    Collision.Move(map, ref x, ref y, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight, 0f, -slideY);
            }
            else
            {
                var slideX = (MathF.Abs(goalDx) > 0.25f ? MathF.Sign(goalDx) : 1f) * maxStep * 0.8f;
                Collision.Move(map, ref x, ref y, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight, slideX, 0f);
                if (MathF.Abs(x - beforeX) < 0.01f)
                    Collision.Move(map, ref x, ref y, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight, -slideX, 0f);
            }
        }

        npc.X = x;
        npc.Y = y;
        return MathF.Abs(npc.X - beforeX) > 0.001f || MathF.Abs(npc.Y - beforeY) > 0.001f;
    }

    private static void ComputeSeparation(
        Entities.Npc self,
        IReadOnlyList<Entities.Npc> peers,
        out float outX,
        out float outY)
    {
        outX = 0f;
        outY = 0f;
        var sx = self.X + Entities.Npc.BodyWidth * 0.5f;
        var sy = self.Y + Entities.Npc.BodyHeight * 0.5f;
        var r2 = SeparationRadius * SeparationRadius;

        for (var i = 0; i < peers.Count; i++)
        {
            var other = peers[i];
            if (ReferenceEquals(other, self) || other.IsDead)
                continue;
            var ox = other.X + Entities.Npc.BodyWidth * 0.5f;
            var oy = other.Y + Entities.Npc.BodyHeight * 0.5f;
            var dx = sx - ox;
            var dy = sy - oy;
            var d2 = dx * dx + dy * dy;
            if (d2 >= r2)
                continue;
            if (d2 < 0.01f)
            {
                // Deterministic tie-breaker when two NPCs start on the exact same pixel.
                var hash = StringComparer.Ordinal.GetHashCode(self.Id);
                outX += (hash & 1) == 0 ? 1f : -1f;
                outY += (hash & 2) == 0 ? 0.5f : -0.5f;
                continue;
            }

            var d = MathF.Sqrt(d2);
            var weight = (SeparationRadius - d) / SeparationRadius;
            outX += (dx / d) * weight;
            outY += (dy / d) * weight;
        }
    }

    private static void ComputePointAvoid(
        Entities.Npc self,
        float px,
        float py,
        float radius,
        out float outX,
        out float outY)
    {
        outX = 0f;
        outY = 0f;
        var sx = self.X + Entities.Npc.BodyWidth * 0.5f;
        var sy = self.Y + Entities.Npc.BodyHeight * 0.5f;
        var dx = sx - px;
        var dy = sy - py;
        var d2 = dx * dx + dy * dy;
        if (d2 < 0.01f || d2 >= radius * radius)
            return;
        var d = MathF.Sqrt(d2);
        var weight = (radius - d) / radius;
        outX = (dx / d) * weight;
        outY = (dy / d) * weight;
    }

    public static void StepAnim(Entities.Npc npc, bool moving, float dt)
    {
        var frame = npc.AnimFrame;
        var anim = npc.AnimTime;
        WalkAnim.Step(moving, dt, ref anim, ref frame);
        npc.AnimTime = anim;
        npc.AnimFrame = frame;
    }
}
