using OpenSandbox2D.Audio;
using OpenSandbox2D.Net;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Seasons;
using OpenSandbox2D.Weather;

namespace OpenSandbox2D.Tests;

public class WeatherTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("OpenSandbox2D.sln");
    }

    [Fact]
    public void WeatherCatalog_LoadsFromContentJson_AllKindsValid()
    {
        var path = Path.Combine(RepoRoot(), "content", "data", "weather.json");
        Assert.True(File.Exists(path));
        var catalog = WeatherCatalog.LoadFromFile(path);

        foreach (var kind in WeatherKinds.All)
        {
            var p = catalog[kind];
            Assert.Equal(kind, p.Kind);
            Assert.InRange(p.Cloud, 0f, 1f);
            Assert.InRange(p.Rain, 0f, 1f);
            Assert.InRange(p.Snow, 0f, 1f);
            Assert.InRange(p.Fog, 0f, 1f);
            Assert.True(p.MaxHours >= p.MinHours);
        }

        Assert.True(catalog[WeatherKind.Thunderstorm].StrikesPerMinute > 1f);
        Assert.True(catalog[WeatherKind.HeavyRain].Rain > catalog[WeatherKind.LightRain].Rain);
        Assert.True(catalog[WeatherKind.Fog].Fog >= 0.9f);
        Assert.True(catalog[WeatherKind.Snow].Snow >= 0.7f);
    }

    [Fact]
    public void WeatherSim_IsDeterministicForSameSeed()
    {
        var a = new WeatherSim(seed: 1337);
        var b = new WeatherSim(seed: 1337);
        var evA = new List<WeatherEvent>();
        var evB = new List<WeatherEvent>();

        for (var step = 0; step < 240; step++)
        {
            var day = 1 + step / 96;
            var hour = (step % 96) * 0.25f;
            evA.Clear();
            evB.Clear();
            a.Update(0.5f, 0.25f, day, hour, evA);
            b.Update(0.5f, 0.25f, day, hour, evB);
            Assert.Equal(a.Frame, b.Frame);
            Assert.Equal(evA, evB);
        }
    }

    [Fact]
    public void WeatherSim_TransitionsSmoothly_CloudsLeadRainAndLingerAfter()
    {
        var sim = new WeatherSim(seed: 42);
        var events = new List<WeatherEvent>();

        sim.Force(WeatherKind.Clear, instant: true, lockSpell: true);
        sim.Force(WeatherKind.HeavyRain, instant: false, lockSpell: true);

        // Midway into transition: clouds arrive ahead of rain.
        sim.Update(0.1f, 0.16f, 1, 12f, events);
        var rising = sim.Frame;
        Assert.InRange(rising.Blend, 0.2f, 0.6f);
        Assert.True(rising.Cloud > 0.5f, $"Expected clouds to lead in, got {rising.Cloud}");
        Assert.True(rising.Rain < 0.25f, $"Expected rain to lag in, got {rising.Rain}");

        // Complete transition into heavy rain.
        sim.Update(0.1f, 0.5f, 1, 12.5f, events);
        Assert.True(sim.Frame.Rain > 0.8f);

        // Transition back to clear: rain clears before clouds break.
        sim.Force(WeatherKind.Clear, instant: false, lockSpell: true);
        sim.Update(0.1f, 0.28f, 1, 13f, events);
        var clearing = sim.Frame;
        Assert.True(clearing.Rain < 0.25f, $"Expected rain to clear first, got {clearing.Rain}");
        Assert.True(clearing.Cloud > 0.5f, $"Expected clouds to linger, got {clearing.Cloud}");
    }

    [Fact]
    public void SeasonClimate_DrivesSeasonalWeatherOddsAndTemperature()
    {
        var cfg = CalendarConfig.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "seasons.json"));
        var day = 1;
        var hour = 14f;
        var cal = new GameCalendar(cfg, () => day, () => hour);
        var climate = new SeasonClimate(cal);

        cal.SetDate(Season.Summer, 5);
        var summer = climate.Sample(day, 15f);
        Assert.Equal("Summer", summer.Name);
        Assert.Equal(0f, summer.Odds.Snow);
        Assert.True(summer.Odds.Thunderstorm > 0f);
        Assert.True(summer.TemperatureC > 18f);

        cal.SetDate(Season.Winter, 5);
        var winter = climate.Sample(day, 5f);
        Assert.Equal("Winter", winter.Name);
        Assert.True(winter.Odds.Snow > winter.Odds.LightRain);
        Assert.True(winter.TemperatureC < 2f);

        // Cold temperature turns rain into snow and suppresses warm-weather thunderstorms.
        Assert.Equal(WeatherKind.Snow, WeatherSim.ForTemperature(WeatherKind.LightRain, -2f));
        Assert.Equal(WeatherKind.Snow, WeatherSim.ForTemperature(WeatherKind.HeavyRain, 0f));
        Assert.Equal(WeatherKind.Snow, WeatherSim.ForTemperature(WeatherKind.Thunderstorm, -1f));
        Assert.Equal(WeatherKind.LightRain, WeatherSim.ForTemperature(WeatherKind.Snow, 12f));
    }

    [Fact]
    public void WindModel_GustsRiseHoldFall_AndForeshortenY()
    {
        var wind = new WindModel(seed: 99);
        var maxGust = 0f;
        var sawCalmAfterGust = false;

        for (var i = 0; i < 600; i++)
        {
            wind.Update(0.05f, gustiness: 0.9f);
            if (wind.Gust > maxGust)
                maxGust = wind.Gust;
            if (maxGust > 0.3f && wind.Gust == 0f)
                sawCalmAfterGust = true;
        }

        Assert.True(maxGust > 0.35f, $"Expected gust peak > 0.35, got {maxGust}");
        Assert.True(sawCalmAfterGust, "Expected gust to decay back to 0");

        wind.Prevailing = 0f;
        var (vx, vy) = wind.Vector(baseSpeed: 0.8f);
        Assert.True(MathF.Abs(vx) > MathF.Abs(vy), "3/4 projection wind should read stronger across X than Y");
    }

    [Fact]
    public void Lightning_FlashesAndDelaysThunderByDistance()
    {
        var lightning = new Lightning(seed: 7);
        var events = new List<WeatherEvent>();

        lightning.Strike(distance: 0.5f, events);
        Assert.Single(events);
        Assert.Equal(WeatherEventKind.Lightning, events[0].Kind);
        Assert.True(lightning.Flash > 0.5f);

        var expectedDelay = Lightning.ThunderDelay(0.5f);
        Assert.True(Lightning.ThunderDelay(1f) > Lightning.ThunderDelay(0f));

        // Before delay: no thunder yet, flash decays.
        events.Clear();
        lightning.Update(expectedDelay * 0.5f, 0f, events);
        Assert.Empty(events);
        Assert.True(lightning.Flash < 0.05f);

        // Past delay: thunder event arrives.
        lightning.Update(expectedDelay * 0.6f, 0f, events);
        Assert.Single(events);
        Assert.Equal(WeatherEventKind.Thunder, events[0].Kind);
        Assert.Equal(0.5f, events[0].Distance, 0.001f);
    }

    [Fact]
    public void GroundWeather_BuildsAndDriesPuddles_AndAccumulatesAndMeltsSnow()
    {
        var g = new GroundWeather();

        // Heavy rain builds wetness rapidly and fills puddles.
        g.Advance(hours: 1.5f, rain: 0.9f, snow: 0f, cloud: 0.95f, wind: 0.4f, temperatureC: 15f);
        Assert.Equal(1f, g.Wetness, 0.01f);
        Assert.True(g.Puddles > 0.6f);
        Assert.Equal(0f, g.SnowCover);

        // Sunny dry afternoon dries wetness first, puddles linger then dry.
        var puddlesAfterRain = g.Puddles;
        g.Advance(hours: 1.0f, rain: 0f, snow: 0f, cloud: 0.05f, wind: 0.3f, temperatureC: 22f);
        Assert.True(g.Wetness < 0.2f);
        Assert.True(g.Puddles < puddlesAfterRain);

        // Freezing snow builds snow cover.
        g.Advance(hours: 2.0f, rain: 0f, snow: 0.8f, cloud: 0.9f, wind: 0.2f, temperatureC: -4f);
        Assert.True(g.SnowCover > 0.8f);

        // Warm sun melts snow and wets the ground.
        var snowPeak = g.SnowCover;
        g.Advance(hours: 1.0f, rain: 0f, snow: 0f, cloud: 0.1f, wind: 0.2f, temperatureC: 8f);
        Assert.True(g.SnowCover < snowPeak);
        Assert.True(g.Wetness > 0.05f);
    }

    [Fact]
    public void PuddleSites_AreDeterministic_AndRespectBlockedAndSurface()
    {
        WeatherSurface Surface(int x, int y) => x < 6 ? WeatherSurface.Hard : x < 10 ? WeatherSurface.Soft : WeatherSurface.Water;
        bool Blocked(int x, int y) => x == 2 && y == 2;

        var a = PuddleSites.Generate(14, 14, 16, Surface, Blocked, seed: 55);
        var b = PuddleSites.Generate(14, 14, 16, Surface, Blocked, seed: 55);
        Assert.Equal(a, b);
        Assert.NotEmpty(a);

        // Never on water or blocked tile.
        foreach (var p in a)
        {
            var tx = (int)(p.X / 16f);
            var ty = (int)(p.Y / 16f);
            Assert.True(tx < 10);
            Assert.False(tx == 2 && ty == 2);
            Assert.Equal(0, PuddleSites.StageFor(in p, 0f));
            Assert.Equal(p.MaxStage, PuddleSites.StageFor(in p, 1f));
        }
    }

    [Fact]
    public void WeatherGrade_DimsAndCoolsOutdoors_FlashesLightning_AndMufflesIndoors()
    {
        var noon = new LightingSample(1f, 1f, 0.98f, 1f, 1f, GradeParams.Neutral);
        var storm = WeatherFrame.Calm with { Kind = WeatherKind.Thunderstorm, Cloud = 1f, Rain = 1f };
        var graded = WeatherGrade.Apply(in noon, in storm, indoor: false);

        Assert.True(graded.Intensity < noon.Intensity * 0.75f);
        Assert.True(graded.Daylight < 0.55f, "Heavy storm should drop daylight below street-lamp threshold");
        Assert.True(graded.AmbientB >= graded.AmbientR);
        Assert.True(graded.Grade.Saturation < noon.Grade.Saturation);

        var flashed = WeatherGrade.Apply(in noon, storm with { Flash = 1f }, indoor: false);
        Assert.True(flashed.Intensity > graded.Intensity);

        var indoorRoom = new LightingSample(1f, 0.88f, 0.72f, 0.92f, 0.35f, GradeParams.Neutral);
        var indoorStorm = WeatherGrade.Apply(in indoorRoom, in storm, indoor: true);
        Assert.InRange(indoorStorm.Intensity, indoorRoom.Intensity * 0.90f, indoorRoom.Intensity);
        Assert.Equal(indoorRoom.Daylight, indoorStorm.Daylight);
    }

    [Fact]
    public void FoliageSway_ClassifiesPropsAndBoundsOffsets()
    {
        Assert.Equal(FoliageSway.Kind.Tree, FoliageSway.Classify("tree_oak"));
        Assert.Equal(FoliageSway.Kind.Shrub, FoliageSway.Classify("bush_round"));
        Assert.Equal(FoliageSway.Kind.None, FoliageSway.Classify("bld_home"));

        Assert.Equal(0, FoliageSway.SwayPixels(FoliageSway.Kind.Tree, 100f, 100f, windX: 0f, gust: 0f, timeSeconds: 1f));

        var sawNonZero = false;
        for (var i = 0; i < 40; i++)
        {
            var treePx = FoliageSway.SwayPixels(FoliageSway.Kind.Tree, 120f, 80f, windX: 1.2f, gust: 0.8f, timeSeconds: i * 0.1f);
            var shrubPx = FoliageSway.SwayPixels(FoliageSway.Kind.Shrub, 120f, 80f, windX: 1.2f, gust: 0.8f, timeSeconds: i * 0.1f);
            Assert.InRange(treePx, -2, 2);
            Assert.InRange(shrubPx, -1, 1);
            if (treePx != 0)
                sawNonZero = true;
        }

        Assert.True(sawNonZero);
    }

    [Fact]
    public void AmbientPlanner_MixesRainAndWindOutdoors_AndMufflesIndoors()
    {
        var targets = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        AmbientPlanner.ComputeTargets(new AmbientContext("town_center", 12f, 0f, false, false, false,
            WeatherRain: 0.9f, WeatherWind: 0.85f, WeatherGust: 0.6f), targets);
        Assert.True(targets[AmbientPlanner.RainHeavy] > 0.7f);
        Assert.True(targets[AmbientPlanner.Wind] > 0.5f);
        Assert.Equal(0f, targets[AmbientPlanner.RainIndoor]);

        AmbientPlanner.ComputeTargets(new AmbientContext("interior_home", 12f, 0f, false, false, false,
            WeatherRain: 0.9f, WeatherWind: 0.85f, WeatherGust: 0.6f), targets);
        Assert.Equal(0f, targets[AmbientPlanner.RainLight]);
        Assert.Equal(0f, targets[AmbientPlanner.RainHeavy]);
        Assert.True(targets[AmbientPlanner.RainIndoor] > 0.7f);
        Assert.True(targets[AmbientPlanner.Wind] < 0.25f);
    }

    [Fact]
    public void WeatherSnapshotMessage_RoundTripsThroughNetCodec_AndSyncsGuest()
    {
        var host = new WeatherSim(seed: 101);
        var hostEvents = new List<WeatherEvent>();
        host.Force(WeatherKind.Thunderstorm, instant: true, lockSpell: true);
        host.Update(1.0f, 0.1f, 1, 16f, hostEvents);
        host.Strike(0.25f, hostEvents);

        var msg = Game1.ToNetWeather(host.Snapshot());
        var bytes = NetCodec.Encode(msg);
        var decoded = Assert.IsType<WeatherSnapshotMessage>(NetCodec.Decode(bytes));
        Assert.Equal(msg, decoded);

        var guest = new WeatherSim(seed: 999) { Authoritative = false };
        var guestEvents = new List<WeatherEvent>();
        guest.ApplySnapshot(Game1.FromNetWeather(decoded));
        guest.Update(0.5f, 0f, 1, 16f, guestEvents);
        // First snapshot adopts existing strike serial without re-flashing an old bolt.
        Assert.Empty(guestEvents);
        Assert.Equal(WeatherKind.Thunderstorm, guest.Frame.Kind);
        Assert.True(guest.Frame.Rain > 0.8f);

        // Subsequent new strike on host replays on guest.
        hostEvents.Clear();
        host.Strike(0.3f, hostEvents);
        guest.ApplySnapshot(host.Snapshot());
        guest.Update(0.05f, 0f, 1, 16f, guestEvents);
        Assert.Contains(guestEvents, e => e.Kind == WeatherEventKind.Lightning);
    }
}
