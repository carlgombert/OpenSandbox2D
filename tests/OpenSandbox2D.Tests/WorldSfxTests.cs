using OpenSandbox2D.Audio;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Tests;

public class WorldSfxTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("OpenSandbox2D.sln");
    }

    [Fact]
    public void SfxCatalog_ContainsEveryWorldFeelRecipe_AndRendersCleanly()
    {
        var recipes = SfxRecipe.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "sfx.json"));
        foreach (var id in WorldSfx.AllIds)
        {
            Assert.True(recipes.TryGetValue(id, out var recipe), $"Missing recipe '{id}' in sfx.json");
            var pcm = SfxSynth.Render(recipe!);
            Assert.True(pcm.Length > SfxSynth.SampleRate * 0.04, id);
            var peak = pcm.Max(v => Math.Abs((int)v));
            Assert.InRange(peak, (int)(short.MaxValue * recipe!.Volume * 0.9f), short.MaxValue);
            Assert.True(Math.Abs((int)pcm[^1]) < 200, $"{id} ends with a click");
        }
    }

    [Fact]
    public void SfxSynth_LongAttack_RampsUpGradually()
    {
        var sharp = new SfxRecipe { Id = "a", Duration = 0.1f, Volume = 0.8f, ToneAmp = 1f, ToneStart = 400f, ToneEnd = 400f, ToneDecay = 5f, Attack = 0.0008f };
        var soft = new SfxRecipe { Id = "b", Duration = 0.1f, Volume = 0.8f, ToneAmp = 1f, ToneStart = 400f, ToneEnd = 400f, ToneDecay = 5f, Attack = 0.03f };
        var sharpPcm = SfxSynth.Render(sharp);
        var softPcm = SfxSynth.Render(soft);

        // First 5ms should have noticeably lower energy under a 30ms attack.
        var samples = (int)(0.005f * SfxSynth.SampleRate);
        var sharpEarly = sharpPcm.Take(samples).Max(v => Math.Abs((int)v));
        var softEarly = softPcm.Take(samples).Max(v => Math.Abs((int)v));
        Assert.True(softEarly < sharpEarly * 0.4f, $"Expected soft early peak ({softEarly}) << sharp ({sharpEarly})");
    }

    [Fact]
    public void SfxSynth_RepeatPitchStep_ModulatesRepeatFrequency()
    {
        var flat = new SfxRecipe
        {
            Id = "flat", Duration = 0.1f, Volume = 0.5f, RingAmp = 1f, RingFreq = 1000f, RingDecay = 20f,
            Repeats = 1, RepeatDelay = 0.06f, RepeatPitchStep = 1f
        };
        var stepped = new SfxRecipe
        {
            Id = "step", Duration = 0.1f, Volume = 0.5f, RingAmp = 1f, RingFreq = 1000f, RingDecay = 20f,
            Repeats = 1, RepeatDelay = 0.06f, RepeatPitchStep = 1.5f
        };

        var a = SfxSynth.Render(flat);
        var b = SfxSynth.Render(stepped);
        Assert.Equal(a.Length, b.Length);
        Assert.NotEqual(a, b);
    }

    [Theory]
    [InlineData("plaza", false, WorldSfx.StepStone)]
    [InlineData("asphalt", false, WorldSfx.StepStone)]
    [InlineData("factory", false, WorldSfx.StepStone)]
    [InlineData("woodfloor", false, WorldSfx.StepWood)]
    [InlineData("parquet", false, WorldSfx.StepWood)]
    [InlineData("dock", false, WorldSfx.StepWood)]
    [InlineData("grass", false, WorldSfx.StepGrass)]
    [InlineData("tallgrass", false, WorldSfx.StepGrass)]
    [InlineData("gravel", false, WorldSfx.StepGravel)]
    [InlineData("dirt", false, WorldSfx.StepGravel)]
    [InlineData("sand", false, WorldSfx.StepGravel)]
    [InlineData("carpet", false, WorldSfx.StepCarpet)]
    [InlineData("mud", false, WorldSfx.StepMud)]
    [InlineData("woodfloor", true, WorldSfx.StepCarpet)]
    [InlineData(null, false, WorldSfx.StepStone)]
    public void FootstepTracker_MapsSurfaceAndRugOverride(string? tileKey, bool onRug, string expected)
    {
        Assert.Equal(expected, FootstepTracker.SurfaceFor(tileKey, onRug));
    }

    [Fact]
    public void FootstepTracker_FiresOnPlantFrames_WithAlternatingPitch()
    {
        var tracker = new FootstepTracker();
        var anim = 0f;
        var frame = 0;
        var steps = new List<(string Id, float Pitch)>();

        // Walk for 1 full second (~4 steps at 0.12s per walk frame).
        for (var i = 0; i < 60; i++)
        {
            WalkAnim.Step(true, 1f / 60f, ref anim, ref frame);
            var step = tracker.Update(true, frame, "woodfloor");
            if (step is { } s)
                steps.Add((s.SfxId, s.Pitch));
        }

        Assert.Equal(4, steps.Count);
        Assert.All(steps, s => Assert.Equal(WorldSfx.StepWood, s.Id));
        Assert.True(steps[0].Pitch < 0f);
        Assert.True(steps[1].Pitch > 0f);
        Assert.True(steps[2].Pitch < 0f);
        Assert.True(steps[3].Pitch > 0f);

        // Idle produces no footsteps and resets cleanly.
        Assert.Null(tracker.Update(false, 0, "woodfloor"));
        var next = tracker.Update(true, 1, "grass");
        Assert.NotNull(next);
        Assert.Equal(WorldSfx.StepGrass, next!.Value.SfxId);
    }

    [Fact]
    public void VoicePitch_IsDeterministic_Bounded_AndDistinct()
    {
        var nina = WorldSfx.VoicePitch("Babushka Nina");
        var ivan = WorldSfx.VoicePitch("Shopkeeper Ivan");
        var olga = WorldSfx.VoicePitch("Bartender Olga");

        Assert.Equal(nina, WorldSfx.VoicePitch("babushka nina"));
        Assert.InRange(nina, -0.22f, 0.22f);
        Assert.InRange(ivan, -0.22f, 0.22f);
        Assert.InRange(olga, -0.22f, 0.22f);
        Assert.True(nina != ivan || ivan != olga);
        Assert.Equal(0f, WorldSfx.VoicePitch(null));
    }

    [Fact]
    public void FoleySynth_FootstepVariants_DifferPerSeed_AndAreDeterministic()
    {
        var recipes = SfxRecipe.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "sfx.json"));
        var stone = recipes[WorldSfx.StepStone];
        Assert.Equal("footstep_stone", stone.Foley);
        Assert.True(stone.Variants >= 3);

        var a1 = SfxSynth.Render(stone);
        var a2 = SfxSynth.Render(stone);
        var b = SfxSynth.Render(stone.WithSeed(stone.Seed + 131));
        Assert.Equal(a1, a2);
        Assert.NotEqual(a1, b);
    }
}
