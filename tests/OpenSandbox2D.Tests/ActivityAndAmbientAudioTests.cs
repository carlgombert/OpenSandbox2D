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

    [Fact]
    public void NightAmbientWavFiles_ExistParseCleanly_AndAreBalanced()
    {
        var contentDir = Path.Combine(RepoRoot(), "content");
        var loops = new[] { "audio/ambient/night_crickets.wav", "audio/ambient/night_frogs.wav" };
        var oneshots = new[] { "audio/ambient/night_owl_1.wav", "audio/ambient/night_owl_2.wav" };

        foreach (var rel in loops.Concat(oneshots))
        {
            var path = Path.Combine(contentDir, rel);
            Assert.True(File.Exists(path), $"Missing night ambient file: {rel}");
            var bytes = File.ReadAllBytes(path);
            var pcm = WavPcm.Parse(bytes, rel);
            Assert.Equal(2, pcm.BlockAlign);
            Assert.True(pcm.DurationSeconds >= 2.5f, $"{rel} too short");

            var sampleCount = pcm.DataLength / 2;
            double sumSq = 0;
            var peak = 0;
            short first = 0, last = 0;
            for (var i = 0; i < sampleCount; i++)
            {
                var s = BitConverter.ToInt16(bytes, pcm.DataOffset + i * 2);
                if (i == 0) first = s;
                if (i == sampleCount - 1) last = s;
                var a = Math.Abs((int)s);
                if (a > peak) peak = a;
                sumSq += (s / 32768.0) * (s / 32768.0);
            }

            var rms = Math.Sqrt(sumSq / sampleCount);
            Assert.InRange(rms, 0.01, 0.12); // balanced cozy level: audible, never loud or clipping
            Assert.True(peak < 16000, $"{rel} peak too loud: {peak}");
            if (loops.Contains(rel))
                Assert.True(Math.Abs(first - last) < 700, $"{rel} loop seam jump too large: {Math.Abs(first - last)}");
        }
    }

    [Fact]
    public void NightAmbience_SwingsInAtDusk_RespectsWinterAndRain_AndSchedulesOwls()
    {
        var targets = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        // Evening/dusk outdoors (non-winter): crickets & night air swell in.
        Assert.True(AmbientPlanner.NightFactor(19f) > 0.1f);
        AmbientPlanner.ComputeTargets(new AmbientContext("town_center", 21f, 0.7f, false, false, false, IsWinter: false), targets);
        Assert.InRange(targets[AmbientPlanner.NightCrickets], 0.35f, 0.55f);
        Assert.InRange(targets[AmbientPlanner.NightFrogs], 0.15f, 0.45f);

        // Heavy rain ducks crickets & frogs strongly.
        AmbientPlanner.ComputeTargets(new AmbientContext("town_center", 21f, 0.7f, false, false, false, WeatherRain: 0.9f, IsWinter: false), targets);
        Assert.True(targets[AmbientPlanner.NightCrickets] < 0.2f);
        Assert.True(targets[AmbientPlanner.NightFrogs] < 0.2f);

        // Winter nights keep quiet night breeze, zero crickets or frogs.
        AmbientPlanner.ComputeTargets(new AmbientContext("town_center", 22f, 0.7f, false, false, false, IsWinter: true), targets);
        Assert.Equal(0f, targets[AmbientPlanner.NightCrickets]);
        Assert.Equal(0f, targets[AmbientPlanner.NightFrogs]);
        Assert.InRange(targets[AmbientPlanner.TownNight], 0.45f, 0.65f);

        // Indoors: no night wildlife at all.
        AmbientPlanner.ComputeTargets(new AmbientContext("interior_home", 22f, 0f, false, false, false, IsWinter: false), targets);
        Assert.Equal(0f, targets[AmbientPlanner.NightCrickets]);
        Assert.Equal(0f, targets[AmbientPlanner.NightFrogs]);
        Assert.Equal(1f, targets[AmbientPlanner.Interior]);

        // Arena: every bed silent, even at night in a storm.
        AmbientPlanner.ComputeTargets(new AmbientContext("arena_yard", 22f, 0.7f, false, false, false,
            WeatherRain: 0.8f, WeatherWind: 1.2f, InArena: true), targets);
        Assert.All(targets.Values, v => Assert.Equal(0f, v));

        // Distant owl planner: silent by day, calls organically at night, silent in rain.
        var owls = new NightWildlifePlanner(variants: 2, rng: new Random(42));
        var dayCtx = new AmbientContext("town_center", 12f, 0f, false, false, false);
        for (var i = 0; i < 60; i++)
            Assert.Null(owls.Update(in dayCtx, 1f));

        var nightCtx = new AmbientContext("town_center", 22f, 0f, false, false, false);
        NightCall? fired = null;
        for (var i = 0; i < 45 && fired is null; i++)
            fired = owls.Update(in nightCtx, 1f);
        Assert.NotNull(fired);
        Assert.InRange(fired!.Value.VariantIndex, 0, 1);
        Assert.InRange(fired.Value.Volume, 0.1f, 0.35f);

        // No owls indoors or in the Arena.
        var quiet = new NightWildlifePlanner(variants: 2, rng: new Random(7));
        var inside = new AmbientContext("interior_home", 22f, 0f, false, false, false);
        var arena = new AmbientContext("arena_yard", 22f, 0f, false, false, false, InArena: true);
        for (var i = 0; i < 200; i++)
        {
            Assert.Null(quiet.Update(in inside, 1f));
            Assert.Null(quiet.Update(in arena, 1f));
        }
    }
}
