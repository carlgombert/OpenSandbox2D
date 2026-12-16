using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace OpenSandbox2D.Tests;

public class MinimapImageTests
{
    private static readonly Color[] Pal = { new(0, 0, 0), new(255, 255, 255), new(200, 40, 40) };

    [Fact]
    public void Downsample_AveragesBlocks_AndSnapsToPalette()
    {
        // 4×2 picture: a white block and a mostly-red block.
        var w = Color.White;
        var r = new Color(210, 30, 30);
        var src = new[] { w, w, r, r, w, w, r, new Color(0, 0, 0) };
        var dst = MinimapImage.Downsample(src, 4, 2, 2, Pal, out var ow, out var oh);
        Assert.Equal((2, 1), (ow, oh));
        Assert.Equal(Pal[1], dst[0]);
        Assert.Equal(Pal[2], dst[1]);
    }

    [Fact]
    public void Downsample_ByOne_IsACopy()
    {
        var src = new[] { new Color(1, 2, 3) };
        var dst = MinimapImage.Downsample(src, 1, 1, 1, Pal, out _, out _);
        Assert.Equal(src, dst);
        Assert.NotSame(src, dst);
    }
}
