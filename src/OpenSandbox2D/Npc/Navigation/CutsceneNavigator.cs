using OpenSandbox2D.Entities;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Pure C# pathfinder for cutscene character movement. Reuses the exact same <see cref="NavGrid"/>,
/// <see cref="AStarPathfinder"/>, and body-width <see cref="AStarPathfinder.SmoothTilePath"/> used
/// by live NPCs so cutscene characters route cleanly around walls, tanks, benches, desks, and props.
/// </summary>
public static class CutsceneNavigator
{
    public static IReadOnlyList<(float X, float Y)>? FindPath(
        NavGrid nav,
        NavScratch scratch,
        float fromTileX,
        float fromTileY,
        float toTileX,
        float toTileY,
        bool allowBlockedGoal = false)
    {
        var map = nav.Map;
        var ts = map.TileSize;

        // Short unobstructed move directly to a collision-free fractional target (e.g. half-tile step up to glass).
        var startCx = fromTileX * ts + ts * 0.5f;
        var startCy = fromTileY * ts + ts * 0.5f;
        var endCx = toTileX * ts + ts * 0.5f;
        var endCy = toTileY * ts + ts * 0.5f;
        var endBlocked = OverlapsAtTile(map, toTileX, toTileY);

        if (!endBlocked && nav.HasClearWalkSegment(startCx, startCy, endCx, endCy))
            return new[] { (toTileX, toTileY) };

        var rawSx = (int)MathF.Floor(fromTileX + 0.5f);
        var rawSy = (int)MathF.Floor(fromTileY + 0.5f);
        var rawGx = (int)MathF.Floor(toTileX + 0.5f);
        var rawGy = (int)MathF.Floor(toTileY + 0.5f);

        var (sx, sy) = nav.ResolveWalkable(rawSx, rawSy, maxRadius: 4);
        var (gx, gy) = nav.ResolveWalkable(rawGx, rawGy, maxRadius: 4);
        if (nav.IsBlocked(sx, sy) || nav.IsBlocked(gx, gy))
            return null;

        var tiles = new List<(int X, int Y)>(32);
        if (!AStarPathfinder.FindPath(nav, scratch, sx, sy, gx, gy, tiles, useTerrainCosts: true))
            return null;

        AStarPathfinder.SmoothTilePath(nav, sx, sy, tiles);

        var waypoints = new List<(float X, float Y)>(tiles.Count + 2);

        // If the actor started slightly inside a blocked margin (e.g. next to a doorway/platform edge),
        // step onto the resolved walkable tile first so the first segment doesn't cut through a prop.
        if (OverlapsAtTile(map, fromTileX, fromTileY) && (tiles.Count == 0 || tiles[0] != (sx, sy)))
            waypoints.Add((sx, sy));

        for (var i = 0; i < tiles.Count; i++)
            waypoints.Add((tiles[i].X, tiles[i].Y));

        if (!endBlocked)
        {
            // Land on the exact fractional mark when it is collision-free and reachable from the last tile.
            var lastX = waypoints.Count > 0 ? waypoints[^1].X : fromTileX;
            var lastY = waypoints.Count > 0 ? waypoints[^1].Y : fromTileY;
            var lastCx = lastX * ts + ts * 0.5f;
            var lastCy = lastY * ts + ts * 0.5f;
            if (waypoints.Count > 0 && MathF.Abs(lastX - toTileX) + MathF.Abs(lastY - toTileY) < 1.25f)
            {
                var prevCx = waypoints.Count > 1 ? waypoints[^2].X * ts + ts * 0.5f : startCx;
                var prevCy = waypoints.Count > 1 ? waypoints[^2].Y * ts + ts * 0.5f : startCy;
                if (nav.HasClearWalkSegment(prevCx, prevCy, endCx, endCy))
                    waypoints[^1] = (toTileX, toTileY);
                else if (nav.HasClearWalkSegment(lastCx, lastCy, endCx, endCy))
                    waypoints.Add((toTileX, toTileY));
            }
            else if (nav.HasClearWalkSegment(lastCx, lastCy, endCx, endCy))
            {
                waypoints.Add((toTileX, toTileY));
            }
        }
        else if (allowBlockedGoal)
        {
            // Door exit or train boarding: walk around every obstacle up to the walkable apron, then step in.
            waypoints.Add((toTileX, toTileY));
        }

        if (waypoints.Count == 0)
            waypoints.Add((gx, gy));

        return waypoints;
    }

    private static bool OverlapsAtTile(TileMap map, float tileX, float tileY)
    {
        var ts = map.TileSize;
        var ox = tileX * ts + (ts - Npc.BodyWidth) * 0.5f;
        var oy = tileY * ts + (ts - Npc.BodyHeight) * 0.5f;
        return Collision.OverlapsSolid(map, ox, oy, Npc.BodyWidth, Npc.BodyHeight);
    }
}
