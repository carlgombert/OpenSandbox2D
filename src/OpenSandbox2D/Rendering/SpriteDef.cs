using System.Text.Json;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Palette-index pixel art of any width×height (bodies, portraits).
/// JSON may use <c>size</c> for squares, or <c>width</c>+<c>height</c> for rectangles.
/// </summary>
public sealed class SpriteDef
{
    public string Id { get; }
    public int Width { get; }
    public int Height { get; }
    public Color[] Pixels { get; }

    public SpriteDef(string id, int width, int height, Color[] pixels)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Sprite id required.", nameof(id));
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));
        if (pixels.Length != width * height)
            throw new ArgumentException($"Expected {width * height} pixels, got {pixels.Length}.");

        Id = id;
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public static SpriteDef LoadFromFile(string path)
    {
        var json = File.ReadAllText(path);
        return Parse(json, Path.GetFileName(path));
    }

    public static SpriteDef Parse(string json, string? sourceName = null)
    {
        var label = sourceName ?? "sprite";
        var dto = JsonSerializer.Deserialize<SpriteDefDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException($"{label}: deserialized to null.");

        if (string.IsNullOrWhiteSpace(dto.Id))
            throw new InvalidDataException($"{label}: id required.");

        int width;
        int height;
        if (dto.Size > 0)
        {
            width = dto.Size;
            height = dto.Size;
        }
        else if (dto.Width > 0 && dto.Height > 0)
        {
            width = dto.Width;
            height = dto.Height;
        }
        else
            throw new InvalidDataException($"{label}: size or width+height required.");

        if (dto.Chars is null || dto.Chars.Count == 0)
            throw new InvalidDataException($"{label}: chars map required.");
        if (dto.Pixels is null || dto.Pixels.Count != height)
            throw new InvalidDataException($"{label}: pixels must have exactly {height} rows.");

        var charMap = new Dictionary<char, Color?>();
        foreach (var (key, paletteName) in dto.Chars)
        {
            if (string.IsNullOrEmpty(key) || key.Length != 1)
                throw new InvalidDataException($"{label}: char keys must be a single character.");
            if (string.IsNullOrWhiteSpace(paletteName))
                charMap[key[0]] = null;
            else
                charMap[key[0]] = Palette.Named(paletteName.Trim());
        }

        var pixels = new Color[width * height];
        for (var y = 0; y < height; y++)
        {
            var row = dto.Pixels[y];
            if (row is null || row.Length != width)
                throw new InvalidDataException($"{label}: row {y} must be length {width}.");

            for (var x = 0; x < width; x++)
            {
                var ch = row[x];
                if (!charMap.TryGetValue(ch, out var color))
                    throw new InvalidDataException($"{label}: unknown char '{ch}' at {x},{y}.");
                pixels[y * width + x] = color ?? Color.Transparent;
            }
        }

        return new SpriteDef(dto.Id.Trim(), width, height, pixels);
    }

    /// <summary>Resolve dialogue portrait id: stem_expression → stem_neutral → null.</summary>
    public static string? ResolvePortraitId(
        string? portraitStem,
        string? expression,
        Func<string, bool> exists)
    {
        if (string.IsNullOrWhiteSpace(portraitStem))
            return null;

        var stem = portraitStem.Trim();
        var expr = string.IsNullOrWhiteSpace(expression) ? "neutral" : expression.Trim();
        var primary = $"{stem}_{expr}";
        if (exists(primary))
            return primary;

        var fallback = $"{stem}_neutral";
        if (!string.Equals(primary, fallback, StringComparison.OrdinalIgnoreCase) && exists(fallback))
            return fallback;

        return null;
    }

    private sealed class SpriteDefDto
    {
        public string Id { get; set; } = "";
        public int Size { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public Dictionary<string, string?>? Chars { get; set; }
        public List<string>? Pixels { get; set; }
    }
}
