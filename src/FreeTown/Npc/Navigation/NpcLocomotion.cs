using FreeTown.Entities;
using FreeTown.Rendering;
using FreeTown.World;

namespace FreeTown.NpcAi;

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
        bool faceMovement = true)
    {
        if (npc.Path.Count == 0 || npc.PathIndex >= npc.Path.Count)
        {
            npc.IsMoving = false;
            npc.StuckFrames = 0;
            return false;
        }

        var ts = map.TileSize;
        var speed = SpeedFor(pace) * npc.BodyDamage.MoveSpeedScale;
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
                // Only snap if snapping doesn't push into a solid box.
                if (!Collision.OverlapsSolid(map, targetX, targetY, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight))
                {
                    npc.X = targetX;
                    npc.Y = targetY;
                }

                npc.PathIndex++;
                if (npc.PathIndex >= npc.Path.Count)
                {
                    npc.Path.Clear();
                    npc.PathIndex = 0;
                    npc.IsMoving = false;
                    npc.StuckFrames = 0;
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

            var mx = vx * maxStep;
            var my = vy * maxStep;
            if (MathF.Abs(mx) > MathF.Abs(dx) && MathF.Sign(mx) == MathF.Sign(dx) && MathF.Abs(dy) < ArriveEpsilon)
                mx = dx;
            if (MathF.Abs(my) > MathF.Abs(dy) && MathF.Sign(my) == MathF.Sign(dy) && MathF.Abs(dx) < ArriveEpsilon)
                my = dy;

            var moved = MoveWithCornerSlide(npc, map, mx, my, dx, dy, maxStep);
            if (faceMovement)
                npc.Facing = WalkAnim.FromDelta(moved ? (npc.X - (targetX - dx)) : dx, moved ? (npc.Y - (targetY - dy)) : dy, npc.Facing);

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

        npc.IsMoving = false;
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
        bool faceMovement = true)
    {
        var len = MathF.Sqrt(dirX * dirX + dirY * dirY);
        if (len < 0.001f)
        {
            npc.IsMoving = false;
            StepAnim(npc, false, dt);
            return false;
        }

        var vx = dirX / len;
        var vy = dirY / len;
        var step = SpeedFor(pace) * npc.BodyDamage.MoveSpeedScale * dt;
        var beforeX = npc.X;
        var beforeY = npc.Y;
        var x = npc.X;
        var y = npc.Y;
        Collision.Move(map, ref x, ref y, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight, vx * step, vy * step);
        npc.X = x;
        npc.Y = y;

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
