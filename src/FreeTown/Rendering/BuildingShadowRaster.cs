namespace FreeTown.Rendering;

/// <summary>
/// Map-space ground shadow bake: building cast sweeps + contact darkening.
/// Alpha buffer is map pixel resolution (width*tileSize × height*tileSize).
/// </summary>
public static class BuildingShadowRaster
{
    public static byte[] Raster(
        int mapWidth,
        int mapHeight,
        int tileSize,
        Func<int, int, int> tileAt,
        Func<int, int, bool> isStructure,
        Func<int, int, bool> isWall,
        float sunDirX,
        float sunDirY,
        float lengthScale,
        int wallHeightPx,
        bool castSun = true,
        IEnumerable<(float x, float y, bool solid)>? solidProps = null)
    {
        var pw = mapWidth * tileSize;
        var ph = mapHeight * tileSize;
        var alpha = new byte[pw * ph];

        // Connected structure groups → footprint rects → sun sweep (outdoors only).
        if (castSun)
        {
            var visited = new bool[mapWidth * mapHeight];
            for (var ty = 0; ty < mapHeight; ty++)
            {
                for (var tx = 0; tx < mapWidth; tx++)
                {
                    var i = ty * mapWidth + tx;
                    if (visited[i] || !isStructure(tx, ty))
                        continue;

                    FloodFootprint(
                        mapWidth,
                        mapHeight,
                        tx,
                        ty,
                        isStructure,
                        visited,
                        out var minTx,
                        out var minTy,
                        out var maxTx,
                        out var maxTy);

                    SweepRect(
                        alpha,
                        pw,
                        ph,
                        minTx * tileSize,
                        minTy * tileSize,
                        (maxTx + 1) * tileSize,
                        (maxTy + 1) * tileSize,
                        sunDirX,
                        sunDirY,
                        wallHeightPx * lengthScale,
                        tileSize,
                        mapWidth,
                        mapHeight,
                        isStructure);
                }
            }
        }

        // Contact band: 1–2 px on ground south of structure/wall faces.
        StampSouthContact(alpha, pw, ph, mapWidth, mapHeight, tileSize, tileAt, isStructure, isWall);

        // Solid prop contact rings.
        if (solidProps is not null)
        {
            foreach (var (x, y, solid) in solidProps)
            {
                if (!solid)
                    continue;
                StampRing(alpha, pw, ph, (int)MathF.Round(x), (int)MathF.Round(y), radius: 4);
            }
        }

        return alpha;
    }

    public static void FloodFootprint(
        int mapWidth,
        int mapHeight,
        int startX,
        int startY,
        Func<int, int, bool> isStructure,
        bool[] visited,
        out int minTx,
        out int minTy,
        out int maxTx,
        out int maxTy)
    {
        minTx = maxTx = startX;
        minTy = maxTy = startY;
        var stack = new Stack<(int x, int y)>();
        stack.Push((startX, startY));
        visited[startY * mapWidth + startX] = true;

        while (stack.Count > 0)
        {
            var (x, y) = stack.Pop();
            if (x < minTx) minTx = x;
            if (y < minTy) minTy = y;
            if (x > maxTx) maxTx = x;
            if (y > maxTy) maxTy = y;

            Try(x + 1, y);
            Try(x - 1, y);
            Try(x, y + 1);
            Try(x, y - 1);
        }

        void Try(int x, int y)
        {
            if (x < 0 || y < 0 || x >= mapWidth || y >= mapHeight)
                return;
            var i = y * mapWidth + x;
            if (visited[i] || !isStructure(x, y))
                return;
            visited[i] = true;
            stack.Push((x, y));
        }
    }

    public static void SweepRect(
        byte[] alpha,
        int pw,
        int ph,
        int x0,
        int y0,
        int x1,
        int y1,
        float sunDirX,
        float sunDirY,
        float length,
        int tileSize,
        int mapWidth,
        int mapHeight,
        Func<int, int, bool> isStructure)
    {
        length = Math.Max(0f, length);
        var steps = Math.Max(1, (int)MathF.Ceiling(length) + 1);
        for (var y = y0; y < y1; y++)
        {
            for (var x = x0; x < x1; x++)
            {
                for (var s = 0; s <= steps; s++)
                {
                    var t = steps == 0 ? 0f : s / (float)steps * length;
                    var sx = (int)MathF.Round(x + sunDirX * t);
                    var sy = (int)MathF.Round(y + sunDirY * t);
                    if (sx < 0 || sy < 0 || sx >= pw || sy >= ph)
                        continue;

                    var tx = sx / tileSize;
                    var ty = sy / tileSize;
                    if (tx >= 0 && ty >= 0 && tx < mapWidth && ty < mapHeight && isStructure(tx, ty))
                        continue;

                    var i = sy * pw + sx;
                    if (alpha[i] < 230)
                        alpha[i] = 230;
                }
            }
        }
    }

    public static void StampSouthContact(
        byte[] alpha,
        int pw,
        int ph,
        int mapWidth,
        int mapHeight,
        int tileSize,
        Func<int, int, int> tileAt,
        Func<int, int, bool> isStructure,
        Func<int, int, bool> isWall)
    {
        _ = tileAt;
        for (var ty = 0; ty < mapHeight; ty++)
        {
            for (var tx = 0; tx < mapWidth; tx++)
            {
                if (!isStructure(tx, ty) && !isWall(tx, ty))
                    continue;

                // South neighbor ground cell: darken its northern 2 px.
                var sy = ty + 1;
                if (sy >= mapHeight)
                    continue;
                if (isStructure(tx, sy) || isWall(tx, sy))
                    continue;

                var px0 = tx * tileSize;
                var py0 = sy * tileSize;
                for (var row = 0; row < 2; row++)
                {
                    var py = py0 + row;
                    if (py < 0 || py >= ph)
                        continue;
                    for (var col = 0; col < tileSize; col++)
                    {
                        var px = px0 + col;
                        if (px < 0 || px >= pw)
                            continue;
                        var i = py * pw + px;
                        if (alpha[i] < 160)
                            alpha[i] = 160;
                    }
                }
            }
        }
    }

    public static void StampRing(byte[] alpha, int pw, int ph, int cx, int cy, int radius)
    {
        var r2 = radius * radius;
        var inner = Math.Max(1, radius - 2);
        var inner2 = inner * inner;
        for (var y = -radius; y <= radius; y++)
        {
            for (var x = -radius; x <= radius; x++)
            {
                var d2 = x * x + y * y;
                if (d2 > r2 || d2 < inner2)
                    continue;
                var px = cx + x;
                var py = cy + y;
                if (px < 0 || py < 0 || px >= pw || py >= ph)
                    continue;
                var i = py * pw + px;
                if (alpha[i] < 180)
                    alpha[i] = 180;
            }
        }
    }
}
