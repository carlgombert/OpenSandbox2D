using System.Text.Json;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// 4-direction body sheet: dirs × frames packed left-to-right, top-to-bottom.
/// Row order: south, east, west, north. Columns: see <see cref="BodyFrames"/> (walk, run, idle and pose frames).
/// </summary>
public sealed class CharacterDef
{
    public static readonly string[] DefaultDirOrder = { "south", "east", "west", "north" };

    public string Id { get; }
    public int FrameWidth { get; }
    public int FrameHeight { get; }
    public int FrameCount { get; }
    public IReadOnlyList<string> DirOrder { get; }
    public Color[] Pixels { get; }
    public int SheetWidth { get; }
    public int SheetHeight { get; }

    public CharacterDef(
        string id,
        int frameWidth,
        int frameHeight,
        int frameCount,
        IReadOnlyList<string> dirOrder,
        Color[] pixels)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Character id required.", nameof(id));
        if (frameWidth <= 0 || frameHeight <= 0 || frameCount <= 0)
            throw new ArgumentOutOfRangeException("Frame size/count must be > 0.");
        if (dirOrder.Count == 0)
            throw new ArgumentException("At least one direction required.", nameof(dirOrder));

        Id = id;
        FrameWidth = frameWidth;
        FrameHeight = frameHeight;
        FrameCount = frameCount;
        DirOrder = dirOrder;
        SheetWidth = frameWidth * frameCount;
        SheetHeight = frameHeight * dirOrder.Count;
        if (pixels.Length != SheetWidth * SheetHeight)
            throw new ArgumentException($"Expected {SheetWidth * SheetHeight} pixels, got {pixels.Length}.");
        Pixels = pixels;
    }

    public int DirRow(Facing facing)
    {
        var name = facing switch
        {
            Facing.South => "south",
            Facing.East => "east",
            Facing.West => "west",
            Facing.North => "north",
            _ => "south"
        };
        for (var i = 0; i < DirOrder.Count; i++)
        {
            if (string.Equals(DirOrder[i], name, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return 0;
    }

    public Rectangle SourceRect(Facing facing, int frame)
    {
        frame = BodyFrames.Resolve(frame, FrameCount);
        var row = DirRow(facing);
        return new Rectangle(frame * FrameWidth, row * FrameHeight, FrameWidth, FrameHeight);
    }

    public static CharacterDef LoadFromFile(string path)
    {
        var json = File.ReadAllText(path);
        return Parse(json, Path.GetFileName(path));
    }

    public static CharacterDef Parse(string json, string? sourceName = null)
    {
        var label = sourceName ?? "character";
        var dto = JsonSerializer.Deserialize<CharacterDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException($"{label}: deserialized to null.");

        if (string.IsNullOrWhiteSpace(dto.Id))
            throw new InvalidDataException($"{label}: id required.");
        if (dto.FrameWidth <= 0 || dto.FrameHeight <= 0)
            throw new InvalidDataException($"{label}: frameWidth and frameHeight required.");
        var frameCount = dto.FrameCount > 0 ? dto.FrameCount : WalkAnim.FrameCount;
        var dirs = dto.Dirs is { Count: > 0 }
            ? dto.Dirs.Select(d => d.Trim().ToLowerInvariant()).ToList()
            : DefaultDirOrder.ToList();

        if (dto.Chars is null || dto.Chars.Count == 0)
            throw new InvalidDataException($"{label}: chars map required.");

        var sheetW = dto.FrameWidth * frameCount;
        var sheetH = dto.FrameHeight * dirs.Count;
        if (dto.Pixels is null || dto.Pixels.Count != sheetH)
            throw new InvalidDataException($"{label}: pixels must have exactly {sheetH} rows.");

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

        var pixels = new Color[sheetW * sheetH];
        for (var y = 0; y < sheetH; y++)
        {
            var row = dto.Pixels[y];
            if (row is null || row.Length != sheetW)
                throw new InvalidDataException($"{label}: row {y} must be length {sheetW}.");

            for (var x = 0; x < sheetW; x++)
            {
                var ch = row[x];
                if (!charMap.TryGetValue(ch, out var color))
                    throw new InvalidDataException($"{label}: unknown char '{ch}' at {x},{y}.");
                pixels[y * sheetW + x] = color ?? Color.Transparent;
            }
        }

        return new CharacterDef(dto.Id.Trim(), dto.FrameWidth, dto.FrameHeight, frameCount, dirs, pixels);
    }

    private sealed class CharacterDto
    {
        public string Id { get; set; } = "";
        public int FrameWidth { get; set; }
        public int FrameHeight { get; set; }
        public int FrameCount { get; set; }
        public List<string>? Dirs { get; set; }
        public Dictionary<string, string?>? Chars { get; set; }
        public List<string>? Pixels { get; set; }
    }
}
