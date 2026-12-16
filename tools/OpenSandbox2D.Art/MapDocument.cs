using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSandbox2D.Art;

public sealed class MapDocument
{
    public string Id { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public int TileSize { get; set; } = 16;
    public int[] Tiles { get; set; } = Array.Empty<int>();
    public int[] Collision { get; set; } = Array.Empty<int>();
    public int SpawnX { get; set; }
    public int SpawnY { get; set; }
    public List<MapDoor> Doors { get; set; } = new();
    public List<MapObjectPlacement> Objects { get; set; } = new();
    public List<MapFacadeDecor> FacadeDecor { get; set; } = new();
    /// <summary>Opaque round-trip so Save does not strip authored map extras.</summary>
    public JsonElement? Lighting { get; set; }
    public JsonElement? Lights { get; set; }
    public string? SourcePath { get; set; }

    public int GetTile(int x, int y) => Tiles[y * Width + x];

    public void SetTile(int x, int y, int id)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            return;
        Tiles[y * Width + x] = id;
    }

    public bool GetSolid(int x, int y) => Collision[y * Width + x] != 0;

    public void SetSolid(int x, int y, bool solid)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            return;
        Collision[y * Width + x] = solid ? 1 : 0;
    }

    public static MapDocument Create(string id, int width, int height, int fillTileId = 1, bool fillSolid = false, int tileSize = 16)
    {
        AssetId.EnsureValid(id, "map id");
        if (width < 4 || height < 4 || width > 256 || height > 256)
            throw new ArgumentOutOfRangeException(nameof(width), "Map size must be 4–256.");
        var cells = width * height;
        var tiles = new int[cells];
        var collision = new int[cells];
        Array.Fill(tiles, fillTileId);
        if (fillSolid)
            Array.Fill(collision, 1);
        return new MapDocument
        {
            Id = id,
            Width = width,
            Height = height,
            TileSize = tileSize > 0 ? tileSize : 16,
            Tiles = tiles,
            Collision = collision,
            SpawnX = Math.Clamp(width / 2, 0, width - 1),
            SpawnY = Math.Clamp(height / 2, 0, height - 1)
        };
    }

    /// <summary>Resize in place, preserving overlapping tiles/collision/spawn/doors/decor; props outside are dropped.</summary>
    public void Resize(int newWidth, int newHeight, int fillTileId = 1, bool fillSolid = false)
    {
        if (newWidth < 4 || newHeight < 4 || newWidth > 256 || newHeight > 256)
            throw new ArgumentOutOfRangeException(nameof(newWidth), "Map size must be 4–256.");

        var newTiles = new int[newWidth * newHeight];
        var newCollision = new int[newWidth * newHeight];
        Array.Fill(newTiles, fillTileId);
        if (fillSolid)
            Array.Fill(newCollision, 1);

        var copyW = Math.Min(Width, newWidth);
        var copyH = Math.Min(Height, newHeight);
        for (var y = 0; y < copyH; y++)
        for (var x = 0; x < copyW; x++)
        {
            newTiles[y * newWidth + x] = GetTile(x, y);
            newCollision[y * newWidth + x] = Collision[y * Width + x];
        }

        Width = newWidth;
        Height = newHeight;
        Tiles = newTiles;
        Collision = newCollision;
        SpawnX = Math.Clamp(SpawnX, 0, newWidth - 1);
        SpawnY = Math.Clamp(SpawnY, 0, newHeight - 1);
        Doors.RemoveAll(d => d.X < 0 || d.Y < 0 || d.X >= newWidth || d.Y >= newHeight);
        FacadeDecor.RemoveAll(d => d.X < 0 || d.Y < 0 || d.X >= newWidth || d.Y >= newHeight);

        var maxX = newWidth * TileSize;
        var maxY = newHeight * TileSize;
        Objects.RemoveAll(o => o.X < 0 || o.Y < 0 || o.X > maxX || o.Y > maxY);
    }

    public void MoveTileBlock(int srcX, int srcY, int w, int h, int destX, int destY, int vacateTileId, bool vacateSolid)
    {
        if (w <= 0 || h <= 0)
            return;

        var tiles = new int[w * h];
        var solids = new int[w * h];
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var sx = srcX + x;
            var sy = srcY + y;
            if (sx < 0 || sy < 0 || sx >= Width || sy >= Height)
            {
                tiles[y * w + x] = vacateTileId;
                solids[y * w + x] = vacateSolid ? 1 : 0;
                continue;
            }

            tiles[y * w + x] = GetTile(sx, sy);
            solids[y * w + x] = Collision[sy * Width + sx];
        }

        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var sx = srcX + x;
            var sy = srcY + y;
            if (sx < 0 || sy < 0 || sx >= Width || sy >= Height)
                continue;
            SetTile(sx, sy, vacateTileId);
            SetSolid(sx, sy, vacateSolid);
        }

        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var dx = destX + x;
            var dy = destY + y;
            if (dx < 0 || dy < 0 || dx >= Width || dy >= Height)
                continue;
            SetTile(dx, dy, tiles[y * w + x]);
            SetSolid(dx, dy, solids[y * w + x] != 0);
        }
    }

    public int FindObjectIndexAt(float wx, float wy, Func<string, PropPreviewDef?> lookup)
    {
        for (var i = Objects.Count - 1; i >= 0; i--)
        {
            var o = Objects[i];
            var def = lookup(o.PropId);
            if (def is null)
            {
                if (MathF.Abs(o.X - wx) <= TileSize && MathF.Abs(o.Y - wy) <= TileSize)
                    return i;
                continue;
            }

            var left = o.X - def.AnchorX;
            var top = o.Y - def.AnchorY;
            if (wx >= left && wx < left + def.Width && wy >= top && wy < top + def.Height)
                return i;
        }

        return -1;
    }

    public void AddObject(
        string propId,
        float x,
        float y,
        bool solid,
        bool readable = false,
        string? textRu = null,
        string? textEn = null)
    {
        if (string.IsNullOrWhiteSpace(propId))
            return;
        Objects.Add(new MapObjectPlacement(
            propId.Trim(),
            x,
            y,
            solid,
            readable,
            textRu ?? "",
            textEn ?? ""));
    }

    public void AddFacadeDecor(int x, int y, string id)
    {
        if (string.IsNullOrWhiteSpace(id) || x < 0 || y < 0 || x >= Width || y >= Height)
            return;
        FacadeDecor.RemoveAll(d => d.X == x && d.Y == y &&
                                   string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));
        FacadeDecor.Add(new MapFacadeDecor(x, y, id.Trim()));
    }

    public bool TryEraseFacadeDecorAt(int x, int y)
    {
        for (var i = FacadeDecor.Count - 1; i >= 0; i--)
        {
            if (FacadeDecor[i].X == x && FacadeDecor[i].Y == y)
            {
                FacadeDecor.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    /// <summary>Removes the topmost prop whose sprite bounds contain (wx, wy). Returns true if removed.</summary>
    public bool TryEraseObjectAt(float wx, float wy, Func<string, PropPreviewDef?> lookup)
    {
        for (var i = Objects.Count - 1; i >= 0; i--)
        {
            var o = Objects[i];
            var def = lookup(o.PropId);
            if (def is null)
            {
                // Unknown prop: hit by feet proximity.
                if (MathF.Abs(o.X - wx) <= TileSize && MathF.Abs(o.Y - wy) <= TileSize)
                {
                    Objects.RemoveAt(i);
                    return true;
                }

                continue;
            }

            var left = o.X - def.AnchorX;
            var top = o.Y - def.AnchorY;
            if (wx >= left && wx < left + def.Width && wy >= top && wy < top + def.Height)
            {
                Objects.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    public static MapDocument Load(string path)
    {
        var dto = JsonSerializer.Deserialize<Dto>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("map null");

        var expected = dto.Width * dto.Height;
        if (dto.Tiles is null || dto.Collision is null || dto.Tiles.Length != expected)
            throw new InvalidDataException("map tiles/collision invalid");

        var objects = new List<MapObjectPlacement>();
        if (dto.Objects is not null)
        {
            foreach (var o in dto.Objects)
            {
                if (string.IsNullOrWhiteSpace(o.Prop))
                    continue;
                objects.Add(new MapObjectPlacement(
                    o.Prop.Trim(),
                    o.X,
                    o.Y,
                    o.Solid,
                    o.Readable,
                    o.Text?.Ru ?? "",
                    o.Text?.En ?? ""));
            }
        }

        var facade = new List<MapFacadeDecor>();
        if (dto.FacadeDecor is not null)
        {
            foreach (var d in dto.FacadeDecor)
            {
                if (string.IsNullOrWhiteSpace(d.Id))
                    continue;
                facade.Add(new MapFacadeDecor(d.X, d.Y, d.Id.Trim()));
            }
        }

        return new MapDocument
        {
            Id = dto.Id,
            Width = dto.Width,
            Height = dto.Height,
            TileSize = dto.TileSize > 0 ? dto.TileSize : 16,
            Tiles = (int[])dto.Tiles.Clone(),
            Collision = (int[])dto.Collision.Clone(),
            SpawnX = dto.Spawn?.X ?? 1,
            SpawnY = dto.Spawn?.Y ?? 1,
            Doors = dto.Doors?.Select(d => new MapDoor(d.X, d.Y, d.Target, d.SpawnX, d.SpawnY)).ToList()
                    ?? new List<MapDoor>(),
            Objects = objects,
            FacadeDecor = facade,
            Lighting = KeepArrayOrObject(dto.Lighting),
            Lights = KeepArrayOrObject(dto.Lights),
            SourcePath = path
        };
    }

    public void Save(string path)
    {
        var dto = new Dto
        {
            Id = Id,
            Width = Width,
            Height = Height,
            TileSize = TileSize,
            Tiles = Tiles,
            Collision = Collision,
            Spawn = new SpawnDto { X = SpawnX, Y = SpawnY },
            Doors = Doors.Select(d => new DoorDto
            {
                X = d.X,
                Y = d.Y,
                Target = d.Target,
                SpawnX = d.SpawnX,
                SpawnY = d.SpawnY
            }).ToList(),
            Objects = Objects.Select(o =>
            {
                var dto = new ObjectDto
                {
                    Prop = o.PropId,
                    X = o.X,
                    Y = o.Y,
                    Solid = o.Solid,
                    Readable = o.Readable
                };
                if (o.Readable || !string.IsNullOrWhiteSpace(o.TextRu) || !string.IsNullOrWhiteSpace(o.TextEn))
                {
                    dto.Text = new BilingualTextDto
                    {
                        Ru = o.TextRu ?? "",
                        En = o.TextEn ?? ""
                    };
                }

                return dto;
            }).ToList(),
            FacadeDecor = FacadeDecor.Select(d => new FacadeDecorDto
            {
                X = d.X,
                Y = d.Y,
                Id = d.Id
            }).ToList(),
            Lighting = Lighting ?? default,
            Lights = Lights ?? default
        };
        File.WriteAllText(path, JsonSerializer.Serialize(dto, new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }) + Environment.NewLine);
        SourcePath = path;
    }

    private static JsonElement? KeepArrayOrObject(JsonElement el)
    {
        if (el.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return null;
        return el;
    }

    private sealed class Dto
    {
        public string Id { get; set; } = "";
        public int Width { get; set; }
        public int Height { get; set; }
        public int TileSize { get; set; } = 16;
        public int[]? Tiles { get; set; }
        public int[]? Collision { get; set; }
        public SpawnDto? Spawn { get; set; }
        public List<DoorDto>? Doors { get; set; }
        public List<ObjectDto>? Objects { get; set; }
        public List<FacadeDecorDto>? FacadeDecor { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public JsonElement Lighting { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public JsonElement Lights { get; set; }
    }

    private sealed class SpawnDto
    {
        [JsonPropertyName("x")] public int X { get; set; }
        [JsonPropertyName("y")] public int Y { get; set; }
    }

    private sealed class DoorDto
    {
        [JsonPropertyName("x")] public int X { get; set; }
        [JsonPropertyName("y")] public int Y { get; set; }
        public string Target { get; set; } = "";
        public int SpawnX { get; set; }
        public int SpawnY { get; set; }
    }

    private sealed class ObjectDto
    {
        public string Prop { get; set; } = "";
        [JsonPropertyName("x")] public float X { get; set; }
        [JsonPropertyName("y")] public float Y { get; set; }
        public bool Solid { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Readable { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public BilingualTextDto? Text { get; set; }
    }

    private sealed class BilingualTextDto
    {
        public string Ru { get; set; } = "";
        public string En { get; set; } = "";
    }

    private sealed class FacadeDecorDto
    {
        [JsonPropertyName("x")] public int X { get; set; }
        [JsonPropertyName("y")] public int Y { get; set; }
        public string Id { get; set; } = "";
    }
}

public sealed record MapDoor(int X, int Y, string Target, int SpawnX, int SpawnY);

public sealed class MapObjectPlacement
{
    public MapObjectPlacement(
        string propId,
        float x,
        float y,
        bool solid,
        bool readable = false,
        string textRu = "",
        string textEn = "")
    {
        PropId = propId;
        X = x;
        Y = y;
        Solid = solid;
        Readable = readable;
        TextRu = textRu;
        TextEn = textEn;
    }

    public string PropId { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public bool Solid { get; set; }
    public bool Readable { get; set; }
    public string TextRu { get; set; }
    public string TextEn { get; set; }
}

public sealed record MapFacadeDecor(int X, int Y, string Id);

public readonly record struct MapTileSelection(int X, int Y, int W, int H)
{
    public bool Contains(int tx, int ty) =>
        tx >= X && ty >= Y && tx < X + W && ty < Y + H;

    public static MapTileSelection FromCorners(int x0, int y0, int x1, int y1)
    {
        var left = Math.Min(x0, x1);
        var top = Math.Min(y0, y1);
        return new MapTileSelection(left, top, Math.Abs(x1 - x0) + 1, Math.Abs(y1 - y0) + 1);
    }

    public MapTileSelection ClampTo(int mapW, int mapH)
    {
        var x = Math.Clamp(X, 0, Math.Max(0, mapW - 1));
        var y = Math.Clamp(Y, 0, Math.Max(0, mapH - 1));
        var w = Math.Clamp(W, 1, Math.Max(1, mapW - x));
        var h = Math.Clamp(H, 1, Math.Max(1, mapH - y));
        return new MapTileSelection(x, y, w, h);
    }
}

public sealed class TileKindInfo
{
    public int Id { get; init; }
    public string Key { get; init; } = "";
    public string Palette { get; init; } = "";
    public string NameEn { get; init; } = "";
    public string NameRu { get; init; } = "";
    /// <summary>When true, map Paint stamps collision on cells using this terrain.</summary>
    public bool Solid { get; init; }
    public string Display => Solid ? $"{Id} · {NameEn} █" : $"{Id} · {NameEn}";

    public static List<TileKindInfo> Load(string path)
    {
        var list = JsonSerializer.Deserialize<List<Dto>>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? new();
        return list.Select(d => new TileKindInfo
        {
            Id = d.Id,
            Key = d.Key ?? "",
            Palette = d.Palette ?? "",
            NameEn = d.Name?.En ?? d.Key ?? "",
            NameRu = d.Name?.Ru ?? "",
            Solid = d.Solid
        }).ToList();
    }

    private sealed class Dto
    {
        public int Id { get; set; }
        public string? Key { get; set; }
        public string? Palette { get; set; }
        public bool Solid { get; set; }
        public NameDto? Name { get; set; }
    }

    private sealed class NameDto
    {
        public string Ru { get; set; } = "";
        public string En { get; set; } = "";
    }
}
