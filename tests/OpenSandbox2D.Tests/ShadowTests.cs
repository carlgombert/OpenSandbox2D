using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Tests;

public class ShadowTests
{
    [Fact]
    public void SilhouetteShadow_ShiftsTallPixelsAlongSun()
    {
        // 3x4 sprite: opaque column at x=1, feet at bottom.
        // .#.
        // .#.
        // .#.
        // .#.
        const int w = 3;
        const int h = 4;
        var opaque = new bool[w * h];
        for (var y = 0; y < h; y++)
            opaque[y * w + 1] = true;

        var result = SilhouetteShadow.Bake(
            w,
            h,
            opaque,
            anchorX: 1,
            anchorY: 4,
            sunDirX: 1f,
            sunDirY: 0f,
            flatten: 0.5f);

        Assert.True(result.Width > 1);
        Assert.Contains((byte)255, result.Alpha);

        // Top pixel (y=0) heightAbove=4 → shifted +4 in X relative to source x=1.
        // With flatten, feet stay near anchor.
        var opaqueCount = result.Alpha.Count(a => a > 0);
        Assert.True(opaqueCount >= 4);
    }

    [Fact]
    public void SilhouetteShadow_EmptySprite_ReturnsEmpty()
    {
        var result = SilhouetteShadow.Bake(
            2,
            2,
            new bool[4],
            1,
            2,
            0.8f,
            0.35f,
            0.5f);
        Assert.Equal(1, result.Width);
        Assert.All(result.Alpha, a => Assert.Equal(0, a));
    }

    [Fact]
    public void BuildingShadowRaster_SweepsAndSkipsStructure()
    {
        // 4x3 map, one building cell at (1,1).
        const int mw = 4;
        const int mh = 3;
        const int ts = 4;
        int TileAt(int x, int y) => (x == 1 && y == 1) ? 4 : 1;
        bool IsStructure(int x, int y) => x == 1 && y == 1;
        bool IsWall(int x, int y) => false;

        var alpha = BuildingShadowRaster.Raster(
            mw,
            mh,
            ts,
            TileAt,
            IsStructure,
            IsWall,
            sunDirX: 1f,
            sunDirY: 0f,
            lengthScale: 1f,
            wallHeightPx: 4,
            castSun: true);

        var pw = mw * ts;
        var ph = mh * ts;
        Assert.Equal(pw * ph, alpha.Length);

        // Structure cell pixels must stay clear of cast shadow paint.
        for (var py = ts; py < ts * 2; py++)
        {
            for (var px = ts; px < ts * 2; px++)
                Assert.Equal(0, alpha[py * pw + px]);
        }

        // Some shadow should exist to the right of the building.
        var shadowed = false;
        for (var py = 0; py < ph; py++)
        {
            for (var px = ts * 2; px < pw; px++)
            {
                if (alpha[py * pw + px] > 0)
                    shadowed = true;
            }
        }

        Assert.True(shadowed);
    }

    [Fact]
    public void BuildingShadowRaster_Interior_NoSunCast()
    {
        const int mw = 3;
        const int mh = 3;
        const int ts = 4;
        bool IsStructure(int x, int y) => x == 1 && y == 1;
        var alpha = BuildingShadowRaster.Raster(
            mw,
            mh,
            ts,
            (_, _) => 1,
            IsStructure,
            (_, _) => false,
            1f,
            0f,
            1f,
            8,
            castSun: false);

        // Without sun cast and without walls/south contact on structure-only,
        // buffer should be mostly empty (structure has south contact on y=2).
        var nonZero = alpha.Count(a => a > 0);
        Assert.True(nonZero > 0); // south contact band
        // No long cast: pixels far right of structure should be clear.
        var pw = mw * ts;
        Assert.Equal(0, alpha[0 * pw + (pw - 1)]);
    }

    [Fact]
    public void BlobShadow_EllipseHasCenterAndClearCorners()
    {
        var alpha = BlobShadow.BakeEllipse(16, 8);
        Assert.True(alpha[4 * 16 + 8] > 200);
        Assert.Equal(0, alpha[0]);
        Assert.Equal(0, alpha[^1]);
    }

    [Fact]
    public void PropDef_ParsesShadowOverride()
    {
        Palette.LoadDefaults();
        var json = """
            {
              "id": "crate",
              "width": 2,
              "height": 2,
              "anchorX": 1,
              "anchorY": 2,
              "shadow": { "mode": "none", "offset": [1, -2], "scale": 1.5 },
              "chars": { ".": "", "a": "bark" },
              "pixels": [ "a.", "aa" ]
            }
            """;
        var def = PropDef.Parse(json);
        Assert.Equal(PropShadowMode.None, def.Shadow.Mode);
        Assert.Equal(1f, def.Shadow.OffsetX);
        Assert.Equal(-2f, def.Shadow.OffsetY);
        Assert.Equal(1.5f, def.Shadow.Scale);
    }

    [Fact]
    public void PropShadowSettings_DefaultsToSilhouette()
    {
        Assert.Equal(PropShadowMode.Silhouette, PropShadowSettings.DefaultFor("tree_oak", 48).Mode);
        Assert.Equal(PropShadowMode.Silhouette, PropShadowSettings.DefaultFor("crate", 20).Mode);
        Assert.Equal(PropShadowMode.Silhouette, PropShadowSettings.DefaultFor("bench_concrete", 16).Mode);
    }

    [Fact]
    public void PropShadowDraw_ScaledTopLeft_KeepsFeetPlanted()
    {
        PropShadowDraw.ScaledTopLeft(
            propX: 100f,
            propY: 200f,
            anchorX: 10,
            anchorY: 20,
            originX: 2,
            originY: 4,
            scale: 1.25f,
            offsetX: 0f,
            offsetY: 0f,
            out var wx,
            out var wy);

        // Feet local in baked tex: (8, 16). After scale, top-left shifts so feet stay.
        Assert.Equal(100f - 8f * 1.25f, wx);
        Assert.Equal(200f - 16f * 1.25f, wy);
    }

    [Fact]
    public void BuildingShadowRaster_DoesNotStampPropContactRings()
    {
        // Prop silhouettes are drawn live; baked rings would double-shadow outdoor props.
        const int mw = 3;
        const int mh = 3;
        const int ts = 8;
        var alpha = BuildingShadowRaster.Raster(
            mw,
            mh,
            ts,
            (_, _) => 1,
            (_, _) => false,
            (_, _) => false,
            sunDirX: 1f,
            sunDirY: 0f,
            lengthScale: 1f,
            wallHeightPx: 4,
            castSun: false);

        Assert.All(alpha, a => Assert.Equal(0, a));
    }

    [Fact]
    public void SilhouetteShadow_ShortOpaqueRect_ProducesNonEmptyMask()
    {
        // Bench-sized 8x4 opaque block; feet at bottom center.
        const int w = 8;
        const int h = 4;
        var opaque = new bool[w * h];
        for (var i = 0; i < opaque.Length; i++)
            opaque[i] = true;

        var result = SilhouetteShadow.Bake(
            w,
            h,
            opaque,
            anchorX: w / 2,
            anchorY: h,
            sunDirX: 0.8f,
            sunDirY: 0.35f,
            flatten: 0.45f);

        Assert.True(result.Width >= 1);
        Assert.True(result.Height >= 1);
        Assert.Contains((byte)255, result.Alpha);
        Assert.True(result.Alpha.Count(a => a > 0) >= w);
    }
}
