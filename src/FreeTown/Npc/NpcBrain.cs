using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.World;

namespace FreeTown.NpcAi;

public static class NpcBrain
{
    public const float CalmRadius = 140f;
    public const float CalmSeconds = 4f;
    public const float FightRange = 120f;
    public const int FleeSearchRadius = 8;
    public const int StuckRepathFrames = 20;
    public const float WanderPauseMin = 1.2f;
    public const float WanderPauseMax = 3.5f;
    public const int WanderRadius = 4;

    public static void Tick(
        Entities.Npc npc,
        float hour,
        float dt,
        Func<string, TileMap?> mapLookup,
        float? threatX,
        float? threatY,
        string? threatMapId,
        Random rng,
        List<Projectile> pendingShots)
    {
        if (npc.IsDead)
        {
            npc.Mode = NpcMode.Dead;
            NpcMover.ClearPath(npc);
            return;
        }

        if (npc.Alerted && npc.Panic != PanicKind.Ignore)
            npc.Mode = NpcMode.Panic;

        var map = mapLookup(npc.MapId);

        if (npc.Mode == NpcMode.Panic)
        {
            TickPanic(npc, map, dt, threatX, threatY, threatMapId, pendingShots);
            return;
        }

        npc.Mode = NpcMode.Schedule;
        TickSchedule(npc, hour, dt, mapLookup, rng);
    }

    private static void TickPanic(
        Entities.Npc npc,
        TileMap? map,
        float dt,
        float? threatX,
        float? threatY,
        string? threatMapId,
        List<Projectile> pendingShots)
    {
        var sameMap = threatMapId is not null &&
                      string.Equals(npc.MapId, threatMapId, StringComparison.OrdinalIgnoreCase);
        var hasThreat = sameMap && threatX is not null && threatY is not null;

        if (hasThreat)
        {
            var cx = npc.X + Entities.Npc.BodyWidth / 2f;
            var cy = npc.Y + Entities.Npc.BodyHeight / 2f;
            var dx = cx - threatX!.Value;
            var dy = cy - threatY!.Value;
            var dist2 = dx * dx + dy * dy;
            if (dist2 > CalmRadius * CalmRadius)
                npc.CalmTimer += dt;
            else
                npc.CalmTimer = 0f;
        }
        else
        {
            npc.CalmTimer += dt;
        }

        if (npc.CalmTimer >= CalmSeconds)
        {
            npc.Alerted = false;
            npc.CalmTimer = 0f;
            npc.Mode = NpcMode.Schedule;
            npc.NeedsRepath = true;
            NpcMover.ClearPath(npc);
            return;
        }

        if (map is null || !string.Equals(map.Id, npc.MapId, StringComparison.OrdinalIgnoreCase))
            return;

        if (npc.Panic == PanicKind.Flee && hasThreat)
        {
            TickFlee(npc, map, threatX!.Value, threatY!.Value, dt);
            return;
        }

        if (npc.Panic == PanicKind.Fight && hasThreat)
        {
            NpcPanic.FaceToward(npc, threatX!.Value, threatY!.Value);
            NpcPanic.TickIdleAnim(npc, dt);
            if (TryFightShot(npc, map, threatX.Value, threatY.Value, dt, out var shot) && shot is not null)
                pendingShots.Add(shot);
            return;
        }

        NpcPanic.TickIdleAnim(npc, dt);
    }

    private static void TickFlee(Entities.Npc npc, TileMap map, float threatX, float threatY, float dt)
    {
        var grid = new TileMapWalkGrid(map);
        var ts = map.TileSize;
        var tileX = npc.TileX(ts);
        var tileY = npc.TileY(ts);

        if (npc.Path.Count == 0 || npc.StuckFrames >= StuckRepathFrames || npc.NeedsRepath)
        {
            npc.NeedsRepath = false;
            if (GridPathfinder.TryFleeGoal(grid, tileX, tileY, threatX, threatY, ts, FleeSearchRadius, out var gx, out var gy))
            {
                var path = GridPathfinder.FindPath(grid, tileX, tileY, gx, gy);
                NpcMover.SetPath(npc, path);
            }
            else
            {
                NpcMover.ClearPath(npc);
                NpcPanic.UpdateFlee(npc, threatX, threatY, map, dt);
                return;
            }
        }

        NpcMover.Step(npc, map, dt);
        if (npc.Path.Count == 0)
            NpcPanic.UpdateFlee(npc, threatX, threatY, map, dt);
    }

    private static bool TryFightShot(
        Entities.Npc npc,
        TileMap map,
        float targetX,
        float targetY,
        float dt,
        out Projectile? shot)
    {
        shot = null;
        if (!npc.Alerted || npc.Panic != PanicKind.Fight || npc.IsDead)
            return false;

        npc.FightCooldown = Math.Max(0f, npc.FightCooldown - dt);
        if (npc.FightCooldown > 0f)
            return false;

        var ox = npc.X + Entities.Npc.BodyWidth / 2f;
        var oy = npc.Y + Entities.Npc.BodyHeight / 2f;
        var dx = targetX - ox;
        var dy = targetY - oy;
        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f || len > FightRange)
            return false;

        var ts = map.TileSize;
        var grid = new TileMapWalkGrid(map);
        if (!TileLos.HasClearLos(grid, npc.TileX(ts), npc.TileY(ts),
                (int)(targetX / ts), (int)(targetY / ts)))
            return false;

        dx /= len;
        dy /= len;
        shot = new Projectile(
            ox,
            oy,
            dx * NpcPanic.FightProjectileSpeed,
            dy * NpcPanic.FightProjectileSpeed,
            NpcPanic.FightDamage,
            ownerPlayerId: -1);
        npc.FightCooldown = NpcPanic.FightInterval;
        return true;
    }

    private static void TickSchedule(
        Entities.Npc npc,
        float hour,
        float dt,
        Func<string, TileMap?> mapLookup,
        Random rng)
    {
        var map = mapLookup(npc.MapId);
        if (!ScheduleResolver.TryResolve(npc.Schedule, hour, out var block))
        {
            if (map is not null)
                NpcPanic.TickIdleAnim(npc, dt);
            return;
        }

        if (!npc.Places.TryGetValue(block.PlaceId, out var place))
        {
            if (map is not null)
                NpcPanic.TickIdleAnim(npc, dt);
            return;
        }

        var placeChanged = !string.Equals(npc.SchedulePlaceId, block.PlaceId, StringComparison.OrdinalIgnoreCase) ||
                           npc.Activity != block.Activity;
        npc.SchedulePlaceId = block.PlaceId;
        npc.Activity = block.Activity;

        // Cross-map teleport
        if (!string.Equals(npc.MapId, place.MapId, StringComparison.OrdinalIgnoreCase))
        {
            TeleportToPlace(npc, place, mapLookup(place.MapId));
            return;
        }

        if (map is null)
            return;

        var ts = map.TileSize;
        var (goalX, goalY) = Collision.ResolveWalkableSpawn(map, place.X, place.Y);
        var atGoal = npc.TileX(ts) == goalX && npc.TileY(ts) == goalY;

        if (placeChanged || npc.NeedsRepath)
        {
            npc.NeedsRepath = false;
            if (!atGoal)
            {
                var path = GridPathfinder.FindPath(new TileMapWalkGrid(map), npc.TileX(ts), npc.TileY(ts), goalX, goalY);
                NpcMover.SetPath(npc, path);
                if (path.Count == 0)
                    TeleportToPlace(npc, new NpcPlace(place.MapId, goalX, goalY), map);
            }
            else
            {
                NpcMover.ClearPath(npc);
            }
        }

        if (npc.Path.Count > 0)
        {
            NpcMover.Step(npc, map, dt);
            if (npc.StuckFrames >= StuckRepathFrames)
            {
                npc.NeedsRepath = true;
                npc.StuckFrames = 0;
            }

            return;
        }

        // Arrived — activity behavior
        switch (npc.Activity)
        {
            case NpcActivity.Wander:
                TickWander(npc, map, dt, rng);
                break;
            default:
                npc.IsMoving = false;
                NpcPanic.TickIdleAnim(npc, dt);
                break;
        }
    }

    private static void TickWander(Entities.Npc npc, TileMap map, float dt, Random rng)
    {
        npc.WanderCooldown = Math.Max(0f, npc.WanderCooldown - dt);
        if (npc.WanderCooldown > 0f)
        {
            npc.IsMoving = false;
            NpcPanic.TickIdleAnim(npc, dt);
            return;
        }

        var ts = map.TileSize;
        var grid = new TileMapWalkGrid(map);
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);
        var candidates = new List<(int x, int y)>();
        for (var dy = -WanderRadius; dy <= WanderRadius; dy++)
        {
            for (var dx = -WanderRadius; dx <= WanderRadius; dx++)
            {
                if (dx == 0 && dy == 0)
                    continue;
                var tx = sx + dx;
                var ty = sy + dy;
                if (tx < 0 || ty < 0 || tx >= map.Width || ty >= map.Height)
                    continue;
                if (map.IsBlocked(tx, ty))
                    continue;
                candidates.Add((tx, ty));
            }
        }

        if (candidates.Count == 0)
        {
            npc.WanderCooldown = WanderPauseMin;
            NpcPanic.TickIdleAnim(npc, dt);
            return;
        }

        var pick = candidates[rng.Next(candidates.Count)];
        var path = GridPathfinder.FindPath(grid, sx, sy, pick.x, pick.y);
        if (path.Count == 0)
        {
            npc.WanderCooldown = WanderPauseMin;
            NpcPanic.TickIdleAnim(npc, dt);
            return;
        }

        NpcMover.SetPath(npc, path);
        npc.WanderCooldown = WanderPauseMin + (float)rng.NextDouble() * (WanderPauseMax - WanderPauseMin);
    }

    public static void TeleportToPlace(Entities.Npc npc, NpcPlace place, TileMap? mapIfSame)
    {
        NpcMover.ClearPath(npc);
        npc.MapId = place.MapId;
        var tx = place.X;
        var ty = place.Y;
        var tileSize = mapIfSame?.TileSize ?? 16;
        if (mapIfSame is not null &&
            string.Equals(mapIfSame.Id, place.MapId, StringComparison.OrdinalIgnoreCase))
        {
            (tx, ty) = Collision.ResolveWalkableSpawn(mapIfSame, place.X, place.Y);
            tileSize = mapIfSame.TileSize;
        }

        npc.X = tx * tileSize + (tileSize - Entities.Npc.BodyWidth) / 2f;
        npc.Y = ty * tileSize + (tileSize - Entities.Npc.BodyHeight) / 2f;
        npc.IsMoving = false;
        npc.NeedsRepath = false;
    }
}
