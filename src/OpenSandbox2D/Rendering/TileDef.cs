using System.Text.Json;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Palette-index pixel tile authored as plain JSON (agent-writable).
/// </summary>
public sealed class TileDef
{
    public string Id { get; }
    public int Size { get; }
    public Color[] Pixels { get; }

    public TileDef(string id, int size, Color[] pixels)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Tile id required.", nameof(id));
        if (size <= 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (pixels.Length != size * size)
            throw new ArgumentException($"Expected {size * size} pixels, got {pixels.Length}.");

        Id = id;
        Size = size;
        Pixels = pixels;
    }

    public static TileDef LoadFromFile(string path)
    {
        var json = File.ReadAllText(path);
        return Parse(json, Path.GetFileName(path));
    }

    public static TileDef Parse(string json, string? sourceName = null)
    {
        var label = sourceName ?? "tile";
        var dto = JsonSerializer.Deserialize<TileDefDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException($"{label}: deserialized to null.");

        if (string.IsNullOrWhiteSpace(dto.Id))
            throw new InvalidDataException($"{label}: id required.");
        if (dto.Size <= 0)
            throw new InvalidDataException($"{label}: size must be > 0.");
        if (dto.Chars is null || dto.Chars.Count == 0)
            throw new InvalidDataException($"{label}: chars map required.");
        if (dto.Pixels is null || dto.Pixels.Count != dto.Size)
            throw new InvalidDataException($"{label}: pixels must have exactly {dto.Size} rows.");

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

        var pixels = new Color[dto.Size * dto.Size];
        for (var y = 0; y < dto.Size; y++)
        {
            var row = dto.Pixels[y];
            if (row is null || row.Length != dto.Size)
                throw new InvalidDataException($"{label}: row {y} must be length {dto.Size}.");

            for (var x = 0; x < dto.Size; x++)
            {
                var ch = row[x];
                if (!charMap.TryGetValue(ch, out var color))
                    throw new InvalidDataException($"{label}: unknown char '{ch}' at {x},{y}.");
                pixels[y * dto.Size + x] = color ?? Color.Transparent;
            }
        }

        return new TileDef(dto.Id.Trim(), dto.Size, pixels);
    }

    private sealed class TileDefDto
    {
        public string Id { get; set; } = "";
        public int Size { get; set; } = 16;
        public Dictionary<string, string?>? Chars { get; set; }
        public List<string>? Pixels { get; set; }
    }
}
