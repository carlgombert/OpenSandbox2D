using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSandbox2D.Art;

/// <summary>Editable palette-index character grid (the live OpenSandbox2D art format).</summary>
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

    /// <summary>Filled disc brush centered on (cx,cy). Radius 1 = single pixel.</summary>
    public void StampBrush(int cx, int cy, int radius, char ch)
    {
        var r = Math.Max(1, radius);
        if (r == 1)
        {
            SetPixel(cx, cy, ch);
            return;
        }

        var r2 = (r - 0.5f) * (r - 0.5f);
        for (var dy = 1 - r; dy <= r - 1; dy++)
        for (var dx = 1 - r; dx <= r - 1; dx++)
        {
            if (dx * dx + dy * dy > r2)
                continue;
            SetPixel(cx + dx, cy + dy, ch);
        }
    }

    public void DrawLine(int x0, int y0, int x1, int y1, int radius, char ch)
    {
        foreach (var (x, y) in Bresenham(x0, y0, x1, y1))
            StampBrush(x, y, radius, ch);
    }

    public PixelClipboard ExtractClipboard(int x, int y, int w, int h)
    {
        var left = Math.Clamp(x, 0, Width - 1);
        var top = Math.Clamp(y, 0, Height - 1);
        var width = Math.Clamp(w, 1, Width - left);
        var height = Math.Clamp(h, 1, Height - top);
        var cells = new char[width * height];
        var used = new HashSet<char>();
        for (var py = 0; py < height; py++)
        for (var px = 0; px < width; px++)
        {
            var ch = this[left + px, top + py];
            cells[py * width + px] = ch;
            used.Add(ch);
        }

        var map = new Dictionary<char, string>();
        foreach (var ch in used)
            map[ch] = Chars.TryGetValue(ch, out var name) ? name : "";
        return new PixelClipboard(width, height, cells, map);
    }

    public void PasteClipboard(PixelClipboard clip, int destX, int destY)
    {
        // Dest may have been saved with '.' bound to a fill color — fix before paste/erase.
        NormalizeTransparentDot();

        var remap = new Dictionary<char, char>();
        foreach (var (srcCh, paletteName) in clip.Palette)
            remap[srcCh] = ResolvePasteChar(srcCh, paletteName);

        for (var py = 0; py < clip.Height; py++)
        for (var px = 0; px < clip.Width; px++)
        {
            var dx = destX + px;
            var dy = destY + py;
            if (!InBounds(dx, dy))
                continue;
            var src = clip.Cells[py * clip.Width + px];
            // Transparent source pixels stay transparent (do not stamp fill).
            if (string.IsNullOrEmpty(
                    clip.Palette.TryGetValue(src, out var srcName) ? srcName : ""))
            {
                this[dx, dy] = '.';
                continue;
            }

            this[dx, dy] = remap[src];
        }

        NormalizeTransparentDot();
    }

    /// <summary>
    /// '.' is reserved for transparent. If a color was wrongly bound to it (paste bug /
    /// dense import), move that color onto a free key and rewrite cells so eraser works.
    /// </summary>
    public void NormalizeTransparentDot()
    {
        if (!Chars.TryGetValue('.', out var bound) || string.IsNullOrWhiteSpace(bound))
        {
            Chars['.'] = "";
            return;
        }

        var color = bound.Trim().ToLowerInvariant();
        var replacement = EnsureCharForPalette(color);
        for (var i = 0; i < _cells.Length; i++)
        {
            if (_cells[i] == '.')
                _cells[i] = replacement;
        }

        Chars['.'] = "";
    }

    private char ResolvePasteChar(char srcCh, string paletteName)
    {
        // '.' is reserved for transparent; never bind a color to it.
        if (string.IsNullOrEmpty(paletteName))
            return '.';

        if (srcCh != '.' &&
            Chars.TryGetValue(srcCh, out var existing) &&
            string.Equals(existing, paletteName, StringComparison.Ordinal))
            return srcCh;

        // Prefer original key if unused or transparent placeholder (never '.').
        if (srcCh != '.' &&
            (!Chars.ContainsKey(srcCh) || string.IsNullOrEmpty(Chars[srcCh])))
        {
            Chars[srcCh] = paletteName;
            return srcCh;
        }

        foreach (var ch in AllCandidateChars())
        {
            if (ch == '.')
                continue;
            if (Chars.TryGetValue(ch, out var name) &&
                string.Equals(name, paletteName, StringComparison.Ordinal))
                return ch;
        }

        foreach (var ch in AllCandidateChars())
        {
            if (ch == '.')
                continue;
            if (Chars.ContainsKey(ch) && !string.IsNullOrEmpty(Chars[ch]))
                continue;
            Chars[ch] = paletteName;
            return ch;
        }

        // Last resort: overwrite a non-dot key.
        if (srcCh == '.')
            throw new InvalidOperationException($"No free char keys left for palette '{paletteName}'.");
        Chars[srcCh] = paletteName;
        return srcCh;
    }

    /// <summary>
    /// Single-char keys safe in JSON art files. Large enough for a full 256-color import.
    /// Skips space, quote, and backslash.
    /// </summary>
    public static IEnumerable<char> AllCandidateChars()
    {
        yield return '.';
        for (var c = 'a'; c <= 'z'; c++) yield return c;
        for (var c = 'A'; c <= 'Z'; c++) yield return c;
        for (var c = '0'; c <= '9'; c++) yield return c;
        foreach (var c in "!#$%&'*+,-/:;<=>?@^_`{|}~()[]")
            yield return c;
        // Latin-1 printable (skip NBSP / soft hyphen / controls)
        for (var c = 0x00A1; c <= 0x00FF; c++)
        {
            if (c is 0x00AD)
                continue;
            yield return (char)c;
        }
        // Greek + Coptic block (common letters)
        for (var c = 0x0391; c <= 0x03C9; c++)
            yield return (char)c;
        // Cyrillic (enough headroom for dense imports)
        for (var c = 0x0410; c <= 0x044F; c++)
            yield return (char)c;
    }

    public static IEnumerable<(int X, int Y)> Bresenham(int x0, int y0, int x1, int y1)
    {
        var dx = Math.Abs(x1 - x0);
        var dy = Math.Abs(y1 - y0);
        var sx = x0 < x1 ? 1 : -1;
        var sy = y0 < y1 ? 1 : -1;
        var err = dx - dy;
        var x = x0;
        var y = y0;
        while (true)
        {
            yield return (x, y);
            if (x == x1 && y == y1)
                yield break;
            var e2 = 2 * err;
            if (e2 > -dy)
            {
                err -= dy;
                x += sx;
            }

            if (e2 < dx)
            {
                err += dx;
                y += sy;
            }
        }
    }

    /// <summary>Returns an existing char mapped to <paramref name="paletteName"/>, or allocates a new one.</summary>
    public char EnsureCharForPalette(string paletteName)
    {
        var name = paletteName.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(name))
            return '.';

        foreach (var (ch, mapped) in Chars)
        {
            if (ch == '.')
                continue;
            if (string.Equals(mapped, name, StringComparison.OrdinalIgnoreCase))
                return ch;
        }

        foreach (var ch in AllCandidateChars())
        {
            if (ch == '.')
                continue;
            if (Chars.TryGetValue(ch, out var existing) && !string.IsNullOrEmpty(existing))
                continue;
            Chars[ch] = name;
            return ch;
        }

        throw new InvalidOperationException($"No free char keys left for palette '{name}'.");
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

    /// <summary>Flip a region (or the whole grid) left↔right.</summary>
    public void FlipHorizontal(int x = 0, int y = 0, int? w = null, int? h = null)
    {
        NormalizeRegion(ref x, ref y, ref w, ref h, out var width, out var height);
        for (var py = 0; py < height; py++)
        for (var px = 0; px < width / 2; px++)
        {
            var ax = x + px;
            var bx = x + width - 1 - px;
            var ay = y + py;
            (this[ax, ay], this[bx, ay]) = (this[bx, ay], this[ax, ay]);
        }
    }

    /// <summary>Flip a region (or the whole grid) top↔bottom.</summary>
    public void FlipVertical(int x = 0, int y = 0, int? w = null, int? h = null)
    {
        NormalizeRegion(ref x, ref y, ref w, ref h, out var width, out var height);
        for (var px = 0; px < width; px++)
        for (var py = 0; py < height / 2; py++)
        {
            var ay = y + py;
            var by = y + height - 1 - py;
            var ax = x + px;
            (this[ax, ay], this[ax, by]) = (this[ax, by], this[ax, ay]);
        }
    }

    /// <summary>Rotate a square region 90° clockwise. Returns false if the region is not square.</summary>
    public bool RotateClockwise(int x = 0, int y = 0, int? w = null, int? h = null)
    {
        NormalizeRegion(ref x, ref y, ref w, ref h, out var width, out var height);
        if (width != height)
            return false;

        var n = width;
        var tmp = new char[n * n];
        for (var py = 0; py < n; py++)
        for (var px = 0; px < n; px++)
            tmp[py * n + px] = this[x + px, y + py];

        for (var py = 0; py < n; py++)
        for (var px = 0; px < n; px++)
            this[x + px, y + py] = tmp[(n - 1 - px) * n + py];
        return true;
    }

    /// <summary>Rotate a square region 90° counter-clockwise. Returns false if the region is not square.</summary>
    public bool RotateCounterClockwise(int x = 0, int y = 0, int? w = null, int? h = null)
    {
        NormalizeRegion(ref x, ref y, ref w, ref h, out var width, out var height);
        if (width != height)
            return false;

        var n = width;
        var tmp = new char[n * n];
        for (var py = 0; py < n; py++)
        for (var px = 0; px < n; px++)
            tmp[py * n + px] = this[x + px, y + py];

        for (var py = 0; py < n; py++)
        for (var px = 0; px < n; px++)
            this[x + px, y + py] = tmp[px * n + (n - 1 - py)];
        return true;
    }

    private void NormalizeRegion(
        ref int x,
        ref int y,
        ref int? w,
        ref int? h,
        out int width,
        out int height)
    {
        x = Math.Clamp(x, 0, Math.Max(0, Width - 1));
        y = Math.Clamp(y, 0, Math.Max(0, Height - 1));
        width = w ?? (Width - x);
        height = h ?? (Height - y);
        width = Math.Clamp(width, 1, Width - x);
        height = Math.Clamp(height, 1, Height - y);
        w = width;
        h = height;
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
