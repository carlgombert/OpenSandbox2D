using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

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
        List<ShotRequest> pendingShots,
        NavGridCache? navCache = null,
        IReadOnlyList<Entities.Npc>? peersOnMap = null)
    {
        if (npc.IsDead)
        {
            npc.Mode = NpcMode.Dead;
            npc.ResetVelocity();
            NpcMover.ClearPath(npc);
            return;
        }

        if (npc.Alerted && npc.Panic != PanicKind.Ignore)
            npc.Mode = NpcMode.Panic;

        var map = mapLookup(npc.MapId);
        var nav = map is not null ? (navCache is not null ? navCache.GetOrBuild(map) : new NavGrid(map)) : null;
        var scratch = navCache?.Scratch ?? new NavScratch();

        npc.SteppedThisTick = false;
        if (npc.Mode == NpcMode.Panic)
        {
            TickPanic(npc, map, nav, scratch, dt, threatX, threatY, threatMapId, pendingShots, peersOnMap);
        }
        else
        {
            npc.Mode = NpcMode.Schedule;
            TickSchedule(npc, hour, dt, mapLookup, navCache, scratch, rng, peersOnMap);
        }

        if (!npc.SteppedThisTick && !npc.InBed && map is not null)
            NpcLocomotion.StepStop(npc, map, dt);
    }

    private static void TickPanic(
        Entities.Npc npc,
        TileMap? map,
        NavGrid? nav,
        NavScratch scratch,
        float dt,
        float? threatX,
        float? threatY,
        string? threatMapId,
        List<ShotRequest> pendingShots,
        IReadOnlyList<Entities.Npc>? peersOnMap)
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

        if (map is null || nav is null || !string.Equals(map.Id, npc.MapId, StringComparison.OrdinalIgnoreCase))
            return;

        if (npc.Panic == PanicKind.Flee && hasThreat)
        {
            TickFlee(npc, map, nav, scratch, threatX!.Value, threatY!.Value, dt, peersOnMap);
            return;
        }

        if (npc.Panic == PanicKind.Fight && hasThreat)
        {
            NpcPanic.FaceToward(npc, threatX!.Value, threatY!.Value);
            NpcPanic.TickIdleAnim(npc, dt);
            if (TryFightShot(npc, nav, threatX.Value, threatY.Value, dt, out var shot))
                pendingShots.Add(shot);
            return;
        }

        NpcPanic.TickIdleAnim(npc, dt);
    }

    private static void TickFlee(
        Entities.Npc npc,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        float threatX,
        float threatY,
        float dt,
        IReadOnlyList<Entities.Npc>? peersOnMap)
    {
        var ts = map.TileSize;
        var tileX = npc.TileX(ts);
        var tileY = npc.TileY(ts);

        if (npc.Path.Count == 0 || npc.StuckFrames >= StuckRepathFrames || npc.NeedsRepath)
        {
            npc.NeedsRepath = false;
            var reachable = new List<ReachableTile>(FleeSearchRadius * FleeSearchRadius * 2);
            TacticalField.Flood(nav, scratch, tileX, tileY, FleeSearchRadius, reachable);
            var bestIdx = -1;
            var bestScore = float.NegativeInfinity;
            for (var i = 1; i < reachable.Count; i++)
            {
                var r = reachable[i];
                var (wx, wy) = nav.TileCenter(r.X, r.Y);
                var ddx = wx - threatX;
                var ddy = wy - threatY;
                var score = ddx * ddx + ddy * ddy;
                if (!nav.HasClearSight(threatX, threatY, wx, wy))
                    score += 64f * 64f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            if (bestIdx > 0)
            {
                var path = new List<(int X, int Y)>();
                TacticalField.ReconstructPath(reachable, bestIdx, path);
                NpcMover.SetPath(npc, path);
            }
            else
            {
                NpcMover.ClearPath(npc);
                NpcPanic.UpdateFlee(npc, threatX, threatY, map, dt);
                return;
            }
        }

        var stuck = NpcLocomotion.StepPath(npc, map, dt, MovePace.Sprint, peersOnMap);
        if (stuck)
            npc.NeedsRepath = true;
        if (npc.Path.Count == 0)
            NpcPanic.UpdateFlee(npc, threatX, threatY, map, dt);
    }

    private static bool TryFightShot(
        Entities.Npc npc,
        NavGrid nav,
        float targetX,
        float targetY,
        float dt,
        out ShotRequest shot)
    {
        shot = default;
        if (!npc.Alerted || npc.Panic != PanicKind.Fight || npc.IsDead || npc.BodyDamage.IsDisarmed)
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

        if (!nav.HasClearSight(ox, oy, targetX, targetY))
            return false;

        shot = new ShotRequest(npc.Id, targetX, targetY);
        npc.FightCooldown = NpcPanic.FightInterval;
        return true;
    }

    private static void TickSchedule(
        Entities.Npc npc,
        float hour,
        float dt,
        Func<string, TileMap?> mapLookup,
        NavGridCache? navCache,
        NavScratch scratch,
        Random rng,
        IReadOnlyList<Entities.Npc>? peersOnMap)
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

        // Cross-map teleport (replaced by real commuting in Slice 2)
        if (!string.Equals(npc.MapId, place.MapId, StringComparison.OrdinalIgnoreCase))
        {
            TeleportToPlace(npc, place, mapLookup(place.MapId), navCache);
            return;
        }

        if (map is null)
            return;

        var nav = navCache is not null ? navCache.GetOrBuild(map) : new NavGrid(map);
        var ts = map.TileSize;
        var (goalX, goalY) = nav.ResolveWalkable(place.X, place.Y);
        var atGoal = npc.TileX(ts) == goalX && npc.TileY(ts) == goalY;

        if (placeChanged || npc.NeedsRepath)
        {
            npc.NeedsRepath = false;
            if (!atGoal)
            {
                var path = new List<(int X, int Y)>();
                if (AStarPathfinder.FindPath(nav, scratch, npc.TileX(ts), npc.TileY(ts), goalX, goalY, path, useTerrainCosts: true))
                {
                    AStarPathfinder.SmoothTilePath(nav, npc.TileX(ts), npc.TileY(ts), path);
                    NpcMover.SetPath(npc, path);
                }
                else
                {
                    TeleportToPlace(npc, new NpcPlace(place.MapId, goalX, goalY), map, navCache);
                }
            }
            else
            {
                NpcMover.ClearPath(npc);
            }
        }

        if (npc.Path.Count > 0)
        {
            var pace = npc.Activity == NpcActivity.Wander ? MovePace.Stroll : MovePace.Walk;
            var stuck = NpcLocomotion.StepPath(npc, map, dt, pace, peersOnMap);
            if (stuck)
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
                TickWander(npc, map, nav, scratch, dt, rng);
                break;
            default:
                npc.IsMoving = false;
                NpcPanic.TickIdleAnim(npc, dt);
                break;
        }
    }

    private static void TickWander(Entities.Npc npc, TileMap map, NavGrid nav, NavScratch scratch, float dt, Random rng)
    {
        npc.WanderCooldown = Math.Max(0f, npc.WanderCooldown - dt);
        if (npc.WanderCooldown > 0f)
        {
            npc.IsMoving = false;
            NpcPanic.TickIdleAnim(npc, dt);
            return;
        }

        var ts = map.TileSize;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);
        var reachable = new List<ReachableTile>(WanderRadius * WanderRadius * 2);
        TacticalField.Flood(nav, scratch, sx, sy, WanderRadius, reachable);
        if (reachable.Count <= 1)
        {
            npc.WanderCooldown = WanderPauseMin;
            NpcPanic.TickIdleAnim(npc, dt);
            return;
        }

        var pickIdx = 1 + rng.Next(reachable.Count - 1);
        var path = new List<(int X, int Y)>();
        TacticalField.ReconstructPath(reachable, pickIdx, path);
        if (path.Count == 0)
        {
            npc.WanderCooldown = WanderPauseMin;
            NpcPanic.TickIdleAnim(npc, dt);
            return;
        }

        AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
        NpcMover.SetPath(npc, path);
        npc.WanderCooldown = WanderPauseMin + (float)rng.NextDouble() * (WanderPauseMax - WanderPauseMin);
    }

    public static void TeleportToPlace(Entities.Npc npc, NpcPlace place, TileMap? mapIfSame, NavGridCache? navCache = null)
    {
        NpcMover.ClearPath(npc);
        npc.MapId = place.MapId;
        var tx = place.X;
        var ty = place.Y;
        var tileSize = mapIfSame?.TileSize ?? 16;
        if (mapIfSame is not null &&
            string.Equals(mapIfSame.Id, place.MapId, StringComparison.OrdinalIgnoreCase))
        {
            var nav = navCache is not null ? navCache.GetOrBuild(mapIfSame) : new NavGrid(mapIfSame);
            (tx, ty) = nav.ResolveWalkable(place.X, place.Y);
            tileSize = mapIfSame.TileSize;
        }

        npc.X = tx * tileSize + (tileSize - Entities.Npc.BodyWidth) / 2f;
        npc.Y = ty * tileSize + (tileSize - Entities.Npc.BodyHeight) / 2f;
        npc.IsMoving = false;
        npc.ResetVelocity();
        npc.Anim.ResetMotion();
        npc.NeedsRepath = false;
    }
}
