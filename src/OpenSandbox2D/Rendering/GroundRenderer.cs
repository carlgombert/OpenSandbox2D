using OpenSandbox2D.Rendering.Backdrop;
using OpenSandbox2D.Seasons;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Owns the <see cref="GroundPainter"/> and turns a map into one baked ground texture.
/// Material textures come from tile defs (mat_*) and wall faces from sprite defs (wallface_*).
/// </summary>
public sealed class GroundRenderer
{
    private readonly GraphicsDevice _device;
    private readonly GroundPainter _painter;

    public GroundRenderer(GraphicsDevice device, GroundConfig config, TileCatalog tiles, SpriteFactory sprites)
    {
        _device = device;
        _painter = new GroundPainter(config, name =>
        {
            if (tiles.Defs.TryGetValue(name, out var t))
                return new GroundTexture(t.Size, t.Size, t.Pixels);
            if (sprites.Defs.TryGetValue(name, out var s))
                return new GroundTexture(s.Width, s.Height, s.Pixels);
            return null;
        });
    }

    public GroundPainter Painter => _painter;

    /// <summary>Backdrops: a map with one has its ground cut off at the horizon so the sky shows.</summary>
    public BackdropCatalog Backdrops { get; set; } = BackdropCatalog.Empty;

    /// <summary>Current seasonal art stage applied when baking outdoor maps.</summary>
    public SeasonStage? SeasonStage { get; set; }

    public Texture2D Bake(TileMap map) => Bake(map, out _);

    /// <summary>Bakes the ground and, if the map has water, the layer that animates its surface.</summary>
    public Texture2D Bake(TileMap map, out WaterLayer? water)
    {
        var seed = (int)StableHash.Of(map.Id);
        var outdoorStage = SeasonArt.IsOutdoorMap(map.Id) ? SeasonStage : null;
        var px = _painter.Paint(map.Width, map.Height, map.TileSize, map.TileAt, TileColors.ForId, seed & 0xFFFF,
            out var field, outdoorStage);
        if (map.Backdrop is { } backdrop && Backdrops.TryGet(backdrop.Id, out var def))
            HorizonCut.Apply(px, map.PixelWidth, map.PixelHeight, backdrop.HorizonPixel(map.TileSize), CrestForSeason(def.Crest, outdoorStage?.Season), seed & 0xFFFF);
        var tex = new Texture2D(_device, map.PixelWidth, map.PixelHeight);
        tex.SetData(px);
        water = field is null ? null : new WaterLayer(_device, new WaterSurface(field, _painter.WaterLook, seed & 0xFFFF));
        return tex;
    }

    private static CrestDef CrestForSeason(CrestDef baseCrest, Season? season) => season switch
    {
        Season.Spring => new CrestDef { Tip = "springleaf", Rim = "applegreen", Under = "mossmid", Tuft = "leafbright" },
        Season.Fall => new CrestDef { Tip = "hay", Rim = "ochre", Under = "olive", Tuft = "drygrass" },
        Season.Winter => new CrestDef { Tip = "white", Rim = "frost", Under = "ice", Tuft = "frost" },
        _ => baseCrest
    };
}
