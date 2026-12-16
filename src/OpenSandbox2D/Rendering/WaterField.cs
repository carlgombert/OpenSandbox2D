namespace OpenSandbox2D.Rendering;

/// <summary>What a water pixel shows, for the animated surface.</summary>
public enum WaterKind : byte
{
    None = 0,
    /// <summary>Earth bank above the waterline (north shores): never animated.</summary>
    Bank = 1,
    /// <summary>Shallow water over the submerged ledge.</summary>
    Ledge = 2,
    /// <summary>Open water over the lake bed.</summary>
    Deep = 3
}

/// <summary>
/// Per-pixel water data for one map, cropped to the bounds of its water: what each pixel
/// is and how far (Chebyshev pixels) it lies from the shore. 1 = the waterline itself.
/// </summary>
public sealed class WaterField
{
    private readonly byte[] _kind;
    private readonly byte[] _dist;

    public WaterField(int x, int y, int width, int height, byte[] kind, byte[] dist)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
        _kind = kind;
        _dist = dist;
    }

    /// <summary>Map pixel of the field's top-left corner.</summary>
    public int X { get; }
    public int Y { get; }
    public int Width { get; }
    public int Height { get; }

    public WaterKind KindAt(int mapX, int mapY)
    {
        var lx = mapX - X;
        var ly = mapY - Y;
        if (lx < 0 || ly < 0 || lx >= Width || ly >= Height)
            return WaterKind.None;
        return (WaterKind)_kind[ly * Width + lx];
    }

    /// <summary>Distance to the shore in pixels (0 for anything but open water).</summary>
    public int DistAt(int mapX, int mapY)
    {
        var lx = mapX - X;
        var ly = mapY - Y;
        if (lx < 0 || ly < 0 || lx >= Width || ly >= Height)
            return 0;
        return _dist[ly * Width + lx];
    }

    public bool Intersects(int x, int y, int w, int h) =>
        x < X + Width && x + w > X && y < Y + Height && y + h > Y;

    public static bool IsSurface(WaterKind k) => k is WaterKind.Ledge or WaterKind.Deep;

    /// <summary>
    /// Chebyshev distance from every surface pixel to the nearest non-surface pixel
    /// (bank or land), capped at 255. Pixels past the map edge count as open water.
    /// </summary>
    public static byte[] ShoreDistance(byte[] kind, int w, int h, bool openLeft, bool openTop, bool openRight,
        bool openBottom)
    {
        var d = new byte[kind.Length];
        for (var i = 0; i < kind.Length; i++)
            d[i] = IsSurface((WaterKind)kind[i]) ? (byte)255 : (byte)0;

        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var i = y * w + x;
            if (d[i] == 0)
                continue;
            var m = (int)d[i];
            m = Min(m, x - 1, y, 1);
            m = Min(m, x - 1, y - 1, 1);
            m = Min(m, x, y - 1, 1);
            m = Min(m, x + 1, y - 1, 1);
            d[i] = (byte)m;
        }

        for (var y = h - 1; y >= 0; y--)
        for (var x = w - 1; x >= 0; x--)
        {
            var i = y * w + x;
            if (d[i] == 0)
                continue;
            var m = (int)d[i];
            m = Min(m, x + 1, y, 1);
            m = Min(m, x + 1, y + 1, 1);
            m = Min(m, x, y + 1, 1);
            m = Min(m, x - 1, y + 1, 1);
            d[i] = (byte)m;
        }

        return d;

        int Min(int cur, int nx, int ny, int step)
        {
            if (nx < 0 || ny < 0 || nx >= w || ny >= h)
            {
                // Inside the crop margin is land; past an open map edge the water goes on.
                var open = (nx < 0 && openLeft) || (ny < 0 && openTop) || (nx >= w && openRight) ||
                           (ny >= h && openBottom);
                return open ? cur : Math.Min(cur, step);
            }

            return Math.Min(cur, d[ny * w + nx] + step);
        }
    }
}
