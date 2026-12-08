using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FreeTown.Art;

/// <summary>Editable palette-index character grid (the live Free Town art format).</summary>
public sealed class CharGrid
{
    private readonly char[] _cells;

    public CharGrid(int width, int height, char fill = '.')
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
        Height = height;
        _cells = new char[width * height];
        Array.Fill(_cells, fill);
    }

    public int Width { get; }
    public int Height { get; }

    public Dictionary<char, string> Chars { get; } = new() { ['.'] = "" };

    public char this[int x, int y]
    {
        get => _cells[y * Width + x];
        set => _cells[y * Width + x] = value;
    }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public void SetPixel(int x, int y, char ch)
    {
        if (!InBounds(x, y))
            return;
        this[x, y] = ch;
    }

    public void FloodFill(int x, int y, char ch)
    {
        if (!InBounds(x, y))
            return;
        var target = this[x, y];
        if (target == ch)
            return;
        var stack = new Stack<(int X, int Y)>();
        stack.Push((x, y));
        while (stack.Count > 0)
        {
            var (cx, cy) = stack.Pop();
            if (!InBounds(cx, cy) || this[cx, cy] != target)
                continue;
            this[cx, cy] = ch;
            stack.Push((cx + 1, cy));
            stack.Push((cx - 1, cy));
            stack.Push((cx, cy + 1));
            stack.Push((cx, cy - 1));
        }
    }

    public CharGrid Clone()
    {
        var copy = new CharGrid(Width, Height);
        Array.Copy(_cells, copy._cells, _cells.Length);
        copy.Chars.Clear();
        foreach (var (k, v) in Chars)
            copy.Chars[k] = v;
        return copy;
    }

    public void CopyFrom(CharGrid other)
    {
        if (other.Width != Width || other.Height != Height)
            throw new ArgumentException("Size mismatch.");
        Array.Copy(other._cells, _cells, _cells.Length);
        Chars.Clear();
        foreach (var (k, v) in other.Chars)
            Chars[k] = v;
    }

    public List<string> ToPixelRows()
    {
        var rows = new List<string>(Height);
        for (var y = 0; y < Height; y++)
        {
            var sb = new StringBuilder(Width);
            for (var x = 0; x < Width; x++)
                sb.Append(this[x, y]);
            rows.Add(sb.ToString());
        }

        return rows;
    }

    public void LoadPixels(IReadOnlyList<string> rows)
    {
        if (rows.Count != Height)
            throw new InvalidDataException($"Expected {Height} rows, got {rows.Count}.");
        for (var y = 0; y < Height; y++)
        {
            var row = rows[y];
            if (row.Length != Width)
                throw new InvalidDataException($"Row {y} length {row.Length} != {Width}.");
            for (var x = 0; x < Width; x++)
                this[x, y] = row[x];
        }
    }

    public Rgba[] Bake(PaletteTable palette)
    {
        var colors = new Rgba[Width * Height];
        for (var i = 0; i < _cells.Length; i++)
        {
            var ch = _cells[i];
            if (!Chars.TryGetValue(ch, out var name) || string.IsNullOrWhiteSpace(name))
                colors[i] = Rgba.Transparent;
            else
                colors[i] = palette.Named(name);
        }

        return colors;
    }

    public static Dictionary<string, string?> CharsToDto(Dictionary<char, string> chars)
    {
        var dto = new Dictionary<string, string?>();
        foreach (var (ch, name) in chars.OrderBy(kv => kv.Key))
            dto[ch.ToString()] = name;
        return dto;
    }

    public static Dictionary<char, string> CharsFromDto(Dictionary<string, string?>? dto)
    {
        var map = new Dictionary<char, string>();
        if (dto is null)
            return map;
        foreach (var (key, value) in dto)
        {
            if (key.Length != 1)
                throw new InvalidDataException($"Char key must be length 1, got '{key}'.");
            map[key[0]] = value ?? "";
        }

        return map;
    }

    public static readonly JsonSerializerOptions JsonWrite = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}
