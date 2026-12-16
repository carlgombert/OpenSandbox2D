namespace OpenSandbox2D.NpcAi;

public readonly record struct ReachableTile(int X, int Y, int Steps, int ParentIndex);

/// <summary>
/// Single-pass bounded BFS flood for tactical tile evaluation (fleeing, cover-seeking,
/// flanking, vantage points, safe-door escape). Replaces repeated full-map BFS calls
/// (~500x faster, zero per-call grid allocations).
/// </summary>
public static class TacticalField
{
    private static readonly (int dx, int dy)[] Cardinals = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>
    /// Floods walkable tiles within <paramref name="maxSteps"/> of (<paramref name="startX"/>, <paramref name="startY"/>).
    /// Entry 0 is always the start tile (with ParentIndex = -1).
    /// </summary>
    public static void Flood(
        IWalkGrid grid,
        NavScratch scratch,
        int startX,
        int startY,
        int maxSteps,
        List<ReachableTile> outTiles)
    {
        outTiles.Clear();
        if (startX < 0 || startY < 0 || startX >= grid.Width || startY >= grid.Height)
            return;

        var w = grid.Width;
        var h = grid.Height;
        var gen = scratch.NextGeneration(w * h);
        var seenGen = scratch.SeenGen;
        var stepDist = scratch.StepDist;
        var queue = scratch.BfsQueue;

        var startCell = startY * w + startX;
        seenGen[startCell] = gen;
        stepDist[startCell] = 0;
        outTiles.Add(new ReachableTile(startX, startY, 0, -1));
        // Store the index inside outTiles in the queue so parent links stay self-contained.
        queue.Enqueue(0);

        while (queue.Count > 0)
        {
            var listIdx = queue.Dequeue();
            var cur = outTiles[listIdx];
            if (cur.Steps >= maxSteps)
                continue;

            var nextSteps = cur.Steps + 1;
            for (var i = 0; i < 4; i++)
            {
                var (dx, dy) = Cardinals[i];
                var nx = cur.X + dx;
                var ny = cur.Y + dy;
                if (nx < 0 || ny < 0 || nx >= w || ny >= h || grid.IsBlocked(nx, ny))
                    continue;

                var cell = ny * w + nx;
                if (seenGen[cell] == gen)
                    continue;

                seenGen[cell] = gen;
                stepDist[cell] = nextSteps;
                var nextListIdx = outTiles.Count;
                outTiles.Add(new ReachableTile(nx, ny, nextSteps, listIdx));
                queue.Enqueue(nextListIdx);
            }
        }
    }

    /// <summary>Reconstructs the exact tile path from start (exclusive) to tiles[targetListIndex] (inclusive).</summary>
    public static void ReconstructPath(
        IReadOnlyList<ReachableTile> tiles,
        int targetListIndex,
        List<(int X, int Y)> outPath)
    {
        outPath.Clear();
        if (targetListIndex <= 0 || targetListIndex >= tiles.Count)
            return;

        var idx = targetListIndex;
        while (idx > 0)
        {
            var t = tiles[idx];
            outPath.Add((t.X, t.Y));
            idx = t.ParentIndex;
        }

        outPath.Reverse();
    }
}
