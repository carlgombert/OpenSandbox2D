namespace OpenSandbox2D.Rendering;

/// <summary>
/// Casts a one-color alpha silhouette from opaque sprite pixels.
/// Rows above the feet anchor shift with sunDir and compress vertically by flatten.
/// </summary>
public static class SilhouetteShadow
{
    public readonly struct Result
    {
        public int Width { get; init; }
        public int Height { get; init; }
        public int OriginX { get; init; }
        public int OriginY { get; init; }
        public byte[] Alpha { get; init; }
    }

    /// <param name="opaque">Row-major; true = casts shadow.</param>
    /// <param name="anchorX">Feet X in source sprite space.</param>
    /// <param name="anchorY">Feet Y in source sprite space (usually height).</param>
    public static Result Bake(
        int width,
        int height,
        bool[] opaque,
        int anchorX,
        int anchorY,
        float sunDirX,
        float sunDirY,
        float flatten)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (opaque.Length != width * height)
            throw new ArgumentException("opaque length mismatch.");

        flatten = Math.Clamp(flatten, 0.05f, 1f);

        // First pass: compute shadow positions and bounds.
        var points = new List<(int x, int y)>();
        var minX = int.MaxValue;
        var minY = int.MaxValue;
        var maxX = int.MinValue;
        var maxY = int.MinValue;

        for (var y = 0; y < height; y++)
        {
            var heightAbove = anchorY - y;
            if (heightAbove < 0)
                heightAbove = 0;

            for (var x = 0; x < width; x++)
            {
                if (!opaque[y * width + x])
                    continue;

                var sx = (int)MathF.Round(x + heightAbove * sunDirX);
                var sy = (int)MathF.Round(anchorY + (y - anchorY) * flatten + heightAbove * sunDirY);
                points.Add((sx, sy));
                if (sx < minX) minX = sx;
                if (sy < minY) minY = sy;
                if (sx > maxX) maxX = sx;
                if (sy > maxY) maxY = sy;
            }
        }

        if (points.Count == 0)
        {
            return new Result
            {
                Width = 1,
                Height = 1,
                OriginX = 0,
                OriginY = 0,
                Alpha = new byte[] { 0 }
            };
        }

        var outW = maxX - minX + 1;
        var outH = maxY - minY + 1;
        var alpha = new byte[outW * outH];
        foreach (var (sx, sy) in points)
        {
            var lx = sx - minX;
            var ly = sy - minY;
            alpha[ly * outW + lx] = 255;
        }

        return new Result
        {
            Width = outW,
            Height = outH,
            OriginX = minX,
            OriginY = minY,
            Alpha = alpha
        };
    }

    public static bool[] OpaqueFromRgba(int width, int height, Func<int, int, bool> isOpaque)
    {
        var opaque = new bool[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
                opaque[y * width + x] = isOpaque(x, y);
        }

        return opaque;
    }
}
