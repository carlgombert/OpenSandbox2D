using OpenSandbox2D.Art;

namespace OpenSandbox2D.ArtStudio.Models;

public enum NewAssetType
{
    TerrainKind,
    PixelTile,
    Character,
    Portrait,
    Prop,
    Window,
    Map
}

public sealed class NewAssetDraft
{
    public NewAssetType Type { get; set; } = NewAssetType.TerrainKind;
    public string Id { get; set; } = "";
    public string Palette { get; set; } = "moss";
    public string NameEn { get; set; } = "";
    public string NameRu { get; set; } = "";
    public TerrainWiring Wiring { get; set; } = TerrainWiring.AutotileFill;
    public bool Solid { get; set; }
    public int Size { get; set; } = 16;
    public int Width { get; set; } = 16;
    public int Height { get; set; } = 24;
    public int FrameWidth { get; set; } = 16;
    public int FrameHeight { get; set; } = 24;
    public int FrameCount { get; set; } = 4;
    public int MapWidth { get; set; } = 32;
    public int MapHeight { get; set; } = 24;
    public int FillTileId { get; set; } = 1;
    /// <summary>
    /// When set with AutotileFill, wire an existing .tile.json as fallback instead of creating pixels.
    /// </summary>
    public string? ExistingFillTileId { get; set; }
    /// <summary>Facade window footprint in tiles (1–4).</summary>
    public int WidthTiles { get; set; } = 1;
    /// <summary>Facade window footprint in tiles (1–4).</summary>
    public int HeightTiles { get; set; } = 1;
}
