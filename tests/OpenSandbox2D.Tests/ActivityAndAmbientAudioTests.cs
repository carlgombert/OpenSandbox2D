using OpenSandbox2D.Audio;

namespace OpenSandbox2D.Tests;

public class ActivityAndAmbientAudioTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("OpenSandbox2D.sln");
    }

    [Fact]
    public void SfxCatalog_ContainsEveryActivityRecipe_AndRendersCleanly()
    {
        var recipes = SfxRecipe.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "sfx.json"));
        foreach (var id in ActivitySfx.AllIds)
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
    public void AmbientCatalog_ContainsEveryBed_RendersSeamlesslyAndDeterministically()
    {
        var recipes = AmbientRecipe.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "ambient.json"));
        foreach (var id in AmbientPlanner.AllIds)
        {
            Assert.True(recipes.TryGetValue(id, out var recipe), $"Missing ambient recipe '{id}' in ambient.json");
            var pcm = AmbientSynth.Render(recipe!);
            var pcm2 = AmbientSynth.Render(recipe!);
            Assert.Equal(pcm, pcm2);
            Assert.True(pcm.Length >= AmbientSynth.SampleRate * 2, id);

            var peak = pcm.Max(v => Math.Abs((int)v));
            Assert.InRange(peak, (int)(short.MaxValue * recipe!.Volume * 0.9f), short.MaxValue);

            // Loop wrap discontinuity must stay tiny so the loop never clicks.
            var seamJump = Math.Abs((int)pcm[0] - (int)pcm[^1]);
            Assert.True(seamJump < 600, $"{id} loop seam jump too large: {seamJump}");
        }
    }

    [Fact]
    public void AmbientPlanner_NightFactor_SmoothAtDuskAndDawn()
    {
        Assert.Equal(0f, AmbientPlanner.NightFactor(12f), 0.0001f);
        Assert.Equal(1f, AmbientPlanner.NightFactor(0f), 0.0001f);
        Assert.Equal(1f, AmbientPlanner.NightFactor(23f), 0.0001f);
        Assert.InRange(AmbientPlanner.NightFactor(20.25f), 0.2f, 0.8f);
        Assert.InRange(AmbientPlanner.NightFactor(5.25f), 0.2f, 0.8f);
    }

    [Fact]
    public void AmbientPlanner_SelectsExpectedBedsPerEnvironment()
    {
        var targets = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        // Outdoor day near river
        AmbientPlanner.ComputeTargets(new AmbientContext("town_center", 13f, 0.8f, false, false, false), targets);
        Assert.True(targets[AmbientPlanner.TownDay] > 0.7f);
        Assert.Equal(0f, targets[AmbientPlanner.TownNight]);
        Assert.Equal(0.8f, targets[AmbientPlanner.Water], 0.001f);
        Assert.Equal(0f, targets[AmbientPlanner.Interior]);

        // Beach always carries surf even far from tile edge
        AmbientPlanner.ComputeTargets(new AmbientContext("beach", 14f, 0f, false, false, false), targets);
        Assert.True(targets[AmbientPlanner.Water] >= 0.55f);

        // Bar uses bar bed exclusively
        AmbientPlanner.ComputeTargets(new AmbientContext("interior_bar", 22f, 0f, false, false, false), targets);
        Assert.Equal(1f, targets[AmbientPlanner.Bar]);
        Assert.Equal(0f, targets[AmbientPlanner.TownNight]);
        Assert.Equal(0f, targets[AmbientPlanner.Interior]);

        // Factory swells when the conveyor belt is running
        AmbientPlanner.ComputeTargets(new AmbientContext("interior_pressworks_factory", 10f, 0f, false, false, false), targets);
        var idleFactory = targets[AmbientPlanner.Factory];
        AmbientPlanner.ComputeTargets(new AmbientContext("interior_pressworks_factory", 10f, 0f, false, false, true), targets);
        Assert.True(targets[AmbientPlanner.Factory] > idleFactory);

        // Apartment uses quiet interior room tone and ducks on pause
        AmbientPlanner.ComputeTargets(new AmbientContext("interior_home", 10f, 0f, false, false, false), targets);
        var unpaused = targets[AmbientPlanner.Interior];
        AmbientPlanner.ComputeTargets(new AmbientContext("interior_home", 10f, 0f, false, true, false), targets);
        Assert.True(targets[AmbientPlanner.Interior] < unpaused * 0.5f);

        // Title screen plays moody dusk breeze
        AmbientPlanner.ComputeTargets(new AmbientContext(null, 12f, 0f, true, false, false), targets);
        Assert.True(targets[AmbientPlanner.TownNight] > 0.3f);
    }

    [Fact]
    public void AmbientPlanner_CrossfadesSmoothly()
    {
        var planner = new AmbientPlanner();
        var day = new AmbientContext("town_center", 12f, 0f, false, false, false);
        planner.Update(in day, 0.25f);
        Assert.InRange(planner.LevelOf(AmbientPlanner.TownDay), 0.1f, 0.5f);

        for (var i = 0; i < 20; i++)
            planner.Update(in day, 0.1f);
        Assert.True(planner.LevelOf(AmbientPlanner.TownDay) > 0.85f);

        // Entering bar crossfades out town and fades in bar.
        var bar = new AmbientContext("interior_bar", 12f, 0f, false, false, false);
        planner.Update(in bar, 0.5f);
        Assert.True(planner.LevelOf(AmbientPlanner.TownDay) < 0.7f);
        Assert.True(planner.LevelOf(AmbientPlanner.Bar) > 0.3f);
    }

    [Fact]
    public void WaterProximity_DecaysSmoothlyWithDistance()
    {
        bool IsWater(int x, int y) => x == 10 && y == 10;

        var adjacent = AmbientPlanner.WaterProximity(9, 10, 20, 20, IsWater, radius: 8);
        var mid = AmbientPlanner.WaterProximity(6, 10, 20, 20, IsWater, radius: 8);
        var far = AmbientPlanner.WaterProximity(0, 10, 20, 20, IsWater, radius: 8);

        Assert.Equal(1f, adjacent, 0.001f);
        Assert.InRange(mid, 0.15f, 0.6f);
        Assert.Equal(0f, far, 0.001f);
    }
}
