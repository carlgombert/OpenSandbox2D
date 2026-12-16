using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Police;

/// <summary>
/// Pure-C# tactical spawn tile selector for police reinforcements.
/// Outdoors: chooses walkable road/sidewalk tiles outside the immediate viewport around the player.
/// Indoors: chooses the exit door's entry apron so officers always breach realistically through doors.
/// </summary>
public static class PoliceSpawner
{
    private const float MinOutdoorDistPx = 190f;
    private const float IdealOutdoorDistPx = 265f;
    private const float MaxOutdoorDistPx = 420f;

    public static bool TryChooseSpawnTile(
        TileMap map,
        NavGrid nav,
        float playerX,
        float playerY,
        IReadOnlyList<Entities.Npc> existingOnMap,
        Random rng,
        out int spawnX,
        out int spawnY,
        out bool fromDoor)
    {
        spawnX = map.SpawnX;
        spawnY = map.SpawnY;
        fromDoor = false;

        var isInterior = map.Id.StartsWith("interior", StringComparison.OrdinalIgnoreCase);
        if (isInterior)
            return TryChooseInteriorDoorSpawn(map, nav, playerX, playerY, existingOnMap, out spawnX, out spawnY, out fromDoor);

        return TryChooseOutdoorSpawn(map, nav, playerX, playerY, existingOnMap, rng, out spawnX, out spawnY);
    }

    private static bool TryChooseInteriorDoorSpawn(
        TileMap map,
        NavGrid nav,
        float playerX,
        float playerY,
        IReadOnlyList<Entities.Npc> existingOnMap,
        out int spawnX,
        out int spawnY,
        out bool fromDoor)
    {
        spawnX = map.SpawnX;
        spawnY = map.SpawnY;
        fromDoor = true;

        var ts = map.TileSize;
        var candidates = new List<(int X, int Y, float Score)>();

        foreach (var d in map.Doors)
        {
            if (nav.TryGetDoorApproach(d, out var ax, out var ay))
                AddUniqueCandidate(candidates, ax, ay, map, nav, playerX, playerY, existingOnMap);
            // Also try adjacent tiles around the door apron so squads don't overlap on one tile
            for (var oy = -1; oy <= 1; oy++)
            for (var ox = -1; ox <= 1; ox++)
            {
                var nx = ax + ox;
                var ny = ay + oy;
                if (!nav.IsBlocked(nx, ny))
                    AddUniqueCandidate(candidates, nx, ny, map, nav, playerX, playerY, existingOnMap);
            }
        }

        if (candidates.Count == 0)
        {
            var (rx, ry) = nav.ResolveWalkable(map.SpawnX, map.SpawnY);
            spawnX = rx;
            spawnY = ry;
            return !nav.IsBlocked(rx, ry);
        }

        candidates.Sort((a, b) => b.Score.CompareTo(a.Score));
        spawnX = candidates[0].X;
        spawnY = candidates[0].Y;
        return true;

        static void AddUniqueCandidate(
            List<(int X, int Y, float Score)> list,
            int tx,
            int ty,
            TileMap map,
            NavGrid nav,
            float playerX,
            float playerY,
            IReadOnlyList<Entities.Npc> existing)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i].X == tx && list[i].Y == ty)
                    return;
            }

            var (wx, wy) = nav.TileCenter(tx, ty);
            var dist = MathF.Sqrt((wx - playerX) * (wx - playerX) + (wy - playerY) * (wy - playerY));
            // Never spawn directly on top of the player if they are blocking the doorway
            if (dist < 22f)
                return;

            var score = MathF.Min(dist, 96f);
            var ts = map.TileSize;
            for (var i = 0; i < existing.Count; i++)
            {
                var n = existing[i];
                if (n.IsDead)
                    continue;
                if (n.TileX(ts) == tx && n.TileY(ts) == ty)
                    score -= 60f;
            }

            list.Add((tx, ty, score));
        }
    }

    private static bool TryChooseOutdoorSpawn(
        TileMap map,
        NavGrid nav,
        float playerX,
        float playerY,
        IReadOnlyList<Entities.Npc> existingOnMap,
        Random rng,
        out int spawnX,
        out int spawnY)
    {
        spawnX = map.SpawnX;
        spawnY = map.SpawnY;
        var ts = map.TileSize;
        var ptx = (int)(playerX / ts);
        var pty = (int)(playerY / ts);

        var best = new List<(int X, int Y, float Score)>(16);

        // Sample ring of candidate tiles around the player (off-screen streets/sidewalks preferred)
        var step = Math.Max(1, Math.Min(map.Width, map.Height) > 70 ? 2 : 1);
        var maxTiles = (int)(MaxOutdoorDistPx / ts) + 2;
        var x0 = Math.Max(1, ptx - maxTiles);
        var x1 = Math.Min(map.Width - 2, ptx + maxTiles);
        var y0 = Math.Max(1, pty - maxTiles);
        var y1 = Math.Min(map.Height - 2, pty + maxTiles);

        for (var ty = y0; ty <= y1; ty += step)
        for (var tx = x0; tx <= x1; tx += step)
        {
            if (nav.IsBlocked(tx, ty))
                continue;

            var (wx, wy) = nav.TileCenter(tx, ty);
            var dist = MathF.Sqrt((wx - playerX) * (wx - playerX) + (wy - playerY) * (wy - playerY));
            if (dist < MinOutdoorDistPx || dist > MaxOutdoorDistPx)
                continue;

            var score = 100f - MathF.Abs(dist - IdealOutdoorDistPx) * 0.35f;

            // Strongly prefer sidewalks, roads, plazas (low move cost in NavGrid)
            var cost = nav.MoveCost(tx, ty);
            if (cost <= 1.0f)
                score += 28f;
            else if (cost <= 1.15f)
                score += 12f;

            // Slight bonus for spawning out of direct line of sight (emerging around buildings!)
            if (!nav.HasClearSight(playerX, playerY, wx, wy))
                score += 22f;

            // Avoid stacking on existing NPCs/officers
            for (var i = 0; i < existingOnMap.Count; i++)
            {
                var n = existingOnMap[i];
                if (n.IsDead)
                    continue;
                var ndx = n.X - wx;
                var ndy = n.Y - wy;
                if (ndx * ndx + ndy * ndy < 40f * 40f)
                    score -= 35f;
            }

            if (best.Count < 12)
            {
                best.Add((tx, ty, score));
            }
            else
            {
                var worstIdx = 0;
                for (var k = 1; k < best.Count; k++)
                {
                    if (best[k].Score < best[worstIdx].Score)
                        worstIdx = k;
                }

                if (score > best[worstIdx].Score)
                    best[worstIdx] = (tx, ty, score);
            }
        }

        // Fallback for compact outdoor maps (farm, beach, cemetery, terminus): accept closer tiles near edges
        if (best.Count == 0)
        {
            for (var ty = 1; ty < map.Height - 1; ty += 2)
            for (var tx = 1; tx < map.Width - 1; tx += 2)
            {
                if (nav.IsBlocked(tx, ty))
                    continue;
                var (wx, wy) = nav.TileCenter(tx, ty);
                var dist = MathF.Sqrt((wx - playerX) * (wx - playerX) + (wy - playerY) * (wy - playerY));
                if (dist < 110f)
                    continue;
                var edgeDist = Math.Min(Math.Min(tx, map.Width - 1 - tx), Math.Min(ty, map.Height - 1 - ty));
                var score = dist * 0.5f - edgeDist * 3f;
                if (best.Count < 8)
                    best.Add((tx, ty, score));
                else
                {
                    var worstIdx = 0;
                    for (var k = 1; k < best.Count; k++)
                        if (best[k].Score < best[worstIdx].Score)
                            worstIdx = k;
                    if (score > best[worstIdx].Score)
                        best[worstIdx] = (tx, ty, score);
                }
            }
        }

        if (best.Count == 0)
            return false;

        best.Sort((a, b) => b.Score.CompareTo(a.Score));
        var pickCount = Math.Min(4, best.Count);
        var chosen = best[rng.Next(pickCount)];
        spawnX = chosen.X;
        spawnY = chosen.Y;
        return true;
    }
}
