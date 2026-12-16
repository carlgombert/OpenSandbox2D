using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Tests;

public class WaterTests
{
    private const int Ts = 16;

    private static GroundPainter Painter()
    {
        Palette.LoadDefaults();
        var cfg = GroundConfig.Parse("""
            {
              "warp": { "amplitude": 0, "scale": 10 },
              "materials": {
                "sand": { "textures": ["t"], "soft": true, "height": 2, "bank": ["ochre", "clay", "soil"], "wet": "ochre" },
                "water": { "textures": ["t"], "soft": true, "height": 0, "water": true },
                "dock": { "textures": ["t"], "height": 2, "face": ["bark"] }
              },
              "tiles": { "1": "sand", "5": "water", "22": "dock" },
              "waterEdge": { "ledge": { "height": [8, 8], "side": [2, 2] } }
            }
            """);
        var flat = new GroundTexture(1, 1, new[] { Palette.Named("sand") });
        return new GroundPainter(cfg, _ => flat);
    }

    /// <summary>10×10 tiles of sand with a 6×6 pond in the middle (tiles 2..7).</summary>
    private static int PondTile(int tx, int ty) => tx is >= 2 and <= 7 && ty is >= 2 and <= 7 ? 5 : 1;

    private static (Color[] Px, WaterField Field) PaintPond(Func<int, int, int>? tileAt = null)
    {
        var px = Painter().Paint(10, 10, Ts, tileAt ?? PondTile, _ => Color.Magenta, 0, out var field);
        Assert.NotNull(field);
        return (px, field!);
    }

    [Fact]
    public void NorthShore_ShowsBankThenWaterlineThenLedge()
    {
        var (_, f) = PaintPond();
        const int x = 5 * Ts + 8;
        const int top = 2 * Ts;
        Assert.Equal(WaterKind.Bank, f.KindAt(x, top));
        // Below the bank (2–4 px): the waterline, then the submerged ledge.
        var y = top;
        while (f.KindAt(x, y) == WaterKind.Bank)
            y++;
        Assert.InRange(y - top, 2, 4);
        Assert.Equal(1, f.DistAt(x, y));
        Assert.Equal(WaterKind.Ledge, f.KindAt(x, y + 2));
        Assert.Equal(WaterKind.Deep, f.KindAt(x, y + 16));
    }

    [Fact]
    public void SouthShore_HasNoLedge_AndMiddleIsDeep()
    {
        var (_, f) = PaintPond();
        const int x = 5 * Ts + 8;
        var bottom = 8 * Ts - 1;
        Assert.Equal(1, f.DistAt(x, bottom));
        Assert.Equal(WaterKind.Deep, f.KindAt(x, bottom - 1));
        Assert.Equal(WaterKind.Deep, f.KindAt(5 * Ts, 5 * Ts));
        Assert.True(f.DistAt(5 * Ts, 5 * Ts) > 20);
        Assert.Equal(WaterKind.None, f.KindAt(Ts, Ts));
    }

    [Fact]
    public void SideShores_HaveNarrowLedge()
    {
        var (_, f) = PaintPond();
        var y = 6 * Ts;
        Assert.Equal(WaterKind.Ledge, f.KindAt(2 * Ts + 1, y));
        Assert.Equal(WaterKind.Deep, f.KindAt(2 * Ts + 4, y));
        Assert.Equal(WaterKind.Ledge, f.KindAt(8 * Ts - 2, y));
    }

    [Fact]
    public void Dock_CastsShadeNotBankOrLedge()
    {
        int Tile(int tx, int ty) => tx == 5 && ty == 2 ? 22 : PondTile(tx, ty);
        var (_, f) = PaintPond(Tile);
        // Directly under the dock tile (row 3): open water, no bank or ledge.
        Assert.Equal(WaterKind.Deep, f.KindAt(5 * Ts + 8, 3 * Ts + 3));
    }

    [Fact]
    public void Bed_UsesOnlyPaletteColors()
    {
        var (px, f) = PaintPond();
        var palette = Palette.All.ToHashSet();
        for (var y = f.Y; y < f.Y + f.Height; y++)
        for (var x = f.X; x < f.X + f.Width; x++)
        {
            if (f.KindAt(x, y) != WaterKind.None)
                Assert.Contains(px[y * 10 * Ts + x], palette);
        }
    }

    [Fact]
    public void Surface_Moves_StaysOnWater_AndUsesPalette()
    {
        var (_, f) = PaintPond();
        var surface = new WaterSurface(f, new GroundConfig.WaterLook(), 0);
        const int w = 10 * Ts;
        var a = new Color[w * w];
        var b = new Color[w * w];
        surface.Fill(a, 0, 0, w, w, 1.0f);
        surface.Fill(b, 0, 0, w, w, 1.7f);

        var palette = Palette.All.ToHashSet();
        var changed = 0;
        var painted = 0;
        for (var y = 0; y < w; y++)
        for (var x = 0; x < w; x++)
        {
            var c = a[y * w + x];
            if (c.A != 0)
            {
                painted++;
                Assert.True(WaterField.IsSurface(f.KindAt(x, y)), $"painted off the water at {x},{y}");
                Assert.Contains(c, palette);
            }

            if (c != b[y * w + x])
                changed++;
        }

        Assert.True(painted > 100, $"only {painted} surface pixels");
        Assert.True(changed > 20, $"only {changed} pixels moved");
    }

    [Fact]
    public void Surface_AlwaysDrawsTheWaterline()
    {
        var (_, f) = PaintPond();
        var surface = new WaterSurface(f, new GroundConfig.WaterLook(), 0);
        var x = 5 * Ts + 8;
        var y = 8 * Ts - 1;
        for (var t = 0f; t < 3f; t += 0.25f)
            Assert.NotNull(surface.PixelAt(x, y, f.KindAt(x, y), f.DistAt(x, y), t));
    }

    [Fact]
    public void GroundConfig_ParsesBankAndWet()
    {
        Palette.LoadDefaults();
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "content", "data", "ground.json")))
            root = root.Parent;
        Assert.NotNull(root);
        var cfg = GroundConfig.LoadFromFile(Path.Combine(root!.FullName, "content", "data", "ground.json"));
        Assert.NotEmpty(cfg.Materials["sand"].Bank);
        Assert.Equal("ochre", cfg.Materials["sand"].Wet);
        Assert.True(cfg.Materials["dock"].IsPier);
        foreach (var name in cfg.Water.Stone.Append(cfg.Water.Base).Append(cfg.Water.RippleDeep))
            Assert.True(Palette.TryNamed(name, out _), name);
    }
}
