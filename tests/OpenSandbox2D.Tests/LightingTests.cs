using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Tests;

public class LightingTests
{
    private static TimeOfDayLighting MakeCurve()
    {
        var keys = new[]
        {
            new LightingKeyframe
            {
                Hour = 0, AmbientR = 0.2f, AmbientG = 0.2f, AmbientB = 0.5f,
                Intensity = 0.5f, Daylight = 0.1f, Grade = GradeParams.Neutral
            },
            new LightingKeyframe
            {
                Hour = 12, AmbientR = 1f, AmbientG = 1f, AmbientB = 1f,
                Intensity = 1f, Daylight = 1f, Grade = GradeParams.Neutral
            },
            new LightingKeyframe
            {
                Hour = 24, AmbientR = 0.2f, AmbientG = 0.2f, AmbientB = 0.5f,
                Intensity = 0.5f, Daylight = 0.1f, Grade = GradeParams.Neutral
            }
        };
        return new TimeOfDayLighting(keys, new LightingSample(1f, 0.9f, 0.8f, 0.9f, 0.3f, GradeParams.Neutral));
    }

    [Fact]
    public void Evaluate_ExactKeyframe()
    {
        var tod = MakeCurve();
        var noon = tod.Evaluate(12f);
        Assert.Equal(1f, noon.AmbientR, 0.001f);
        Assert.Equal(1f, noon.Daylight, 0.001f);
    }

    [Fact]
    public void Evaluate_Midpoint()
    {
        var tod = MakeCurve();
        var mid = tod.Evaluate(6f);
        Assert.InRange(mid.Daylight, 0.5f, 0.6f);
        Assert.InRange(mid.AmbientR, 0.55f, 0.65f);
    }

    [Fact]
    public void Evaluate_MidnightWrap()
    {
        var tod = MakeCurve();
        var a = tod.Evaluate(23f);
        var b = tod.Evaluate(1f);
        // Both near night values, wrap continuous around 0.
        Assert.True(a.Daylight < 0.25f);
        Assert.True(b.Daylight < 0.25f);
        var midnight = tod.Evaluate(0f);
        Assert.Equal(0.1f, midnight.Daylight, 0.001f);
    }

    [Fact]
    public void LightCulling_DetectsOverlap()
    {
        Assert.True(LightCulling.IsVisible(100, 100, 20, 90, 90, 50, 50));
        Assert.False(LightCulling.IsVisible(0, 0, 5, 90, 90, 50, 50));
        Assert.True(LightCulling.IsVisible(85, 100, 10, 90, 90, 50, 50));
    }

    [Fact]
    public void LightTexture_HasBandedFalloff()
    {
        var alpha = LightTextureCache.BakeAlpha(16);
        var size = 16 * 2 + 1;
        Assert.Equal(size * size, alpha.Length);
        Assert.True(alpha[16 * size + 16] > 200); // center
        Assert.Equal(0, alpha[0]);
    }

    [Fact]
    public void PropDef_EmissiveWindowWraps()
    {
        Assert.True(PropDef.IsInHourWindow(20f, 18f, 6f));
        Assert.True(PropDef.IsInHourWindow(2f, 18f, 6f));
        Assert.False(PropDef.IsInHourWindow(12f, 18f, 6f));
    }
}
