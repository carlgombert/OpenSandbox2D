using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Drives real-time multi-map commuting along <see cref="WorldNavGraph"/> door and train links.
/// Uses full A* pathing + smooth steering on active player maps, and lightweight progress-based
/// transit on off-map locations (materializing NPCs mid-walk when a player enters the map).
/// </summary>
public static class CommutePlanner
{
    public const float DoorUsePauseSeconds = 0.22f;

    /// <summary>
    /// Steps an NPC toward <paramref name="dest"/> across one or more maps.
    /// Returns true once the NPC is standing on the destination map at the resolved goal tile.
    /// </summary>
    public static bool StepToward(
        NpcAgent agent,
        NpcPlace dest,
        string destPlaceId,
        float dt,
        bool isOnActivePlayerMap,
        bool trainsRunning,
        Func<string, TileMap?> mapLookup,
        NavGridCache navCache,
        WorldNavGraph worldGraph,
        IReadOnlyList<Entities.Npc>? peersOnMap,
        (float X, float Y)? politeAvoidPos,
        List<NpcDoorEvent> doorEvents,
        MovePace pace = MovePace.Walk)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;

        // Recompute inter-map route if destination changed or we have no route for another map.
        var targetChanged = !string.Equals(brain.CommuteTargetMapId, dest.MapId, StringComparison.OrdinalIgnoreCase) ||
                            brain.CommuteTargetX != dest.X ||
                            brain.CommuteTargetY != dest.Y ||
                            !string.Equals(brain.CommuteTargetPlaceId, destPlaceId, StringComparison.OrdinalIgnoreCase);

        if (targetChanged)
        {
            brain.CommuteTargetPlaceId = destPlaceId;
            brain.CommuteTargetMapId = dest.MapId;
            brain.CommuteTargetX = dest.X;
            brain.CommuteTargetY = dest.Y;
            brain.ClearRoute();
            npc.NeedsRepath = true;
        }

        // Cross-map transit required
        if (!string.Equals(npc.MapId, dest.MapId, StringComparison.OrdinalIgnoreCase))
        {
            if (brain.Route.Count == 0 || brain.RouteIndex >= brain.Route.Count ||
                !string.Equals(brain.Route[brain.RouteIndex].FromMap, npc.MapId, StringComparison.OrdinalIgnoreCase))
            {
                if (!worldGraph.FindRoute(npc.MapId, dest.MapId, trainsRunning, mapLookup, brain.Route))
                {
                    // Disconnected maps (e.g. train locked or isolated set): fallback snap.
                    SnapToPlace(agent, dest, mapLookup(dest.MapId), navCache);
                    return true;
                }

                brain.RouteIndex = 0;
                brain.DoorPauseTimer = 0f;
                brain.OffMapTravelTotal = 0f;
                brain.OffMapTravelTimer = 0f;
                npc.NeedsRepath = true;
            }

            var leg = brain.Route[brain.RouteIndex];
            if (!isOnActivePlayerMap)
            {
                StepOffMapLeg(agent, leg, dt, mapLookup, navCache, doorEvents);
                return false;
            }

            StepOnMapLeg(agent, leg, dt, mapLookup, navCache, peersOnMap, politeAvoidPos, doorEvents, pace);
            return false;
        }

        // Same map as destination
        var map = mapLookup(npc.MapId);
        if (map is null)
            return true;

        var nav = navCache.GetOrBuild(map);
        var (goalX, goalY) = nav.ResolveWalkable(dest.X, dest.Y);
        var ts = map.TileSize;
        var atGoal = npc.TileX(ts) == goalX && npc.TileY(ts) == goalY;

        if (!isOnActivePlayerMap)
            return StepOffMapSameMap(agent, map, nav, navCache, goalX, goalY, dt);

        if (atGoal)
        {
            NpcMover.ClearPath(npc);
            brain.HasOffMapStart = false;
            return true;
        }

        if (npc.NeedsRepath || npc.Path.Count == 0)
        {
            npc.NeedsRepath = false;
            var sx = npc.TileX(ts);
            var sy = npc.TileY(ts);
            var path = navCache.Scratch.PathBuffer;
            if (AStarPathfinder.FindPath(nav, navCache.Scratch, sx, sy, goalX, goalY, path,
                    useTerrainCosts: true, penalizedTile: brain.PenalizedTile))
            {
                AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
                NpcMover.SetPath(npc, path);
            }
            else
            {
                // Unreachable within map (e.g. boxed in): snap cleanly rather than freezing forever.
                SnapToPlace(agent, new NpcPlace(dest.MapId, goalX, goalY, dest.Facing), map, navCache);
                return true;
            }
        }

        var stuck = NpcLocomotion.StepPath(npc, map, dt, pace, peersOnMap, politeAvoidPos);
        if (stuck)
        {
            if (npc.PathIndex < npc.Path.Count)
            {
                brain.PenalizedTile = npc.Path[npc.PathIndex];
                brain.PenaltyTimer = 2.0f;
            }

            npc.NeedsRepath = true;
            npc.StuckFrames = 0;
        }

        return npc.TileX(ts) == goalX && npc.TileY(ts) == goalY && npc.Path.Count == 0;
    }

    private static void StepOnMapLeg(
        NpcAgent agent,
        TravelLeg leg,
        float dt,
        Func<string, TileMap?> mapLookup,
        NavGridCache navCache,
        IReadOnlyList<Entities.Npc>? peersOnMap,
        (float X, float Y)? politeAvoidPos,
        List<NpcDoorEvent> doorEvents,
        MovePace pace)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var map = mapLookup(npc.MapId);
        if (map is null)
        {
            TransitionLeg(agent, leg, mapLookup, navCache, doorEvents);
            return;
        }

        var nav = navCache.GetOrBuild(map);
        var ts = map.TileSize;
        var (apronX, apronY) = leg.Kind == TravelLegKind.Door
            ? ResolveDoorApron(nav, leg.ExitX, leg.ExitY)
            : nav.ResolveWalkable(leg.ExitX, leg.ExitY);

        var atApron = Math.Abs(npc.TileX(ts) - apronX) + Math.Abs(npc.TileY(ts) - apronY) <= 1 &&
                      npc.Path.Count == 0;
        if (npc.TileX(ts) == apronX && npc.TileY(ts) == apronY)
            atApron = true;

        if (atApron)
        {
            NpcMover.ClearPath(npc);
            var (dx, dy) = nav.TileCenter(leg.ExitX, leg.ExitY);
            npc.Facing = WalkAnim.FromDelta(dx - (npc.X + Entities.Npc.BodyWidth * 0.5f),
                dy - (npc.Y + Entities.Npc.BodyHeight * 0.5f), npc.Facing);
            NpcLocomotion.StepAnim(npc, false, dt);
            brain.DoorPauseTimer += dt;
            var pauseNeed = leg.Kind == TravelLegKind.Door ? DoorUsePauseSeconds : Math.Min(1.0f, leg.EstimatedSeconds);
            if (brain.DoorPauseTimer >= pauseNeed)
            {
                brain.DoorPauseTimer = 0f;
                TransitionLeg(agent, leg, mapLookup, navCache, doorEvents);
            }

            return;
        }

        if (npc.NeedsRepath || npc.Path.Count == 0)
        {
            npc.NeedsRepath = false;
            var sx = npc.TileX(ts);
            var sy = npc.TileY(ts);
            var path = navCache.Scratch.PathBuffer;
            if (AStarPathfinder.FindPath(nav, navCache.Scratch, sx, sy, apronX, apronY, path,
                    useTerrainCosts: true, penalizedTile: brain.PenalizedTile))
            {
                AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
                NpcMover.SetPath(npc, path);
            }
            else
            {
                TransitionLeg(agent, leg, mapLookup, navCache, doorEvents);
                return;
            }
        }

        var stuck = NpcLocomotion.StepPath(npc, map, dt, pace, peersOnMap, politeAvoidPos);
        if (stuck)
        {
            if (npc.PathIndex < npc.Path.Count)
            {
                brain.PenalizedTile = npc.Path[npc.PathIndex];
                brain.PenaltyTimer = 2.0f;
            }

            npc.NeedsRepath = true;
            npc.StuckFrames = 0;
        }
    }

    private static void StepOffMapLeg(
        NpcAgent agent,
        TravelLeg leg,
        float dt,
        Func<string, TileMap?> mapLookup,
        NavGridCache navCache,
        List<NpcDoorEvent> doorEvents)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var map = mapLookup(npc.MapId);
        var ts = map?.TileSize ?? 16;

        if (brain.OffMapTravelTotal <= 0f)
        {
            var destX = leg.ExitX * ts + (ts - Entities.Npc.BodyWidth) * 0.5f;
            var destY = leg.ExitY * ts + (ts - Entities.Npc.BodyHeight) * 0.5f;
            var dist = MathF.Sqrt((destX - npc.X) * (destX - npc.X) + (destY - npc.Y) * (destY - npc.Y));
            brain.OffMapStartX = npc.X;
            brain.OffMapStartY = npc.Y;
            brain.HasOffMapStart = true;

            if (map is not null)
            {
                var nav = navCache.GetOrBuild(map);
                var (ax, ay) = leg.Kind == TravelLegKind.Door
                    ? ResolveDoorApron(nav, leg.ExitX, leg.ExitY)
                    : nav.ResolveWalkable(leg.ExitX, leg.ExitY);
                var path = navCache.Scratch.PathBuffer;
                if (AStarPathfinder.FindPath(nav, navCache.Scratch, npc.TileX(ts), npc.TileY(ts), ax, ay, path, useTerrainCosts: true) &&
                    path.Count > 0)
                {
                    NpcMover.SetPath(npc, path);
                    dist = path.Count * ts;
                }
            }

            brain.OffMapTravelTotal = Math.Max(0.4f, dist / NpcLocomotion.WalkSpeed + leg.EstimatedSeconds);
            brain.OffMapTravelTimer = 0f;
        }

        brain.OffMapTravelTimer += dt;
        var u = Math.Clamp(brain.OffMapTravelTimer / brain.OffMapTravelTotal, 0f, 1f);
        if (map is not null)
        {
            var nav = navCache.GetOrBuild(map);
            if (npc.Path.Count > 0)
            {
                // Advance along the real walkable A* path so NPCs never materialize inside locked yards/rooms!
                var idx = Math.Clamp((int)MathF.Floor(u * (npc.Path.Count - 1)), 0, npc.Path.Count - 1);
                var (ptx, pty) = npc.Path[idx];
                var (wx, wy) = nav.NpcOriginForTile(ptx, pty);
                npc.X = wx;
                npc.Y = wy;
                npc.PathIndex = idx;
            }
            else if (brain.HasOffMapStart)
            {
                var (ax, ay) = leg.Kind == TravelLegKind.Door
                    ? ResolveDoorApron(nav, leg.ExitX, leg.ExitY)
                    : nav.ResolveWalkable(leg.ExitX, leg.ExitY);
                var (tx, ty) = nav.NpcOriginForTile(ax, ay);
                var ix = brain.OffMapStartX + (tx - brain.OffMapStartX) * u;
                var iy = brain.OffMapStartY + (ty - brain.OffMapStartY) * u;
                var rx = (int)((ix + Entities.Npc.BodyWidth * 0.5f) / ts);
                var ry = (int)((iy + Entities.Npc.BodyHeight * 0.5f) / ts);
                if (!nav.IsBlocked(rx, ry))
                {
                    var (wx, wy) = nav.NpcOriginForTile(rx, ry);
                    npc.X = wx;
                    npc.Y = wy;
                }
            }
        }

        if (brain.OffMapTravelTimer >= brain.OffMapTravelTotal)
        {
            brain.OffMapTravelTotal = 0f;
            brain.OffMapTravelTimer = 0f;
            brain.HasOffMapStart = false;
            TransitionLeg(agent, leg, mapLookup, navCache, doorEvents);
        }
    }

    private static bool StepOffMapSameMap(
        NpcAgent agent,
        TileMap map,
        NavGrid nav,
        NavGridCache navCache,
        int goalX,
        int goalY,
        float dt)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var ts = map.TileSize;
        if (npc.TileX(ts) == goalX && npc.TileY(ts) == goalY)
        {
            brain.OffMapTravelTotal = 0f;
            brain.HasOffMapStart = false;
            return true;
        }

        var (gx, gy) = nav.NpcOriginForTile(goalX, goalY);
        if (brain.OffMapTravelTotal <= 0f)
        {
            var dist = MathF.Sqrt((gx - npc.X) * (gx - npc.X) + (gy - npc.Y) * (gy - npc.Y));
            brain.OffMapStartX = npc.X;
            brain.OffMapStartY = npc.Y;
            brain.HasOffMapStart = true;
            var path = navCache.Scratch.PathBuffer;
            if (AStarPathfinder.FindPath(nav, navCache.Scratch, npc.TileX(ts), npc.TileY(ts), goalX, goalY, path, useTerrainCosts: true) &&
                path.Count > 0)
            {
                NpcMover.SetPath(npc, path);
                dist = path.Count * ts;
            }
            brain.OffMapTravelTotal = Math.Max(0.25f, dist / NpcLocomotion.WalkSpeed);
            brain.OffMapTravelTimer = 0f;
        }

        brain.OffMapTravelTimer += dt;
        var u = Math.Clamp(brain.OffMapTravelTimer / brain.OffMapTravelTotal, 0f, 1f);
        if (npc.Path.Count > 0)
        {
            var idx = Math.Clamp((int)MathF.Floor(u * (npc.Path.Count - 1)), 0, npc.Path.Count - 1);
            var (ptx, pty) = npc.Path[idx];
            var (wx, wy) = nav.NpcOriginForTile(ptx, pty);
            npc.X = wx;
            npc.Y = wy;
            npc.PathIndex = idx;
        }
        else
        {
            var ix = brain.OffMapStartX + (gx - brain.OffMapStartX) * u;
            var iy = brain.OffMapStartY + (gy - brain.OffMapStartY) * u;
            var rx = (int)((ix + Entities.Npc.BodyWidth * 0.5f) / ts);
            var ry = (int)((iy + Entities.Npc.BodyHeight * 0.5f) / ts);
            if (!nav.IsBlocked(rx, ry))
            {
                var (wx, wy) = nav.NpcOriginForTile(rx, ry);
                npc.X = wx;
                npc.Y = wy;
            }
        }

        if (u >= 1f)
        {
            NpcMover.ClearPath(npc);
            npc.X = gx;
            npc.Y = gy;
            npc.ResetVelocity();
            brain.OffMapTravelTotal = 0f;
            brain.OffMapTravelTimer = 0f;
            brain.HasOffMapStart = false;
            npc.NeedsRepath = false;
            return true;
        }

        return false;
    }

    private static void TransitionLeg(
        NpcAgent agent,
        TravelLeg leg,
        Func<string, TileMap?> mapLookup,
        NavGridCache navCache,
        List<NpcDoorEvent> doorEvents)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;

        if (leg.Kind == TravelLegKind.Door)
            doorEvents.Add(new NpcDoorEvent(npc.Id, leg.FromMap, leg.ExitX, leg.ExitY, leg.ToMap));

        NpcMover.ClearPath(npc);
        npc.ResetVelocity();
        npc.Anim.ResetMotion();
        npc.MapId = leg.ToMap;
        var destMap = mapLookup(leg.ToMap);
        var tx = leg.ArriveX;
        var ty = leg.ArriveY;
        var ts = destMap?.TileSize ?? 16;
        if (destMap is not null)
        {
            var nav = navCache.GetOrBuild(destMap);
            (tx, ty) = nav.ResolveWalkable(tx, ty);
            var (wx, wy) = nav.NpcOriginForTile(tx, ty);
            npc.X = wx;
            npc.Y = wy;
        }
        else
        {
            npc.X = tx * ts + (ts - Entities.Npc.BodyWidth) * 0.5f;
            npc.Y = ty * ts + (ts - Entities.Npc.BodyHeight) * 0.5f;
        }

        brain.RouteIndex++;
        brain.HasOffMapStart = false;
        brain.OffMapTravelTotal = 0f;
        npc.NeedsRepath = true;
    }

    private static (int X, int Y) ResolveDoorApron(NavGrid nav, int doorX, int doorY)
    {
        var door = new Door(doorX, doorY, "", 0, 0);
        return nav.TryGetDoorApproach(door, out var ax, out var ay)
            ? (ax, ay)
            : nav.ResolveWalkable(doorX, doorY);
    }

    public static void SnapToPlace(NpcAgent agent, NpcPlace place, TileMap? mapIfSame, NavGridCache? navCache)
    {
        var npc = agent.Entity;
        agent.Brain.ClearRoute();
        NpcBrain.TeleportToPlace(npc, place, mapIfSame, navCache);
        if (place.Facing is { } f)
            npc.Facing = f;
        agent.Brain.DesiredIdleFacing = place.Facing;
    }
}
