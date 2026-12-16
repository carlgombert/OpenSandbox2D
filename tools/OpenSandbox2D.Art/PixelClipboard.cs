namespace OpenSandbox2D.Art;

/// <summary>Copied pixel block that can paste across tiles/characters/portraits.</summary>
public sealed class PixelClipboard
{
    public PixelClipboard(int width, int height, char[] cells, Dictionary<char, string> palette)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (cells.Length != width * height)
            throw new ArgumentException("Cell buffer size mismatch.", nameof(cells));

        Width = width;
        Height = height;
        Cells = (char[])cells.Clone();
        Palette = new Dictionary<char, string>(palette);
    }

    public int Width { get; }
    public int Height { get; }
    public char[] Cells { get; }
    public IReadOnlyDictionary<char, string> Palette { get; }
    public int PixelCount => Width * Height;
}

/// <summary>Inclusive pixel selection rectangle on a char grid.</summary>
public readonly record struct PixelSelection(int X, int Y, int W, int H)
{
    public static PixelSelection FromCorners(int x0, int y0, int x1, int y1)
    {
        var left = Math.Min(x0, x1);
        var top = Math.Min(y0, y1);
        var w = Math.Abs(x1 - x0) + 1;
        var h = Math.Abs(y1 - y0) + 1;
        return new PixelSelection(left, top, w, h);
    }

    public PixelSelection ClampTo(int width, int height)
    {
        var x = Math.Clamp(X, 0, Math.Max(0, width - 1));
        var y = Math.Clamp(Y, 0, Math.Max(0, height - 1));
        var w = Math.Clamp(W, 1, Math.Max(1, width - x));
        var h = Math.Clamp(H, 1, Math.Max(1, height - y));
        return new PixelSelection(x, y, w, h);
    }
}
