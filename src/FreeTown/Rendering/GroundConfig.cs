using System.Text.Json;
using System.Text.Json.Serialization;

namespace FreeTown.Rendering;

/// <summary>
/// content/data/ground.json: how terrain tile ids turn into painted ground.
/// Materials name textures (tile defs) and edge treatment; walls name face sprites.
/// </summary>
public sealed class GroundConfig
{
    public float WarpAmplitude { get; init; } = 4.5f;
    public float WarpScale { get; init; } = 10f;
    public IReadOnlyDictionary<string, GroundMaterial> Materials { get; init; } =
        new Dictionary<string, GroundMaterial>();
    public IReadOnlyDictionary<int, string> Tiles { get; init; } = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, string> Walls { get; init; } = new Dictionary<int, string>();
    public int WallFaceRows { get; init; } = 3;
    public string CapFill { get; init; } = "soot";
    public string CapEdge { get; init; } = "graphite";
    public string CapLip { get; init; } = "gunsmoke";
    public int DoorTile { get; init; } = 7;
    public int RailTile { get; init; } = 21;
    public string RailOverlay { get; init; } = "rail";
    public IReadOnlyList<string> Bank { get; init; } = new[] { "soil", "soildark", "mud" };
    public string WaterShadow { get; init; } = "harbor";
    public string Foam { get; init; } = "foam";
    public string FoamSoft { get; init; } = "waterlight";

    public static GroundConfig LoadFromFile(string path) => Parse(File.ReadAllText(path));

    public static GroundConfig Parse(string json)
    {
        var dto = JsonSerializer.Deserialize<Dto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidDataException("ground.json deserialized to null.");

        var materials = new Dictionary<string, GroundMaterial>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, m) in dto.Materials ?? new())
        {
            if (m.Textures is not { Count: > 0 })
                throw new InvalidDataException($"ground.json: material '{key}' needs textures.");
            materials[key] = new GroundMaterial
            {
                Key = key,
                Textures = m.Textures,
                PatchHigh = m.Patch is { Length: >= 1 } ? m.Patch[0] : 2f,
                PatchLow = m.Patch is { Length: >= 2 } ? m.Patch[1] : -1f,
                PatchScale = m.PatchScale > 0 ? m.PatchScale : 48f,
                Soft = m.Soft,
                Height = m.Height,
                Face = m.Face ?? new List<string>(),
                EdgeLight = m.EdgeLight,
                EdgeDark = m.EdgeDark,
                Border = m.Border ?? new List<string>(),
                Water = m.Water,
                FringeMax = m.Fringe?.Max ?? 0,
                FringeTip = m.Fringe?.Tip,
                FringeBody = m.Fringe?.Body,
                FringeRoot = m.Fringe?.Root,
                StripeColor = m.Stripe?.Color,
                StripeInset = m.Stripe?.Inset ?? 0
            };
        }

        var tiles = new Dictionary<int, string>();
        foreach (var (k, v) in dto.Tiles ?? new())
        {
            if (!int.TryParse(k, out var id))
                throw new InvalidDataException($"ground.json: tile key '{k}' is not an int.");
            if (!materials.ContainsKey(v))
                throw new InvalidDataException($"ground.json: tile {id} -> unknown material '{v}'.");
            tiles[id] = v;
        }

        var walls = new Dictionary<int, string>();
        foreach (var (k, v) in dto.Walls ?? new())
        {
            if (!int.TryParse(k, out var id))
                throw new InvalidDataException($"ground.json: wall key '{k}' is not an int.");
            walls[id] = v;
        }

        return new GroundConfig
        {
            WarpAmplitude = dto.Warp?.Amplitude ?? 4.5f,
            WarpScale = dto.Warp?.Scale is > 0 ? dto.Warp.Scale : 10f,
            Materials = materials,
            Tiles = tiles,
            Walls = walls,
            WallFaceRows = dto.WallFaceRows > 0 ? dto.WallFaceRows : 3,
            CapFill = dto.WallCap?.Fill ?? "soot",
            CapEdge = dto.WallCap?.Edge ?? "graphite",
            CapLip = dto.WallCap?.Lip ?? "gunsmoke",
            DoorTile = dto.DoorTile > 0 ? dto.DoorTile : 7,
            RailTile = dto.RailTile > 0 ? dto.RailTile : 21,
            RailOverlay = dto.RailOverlay ?? "rail",
            Bank = dto.WaterEdge?.Bank ?? new List<string> { "soil", "soildark", "mud" },
            WaterShadow = dto.WaterEdge?.Shadow ?? "harbor",
            Foam = dto.WaterEdge?.Foam ?? "foam",
            FoamSoft = dto.WaterEdge?.FoamSoft ?? "waterlight"
        };
    }

    private sealed class Dto
    {
        public WarpDto? Warp { get; set; }
        public Dictionary<string, MaterialDto>? Materials { get; set; }
        public Dictionary<string, string>? Tiles { get; set; }
        public Dictionary<string, string>? Walls { get; set; }
        public int WallFaceRows { get; set; }
        public CapDto? WallCap { get; set; }
        public int DoorTile { get; set; }
        public int RailTile { get; set; }
        public string? RailOverlay { get; set; }
        public WaterDto? WaterEdge { get; set; }
    }

    private sealed class WarpDto
    {
        public float Amplitude { get; set; }
        public float Scale { get; set; }
    }

    private sealed class MaterialDto
    {
        public List<string>? Textures { get; set; }
        public float[]? Patch { get; set; }
        public float PatchScale { get; set; }
        public bool Soft { get; set; }
        public int Height { get; set; }
        public List<string>? Face { get; set; }
        public string? EdgeLight { get; set; }
        public string? EdgeDark { get; set; }
        public List<string>? Border { get; set; }
        public bool Water { get; set; }
        public FringeDto? Fringe { get; set; }
        public StripeDto? Stripe { get; set; }
    }

    private sealed class FringeDto
    {
        public int Max { get; set; }
        public string? Tip { get; set; }
        public string? Body { get; set; }
        public string? Root { get; set; }
    }

    private sealed class StripeDto
    {
        public string? Color { get; set; }
        public int Inset { get; set; }
    }

    private sealed class CapDto
    {
        public string? Fill { get; set; }
        public string? Edge { get; set; }
        public string? Lip { get; set; }
    }

    private sealed class WaterDto
    {
        public List<string>? Bank { get; set; }
        public string? Shadow { get; set; }
        public string? Foam { get; set; }

        [JsonPropertyName("foamSoft")]
        public string? FoamSoft { get; set; }
    }
}

public sealed class GroundMaterial
{
    public string Key { get; init; } = "";
    public IReadOnlyList<string> Textures { get; init; } = Array.Empty<string>();
    /// <summary>Patch noise above this picks texture 1.</summary>
    public float PatchHigh { get; init; } = 2f;
    /// <summary>Patch noise below this picks texture 2.</summary>
    public float PatchLow { get; init; } = -1f;
    public float PatchScale { get; init; } = 48f;
    /// <summary>Soft terrains get noise-warped, organic borders with each other.</summary>
    public bool Soft { get; init; }
    /// <summary>Stacking order: higher terrain shows a face/fringe over lower terrain.</summary>
    public int Height { get; init; }
    /// <summary>South-facing edge face colors, top row first (3/4 view shows the drop).</summary>
    public IReadOnlyList<string> Face { get; init; } = Array.Empty<string>();
    public string? EdgeLight { get; init; }
    public string? EdgeDark { get; init; }
    /// <summary>Inner border rings, outermost first (rugs, hazard areas).</summary>
    public IReadOnlyList<string> Border { get; init; } = Array.Empty<string>();
    public bool Water { get; init; }
    public int FringeMax { get; init; }
    public string? FringeTip { get; init; }
    public string? FringeBody { get; init; }
    public string? FringeRoot { get; init; }
    public string? StripeColor { get; init; }
    public int StripeInset { get; init; }
}
