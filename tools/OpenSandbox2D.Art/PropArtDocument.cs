using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace OpenSandbox2D.Art;

/// <summary>Editable prop JSON (pixels + anchors + solid hitbox).</summary>
public sealed class PropArtDocument
{
    public string Id { get; set; } = "";
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int AnchorX { get; set; }
    public int AnchorY { get; set; }
    public CharGrid Grid { get; private set; } = new(16, 16);
    public HitboxRect Hitbox { get; set; }
    public string? SourcePath { get; set; }

    /// <summary>Opaque extras (shadow, lights, emissive…) preserved on save.</summary>
    private JsonObject? _extras;

    public static PropArtDocument Create(string id, int width, int height, string fillPalette = "bark")
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        var grid = new CharGrid(width, height);
        grid.Chars['a'] = fillPalette.Trim().ToLowerInvariant();
        var ax = width / 2;
        var ay = height;
        return new PropArtDocument
        {
            Id = id,
            Width = width,
            Height = height,
            AnchorX = ax,
            AnchorY = ay,
            Grid = grid,
            Hitbox = HitboxRect.DefaultFor(width, height, ax, ay)
        };
    }

    public static PropArtDocument Load(string path)
    {
        var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject
                   ?? throw new InvalidDataException($"prop null: {path}");

        var id = root["id"]?.GetValue<string>()?.Trim()
                 ?? throw new InvalidDataException($"prop id required: {path}");
        var width = root["width"]?.GetValue<int>() ?? 0;
        var height = root["height"]?.GetValue<int>() ?? 0;
        if (width <= 0 || height <= 0)
            throw new InvalidDataException($"prop size invalid: {path}");

        var charsDto = root["chars"]?.Deserialize<Dictionary<string, string?>>()
                       ?? throw new InvalidDataException($"prop chars required: {path}");
        var pixels = root["pixels"]?.Deserialize<List<string>>()
                     ?? throw new InvalidDataException($"prop pixels required: {path}");

        var grid = new CharGrid(width, height);
        grid.Chars.Clear();
        foreach (var (ch, name) in CharGrid.CharsFromDto(charsDto))
            grid.Chars[ch] = name;
        grid.LoadPixels(pixels);
        grid.NormalizeTransparentDot();

        var ax = root["anchorX"]?.GetValue<int>() ?? width / 2;
        var ay = root["anchorY"]?.GetValue<int>() ?? height;
        HitboxRect hitbox;
        if (root["hitbox"] is JsonObject hb)
        {
            hitbox = new HitboxRect(
                hb["x"]?.GetValue<int>() ?? 0,
                hb["y"]?.GetValue<int>() ?? 0,
                Math.Max(1, hb["w"]?.GetValue<int>() ?? 1),
                Math.Max(1, hb["h"]?.GetValue<int>() ?? 1));
        }
        else
        {
            hitbox = HitboxRect.DefaultFor(width, height, ax, ay);
        }

        var extras = new JsonObject();
        foreach (var (key, value) in root)
        {
            if (key is "id" or "width" or "height" or "anchorX" or "anchorY"
                or "chars" or "pixels" or "hitbox")
                continue;
            extras[key] = value?.DeepClone();
        }

        return new PropArtDocument
        {
            Id = id,
            Width = width,
            Height = height,
            AnchorX = ax,
            AnchorY = ay,
            Grid = grid,
            Hitbox = hitbox,
            SourcePath = path,
            _extras = extras
        };
    }

    public void Save(string path)
    {
        var root = new JsonObject
        {
            ["id"] = Id,
            ["width"] = Width,
            ["height"] = Height,
            ["anchorX"] = AnchorX,
            ["anchorY"] = AnchorY,
            ["hitbox"] = new JsonObject
            {
                ["x"] = Hitbox.X,
                ["y"] = Hitbox.Y,
                ["w"] = Hitbox.W,
                ["h"] = Hitbox.H
            }
        };

        if (_extras is not null)
        {
            foreach (var (key, value) in _extras)
                root[key] = value?.DeepClone();
        }

        root["chars"] = JsonSerializer.SerializeToNode(CharGrid.CharsToDto(Grid.Chars));
        root["pixels"] = JsonSerializer.SerializeToNode(Grid.ToPixelRows());

        File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true
        }) + Environment.NewLine);
        SourcePath = path;
    }
}

public readonly record struct HitboxRect(int X, int Y, int W, int H)
{
    public static HitboxRect DefaultFor(int width, int height, int anchorX, int anchorY)
    {
        var w = Math.Clamp((int)MathF.Round(width * 0.45f), 4, Math.Max(4, width));
        var h = Math.Clamp(Math.Max(3, height / 6), 3, Math.Min(8, Math.Max(3, height)));
        var x = anchorX - w / 2;
        var y = anchorY - h;
        x = Math.Clamp(x, 0, Math.Max(0, width - w));
        y = Math.Clamp(y, 0, Math.Max(0, height - h));
        return new HitboxRect(x, y, w, h);
    }

    public HitboxRect ClampTo(int width, int height)
    {
        var w = Math.Clamp(W, 1, Math.Max(1, width));
        var h = Math.Clamp(H, 1, Math.Max(1, height));
        var x = Math.Clamp(X, 0, Math.Max(0, width - w));
        var y = Math.Clamp(Y, 0, Math.Max(0, height - h));
        return new HitboxRect(x, y, w, h);
    }
}
