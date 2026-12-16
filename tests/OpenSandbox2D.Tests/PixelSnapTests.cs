using OpenSandbox2D.Debug;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Tests;

public class PixelSnapTests
{
    [Fact]
    public void SnapCamera_Floors()
    {
        Assert.Equal(10f, PixelSnap.SnapCamera(10.0f));
        Assert.Equal(10f, PixelSnap.SnapCamera(10.3f));
        Assert.Equal(10f, PixelSnap.SnapCamera(10.9f));
        Assert.Equal(-3f, PixelSnap.SnapCamera(-2.1f));
    }

    [Fact]
    public void SnapWorld_Rounds()
    {
        Assert.Equal(10, PixelSnap.SnapWorld(10.4f));
        // MathF.Round uses midpoints-to-even (banker's) rounding.
        Assert.Equal(10, PixelSnap.SnapWorld(10.5f));
        Assert.Equal(11, PixelSnap.SnapWorld(10.6f));
        Assert.Equal(12, PixelSnap.SnapWorld(11.5f));
    }

    [Fact]
    public void CameraOffsets_PointThreeApart_ProduceIdenticalScreenPositions()
    {
        const float camA = 100.0f;
        const float camB = 100.3f;
        Assert.Equal(PixelSnap.SnapCamera(camA), PixelSnap.SnapCamera(camB));

        for (var world = 0f; world < 400f; world += 0.37f)
        {
            Assert.Equal(
                PixelSnap.ToScreen(world, camA),
                PixelSnap.ToScreen(world, camB));
        }
    }

    [Fact]
    public void HarnessArgs_ParsesShot()
    {
        var ok = HarnessArgs.TryParse(
            new[] { "--shot", "town_center", "120.5,80", "out/shot.png", "--scale", "2", "--hour", "18", "--fx", "shadows=off,grade=on" },
            out var h,
            out var error);
        Assert.True(ok, error);
        Assert.Equal(HarnessArgs.Mode.Shot, h.RunMode);
        Assert.Equal("town_center", h.MapId);
        Assert.Equal(120.5f, h.CenterX);
        Assert.Equal(80f, h.CenterY);
        Assert.Equal("out/shot.png", h.OutPath);
        Assert.Equal(2, h.Scale);
        Assert.Equal(18f, h.Hour);
        Assert.False(h.FxOverrides["shadows"]);
        Assert.True(h.FxOverrides["grade"]);
    }

    [Fact]
    public void HarnessArgs_ParsesContactSheet()
    {
        var ok = HarnessArgs.TryParse(
            new[] { "--contact-sheet", "docs/sheet.png" },
            out var h,
            out var error);
        Assert.True(ok, error);
        Assert.Equal(HarnessArgs.Mode.ContactSheet, h.RunMode);
        Assert.Equal("docs/sheet.png", h.OutPath);
    }
}
