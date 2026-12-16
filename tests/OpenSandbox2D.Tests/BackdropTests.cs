using OpenSandbox2D.Rendering;
using OpenSandbox2D.Rendering.Backdrop;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Tests;

public class BackdropTests
{
    private static BackdropDef Ridge()
    {
        var path = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content", "data", "backdrops.json");
        var catalog = BackdropCatalog.LoadFromFile(path);
        Assert.True(catalog.TryGet("ridge", out var def));
        return def;
    }

    [Theory]
    [InlineData(12f, 1f, 0f, 0f)]
    [InlineData(0f, 0f, 0f, 1f)]
    [InlineData(23.5f, 0f, 0f, 1f)]
    [InlineData(19.2f, 0f, 1f, 0f)]
    public void SkyPhase_KnownHours(float hour, float day, float dusk, float night)
    {
        var w = SkyPhase.At(hour);
        Near(day, w.Day);
        Near(dusk, w.Dusk);
        Near(night, w.Night);
    }

    [Fact]
    public void SkyPhase_WeightsAlwaysSumToOne()
    {
        for (var h = 0f; h <= 24f; h += 0.1f)
        {
            var w = SkyPhase.At(h);
            Near(1f, w.Day + w.Dusk + w.Night);
            Assert.InRange(w.Day, 0f, 1f);
            Assert.InRange(w.Dusk, 0f, 1f);
            Assert.InRange(w.Night, 0f, 1f);
        }
    }

    [Fact]
    public void SkyPhase_LayerAlphas_ReproduceTheWeightedMix()
    {
        var w = new SkyPhase.Weights(0.25f, 0.5f, 0.25f);
        var (duskAlpha, nightAlpha) = SkyPhase.LayerAlphas(w);
        // day, then dusk over it, then night over that
        var day = (1 - duskAlpha) * (1 - nightAlpha);
        var dusk = duskAlpha * (1 - nightAlpha);
        Near(w.Day, day);
        Near(w.Dusk, dusk);
        Near(w.Night, nightAlpha);
    }

    [Fact]
    public void SkyPhase_Tint_WrapsMidnight()
    {
        var keys = new List<TintKey>
        {
            new() { Hour = 2f, Color = new[] { 0f, 0f, 0f } },
            new() { Hour = 22f, Color = new[] { 1f, 1f, 1f } }
        };
        var (r, _, _) = SkyPhase.Tint(keys, 0f);
        Near(0.5f, r);
        var (noon, _, _) = SkyPhase.Tint(keys, 12f);
        Near(0.5f, noon);
    }

    [Fact]
    public void ContentBackdrop_UsesOnlyPaletteNames()
    {
        var def = Ridge();
        var names = new List<string>();
        names.AddRange(def.Sky.Day);
        names.AddRange(def.Sky.Dusk);
        names.AddRange(def.Sky.Night);
        if (def.Stars is { } s)
            names.AddRange(s.Colors);
        if (def.Clouds is { } c)
            names.AddRange(new[] { c.Light, c.Body, c.Shade, c.Underside });
        if (def.Moon is { } m)
            names.AddRange(new[] { m.Lit, m.Shade, m.Crater });
        foreach (var l in def.Layers)
            names.AddRange(new[] { l.Colors.Deep, l.Colors.Shade, l.Colors.Base, l.Colors.Light, l.Colors.Rim, l.Colors.Haze, l.Colors.Snow, l.Colors.SnowShade });
        names.AddRange(new[] { def.Crest.Tip, def.Crest.Rim, def.Crest.Under, def.Crest.Tuft });
        foreach (var n in names.Where(n => !string.IsNullOrWhiteSpace(n)))
            Assert.True(Palette.TryNamed(n, out _), $"'{n}' is not a palette color");
    }

    [Fact]
    public void RidgeLayers_LoopSeamlessly_AndStayOnPalette()
    {
        var def = Ridge();
        var palette = Palette.All.ToHashSet();
        foreach (var layer in def.Layers)
        {
            var strip = RidgePainter.Paint(layer, def.Period);
            var tops = Enumerable.Range(0, strip.Width).Select(x => TopRow(strip, x)).ToArray();
            // The strip repeats: its last column must meet its first without a cliff.
            Assert.InRange(Math.Abs(tops[^1] - tops[0]), 0, 4);
            for (var x = 0; x < strip.Width; x++)
            {
                Assert.True(strip.At(x, strip.Height - 1).A == 255, $"{layer.Style}: hole at the bottom row, x={x}");
                Assert.True(strip.At(x, 0).A == 0, $"{layer.Style}: ridge touches the top row, x={x}");
            }

            foreach (var px in strip.Pixels.Where(p => p.A != 0))
                Assert.Contains(px, palette);
        }
    }

    [Fact]
    public void SkyPieces_StayOnPalette()
    {
        var def = Ridge();
        var palette = Palette.All.ToHashSet();
        var strips = new List<PaintedStrip>
        {
            SkyPainter.Gradient(def.Sky.Day, 150, def.Sky.Curve),
            SkyPainter.Gradient(def.Sky.Night, 150, def.Sky.Curve),
            SkyPainter.Clouds(def.Clouds!, def.Period, 7),
            SkyPainter.Moon(def.Moon!)
        };
        foreach (var strip in strips)
        foreach (var px in strip.Pixels.Where(p => p.A != 0))
            Assert.Contains(px, palette);
        var gradient = strips[0];
        Assert.Equal(Palette.Named(def.Sky.Day[0]), gradient.At(0, 0));
        Assert.Equal(Palette.Named(def.Sky.Day[^1]), gradient.At(0, gradient.Height - 1));
    }

    [Fact]
    public void Stars_StayAboveTheirFloor()
    {
        var def = Ridge();
        var stars = SkyPainter.Stars(def.Stars!, def.Period, 150, 3);
        Assert.Equal(def.Stars!.Count, stars.Count);
        Assert.All(stars, s => Assert.InRange(s.Y, 0, 150 - def.Stars.Floor + 1));
    }

    [Fact]
    public void HorizonCut_ClearsTheSky_AndLeavesTheGround()
    {
        const int w = 64, h = 64, horizon = 32;
        var ground = Palette.Named("moss");
        var px = Enumerable.Repeat(ground, w * h).ToArray();
        HorizonCut.Apply(px, w, h, horizon, new CrestDef(), seed: 5);
        for (var x = 0; x < w; x++)
        {
            for (var y = 0; y < horizon - 6; y++)
                Assert.Equal(Color.Transparent, px[y * w + x]);
            for (var y = horizon + 6; y < h; y++)
                Assert.Equal(ground, px[y * w + x]);
        }
    }

    [Fact]
    public void Catalog_RejectsLayerWithTopBelowBottom()
    {
        var json = """{ "bad": { "sky": { "day": ["sky"] }, "layers": [ { "top": 10, "bottom": 20 } ] } }""";
        Assert.Throws<InvalidDataException>(() => BackdropCatalog.Parse(json));
    }

    private static void Near(float expected, float actual) =>
        Assert.InRange(actual, expected - 0.001f, expected + 0.001f);

    private static int TopRow(PaintedStrip strip, int x)
    {
        for (var y = 0; y < strip.Height; y++)
        {
            if (strip.At(x, y).A != 0)
                return y;
        }

        return strip.Height;
    }
}
