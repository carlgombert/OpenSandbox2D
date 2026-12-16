using OpenSandbox2D.Aquarium;
using Xunit;

namespace OpenSandbox2D.Tests;

public sealed class AquariumTests
{
    private const float W = 464f;
    private const float H = 254f;
    private const float Dt = 1f / 60f;

    // ------------------------------------------------------------------ catalog
    [Fact]
    public void Catalog_LoadsTheThreeExhibits()
    {
        var cat = AquariumCatalog.LoadFromFile(ContentPath("aquarium.json"));
        Assert.True(cat.OffersMap("interior_aquarium"));
        Assert.False(cat.OffersMap("town_center"));
        Assert.True(cat.TryGetByProp("aq_panel_whale", out var whales));
        Assert.True(cat.TryGetByProp("aq_panel_shark", out var sharks));
        Assert.True(cat.TryGetByProp("aq_tank_octopus", out var octo));
        Assert.Equal("open_ocean", whales.Scene);
        Assert.Equal("reef", sharks.Scene);
        Assert.NotNull(octo.Octopus);
        Assert.Contains(sharks.Residents, r => r.Species == "great_white" && r.Count == 1);
        Assert.Contains(sharks.Residents, r => r.Species == "hammerhead" && r.Count >= 2);
        Assert.Contains(sharks.Residents, r => r.Species == "reef_shark" && r.Count >= 2);
        Assert.Contains(whales.Residents, r => r.Species == "humpback");
        Assert.False(cat.TryGetByProp("bench_concrete", out _));
    }

    [Fact]
    public void Catalog_EveryResidentSpeciesAndSpriteIsDefined()
    {
        var cat = AquariumCatalog.LoadFromFile(ContentPath("aquarium.json"));
        var sprites = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(ContentPath("aquarium.json")))!, "sprites");
        foreach (var e in cat.Exhibits)
        {
            foreach (var r in e.Residents)
                Assert.True(File.Exists(Path.Combine(sprites, cat.SpeciesOf(r.Species).Sprite + ".sprite.json")),
                    $"{e.Id}: sprite for {r.Species} missing");
            foreach (var d in e.Decor)
                Assert.True(File.Exists(Path.Combine(sprites, d.Sprite + ".sprite.json")), $"{e.Id}: decor {d.Sprite} missing");
        }

        Assert.False(string.IsNullOrWhiteSpace(cat.Text("leave")));
    }

    [Fact]
    public void Catalog_RejectsUnknownSpecies()
    {
        const string json = """
        { "species": { "a": { "sprite": "s", "en": "A" } },
          "exhibits": [ { "id": "x", "prop": "p", "name": {"en":"X"}, "title": {"en":"X"}, "residents": [ { "species": "zzz" } ] } ] }
        """;
        Assert.Throws<InvalidDataException>(() => AquariumCatalog.Parse(json));
    }

    [Fact]
    public void Catalog_RejectsUnknownFollow()
    {
        const string json = """{ "species": { "calf": { "sprite": "s", "en": "Calf", "follow": "mother" } }, "exhibits": [] }""";
        Assert.Throws<InvalidDataException>(() => AquariumCatalog.Parse(json));
    }

    // ------------------------------------------------------------------ tank sim
    private static SpeciesDef Sp(string id, SwimStyle style, float speed = 20f, float top = 0.2f, float bottom = 0.8f,
        bool skittish = false, string? follow = null, float spread = 24f, float swirl = 0f) =>
        new(id, "s", id, style, speed, 1.5f, top, bottom, 1, 0f, 0f, 1f, spread, swirl, follow, 0f, 0f, 0f, skittish);

    private static TankSim Tank(int seed, params TankResident[] residents) => new(W, H, residents, seed);

    private static TankResident R(SpeciesDef s, int count, float w, float h, params string[] names) =>
        new(s, count, names, new SwimmerSize(w, h));

    private static void Run(TankSim sim, float seconds, Action? each = null)
    {
        for (var t = 0f; t < seconds; t += Dt)
        {
            sim.Update(Dt);
            each?.Invoke();
        }
    }

    [Fact]
    public void Tank_KeepsEveryoneInside()
    {
        var sim = Tank(3,
            R(Sp("whale", SwimStyle.Patrol, 15f), 2, 136f, 48f),
            R(Sp("fish", SwimStyle.Hover, 26f, skittish: true), 8, 12f, 10f),
            R(Sp("school", SwimStyle.School, 26f, spread: 26f), 20, 6f, 4f));
        Run(sim, 180f, () =>
        {
            foreach (var s in sim.Swimmers)
            {
                Assert.InRange(s.Y, s.Height / 2f - 0.01f, H - s.Height / 2f + 0.01f);
                if (s.Species.Style == SwimStyle.Patrol)
                    Assert.InRange(s.X, -s.Width - 0.01f, W + s.Width + 0.01f);
                else
                    Assert.InRange(s.X, s.Width / 2f - 0.01f, W - s.Width / 2f + 0.01f);
            }
        });
    }

    [Fact]
    public void Tank_IsDeterministicForASeed()
    {
        TankSim Make() => Tank(42, R(Sp("a", SwimStyle.Patrol), 2, 60f, 20f), R(Sp("b", SwimStyle.Hover), 5, 10f, 8f));
        var a = Make();
        var b = Make();
        Run(a, 30f);
        Run(b, 30f);
        for (var i = 0; i < a.Swimmers.Count; i++)
        {
            Assert.Equal(a.Swimmers[i].X, b.Swimmers[i].X);
            Assert.Equal(a.Swimmers[i].Y, b.Swimmers[i].Y);
        }
    }

    [Fact]
    public void Tank_PatrolAnimalsCrossTheWholeTank()
    {
        var sim = Tank(7, R(Sp("whale", SwimStyle.Patrol, 15f), 1, 136f, 48f));
        var whale = sim.Swimmers[0];
        float min = float.MaxValue, max = float.MinValue;
        var turns = 0;
        var facing = whale.Facing;
        Run(sim, 240f, () =>
        {
            min = MathF.Min(min, whale.X);
            max = MathF.Max(max, whale.X);
            if (whale.Facing != facing)
            {
                turns++;
                facing = whale.Facing;
            }
        });
        Assert.True(max - min > W * 0.8f, $"whale only covered {max - min:0} px");
        Assert.True(turns >= 2, "whale never turned around");
    }

    [Fact]
    public void Tank_FacingFollowsVelocity()
    {
        var sim = Tank(11, R(Sp("fish", SwimStyle.Hover, 26f), 6, 12f, 10f));
        Run(sim, 20f, () =>
        {
            foreach (var s in sim.Swimmers)
            {
                if (s.Vx > 3f)
                    Assert.Equal(1, s.Facing);
                else if (s.Vx < -3f)
                    Assert.Equal(-1, s.Facing);
                Assert.InRange(s.Turn, 0f, 1f);
            }
        });
    }

    [Fact]
    public void Tank_CalfStaysWithItsMother()
    {
        var mom = Sp("mom", SwimStyle.Patrol, 15f);
        var calf = Sp("calf", SwimStyle.Patrol, 17f, follow: "mom");
        var sim = Tank(5, R(mom, 1, 136f, 48f, "Marta"), R(calf, 1, 70f, 26f, "Pip"));
        var m = sim.Swimmers[0];
        var c = sim.Swimmers[1];
        Assert.Equal("Pip · calf", c.LabelEn);
        var far = 0;
        var samples = 0;
        Run(sim, 120f, () =>
        {
            samples++;
            if (MathF.Abs(c.X - m.X) > m.Width * 1.5f)
                far++;
        });
        Assert.True(far < samples * 0.1f, $"calf strayed {far}/{samples} frames");
    }

    [Fact]
    public void Tank_SchoolsHoldTogether()
    {
        var sim = Tank(9, R(Sp("chromis", SwimStyle.School, 26f, spread: 26f), 24, 6f, 4f));
        Run(sim, 30f);
        Run(sim, 30f, () =>
        {
            var cx = sim.Swimmers.Average(s => s.X);
            var cy = sim.Swimmers.Average(s => s.Y);
            foreach (var s in sim.Swimmers)
                Assert.True(MathF.Abs(s.X - (float)cx) < 26f * 4f && MathF.Abs(s.Y - (float)cy) < 26f * 3f,
                    "a chromis wandered off from its school");
        });
    }

    [Fact]
    public void Tank_TapScattersSkittishFishButNotWhales()
    {
        var sim = Tank(13,
            R(Sp("fish", SwimStyle.Hover, 20f, 0.4f, 0.6f, skittish: true), 6, 12f, 10f),
            R(Sp("whale", SwimStyle.Patrol, 15f, 0.4f, 0.6f), 1, 136f, 48f));
        Run(sim, 5f);
        var fish = sim.Swimmers.First(s => s.Species.Skittish);
        var whale = sim.Swimmers.First(s => !s.Species.Skittish);
        // tap on the wall side so the fish has open water to bolt into
        var tapX = fish.X + (fish.X < W / 2f ? -8f : 8f);
        var tapY = fish.Y;
        var before = MathF.Abs(fish.X - tapX);
        var whaleV = whale.Vx;
        sim.Startle(tapX, tapY);
        Assert.True(fish.Fright > 0f);
        Assert.Equal(whaleV, whale.Vx);
        Run(sim, 0.5f);
        Assert.True(MathF.Abs(fish.X - tapX) > before + 10f, "the fish did not bolt away from the tap");
    }

    // ------------------------------------------------------------------ octopus
    private static OctopusSim Octo(int seed = 1) => new(W, H, H - 20f, W * 0.7f, W * 0.2f, seed);

    [Fact]
    public void Octopus_ArmsStayOnOrAboveTheSandAndKeepTheirLength()
    {
        var o = Octo();
        Run2(o, 200f, () =>
        {
            for (var a = 0; a < OctopusSim.Arms; a++)
            {
                for (var k = 1; k <= OctopusSim.Segments; k++)
                {
                    Assert.True(o.ArmY(a, k) <= o.FloorY + 0.01f, "arm under the sand");
                    var dx = o.ArmX(a, k) - o.ArmX(a, k - 1);
                    var dy = o.ArmY(a, k) - o.ArmY(a, k - 1);
                    var len = MathF.Sqrt(dx * dx + dy * dy);
                    Assert.True(len <= 52f / OctopusSim.Segments + 0.05f, $"arm segment stretched to {len}");
                }
            }

            Assert.InRange(o.X, 0f, W);
            Assert.InRange(o.Y, 0f, o.FloorY);
            Assert.InRange(o.Flush, 0f, 1f);
            Assert.InRange(o.Pose, 0f, 1f);
        });
    }

    [Fact]
    public void Octopus_GoesExploringAndComesHome()
    {
        var o = Octo(4);
        var moods = new HashSet<OctopusMood>();
        Run2(o, 240f, () => moods.Add(o.Mood));
        Assert.Contains(OctopusMood.Den, moods);
        Assert.Contains(OctopusMood.Crawl, moods);
        Assert.Contains(OctopusMood.Explore, moods);
        Assert.Contains(OctopusMood.Jet, moods);
    }

    [Fact]
    public void Octopus_TapNearbyInksAndJets_TapFarJustLooks()
    {
        var o = Octo(2);
        Run2(o, 1f);
        o.Startle(o.X - 300f, o.Y - 150f);
        Assert.NotEqual(OctopusMood.Jet, o.Mood);
        Assert.Empty(o.Ink);

        o.Startle(o.X + 20f, o.Y);
        Assert.Equal(OctopusMood.Jet, o.Mood);
        Assert.NotEmpty(o.Ink);
        Assert.Equal(1f, o.Flush);
        Run2(o, 8f);
        Assert.Empty(o.Ink);
    }

    [Fact]
    public void Octopus_IsPaleInTheDenAndRedWhenExcited()
    {
        var o = Octo(6);
        Run2(o, 3f);
        Assert.Equal(OctopusMood.Den, o.Mood);
        Assert.True(o.Flush < 0.3f);
        o.Startle(o.X, o.Y);
        Assert.True(o.Flush > 0.9f);
    }

    private static void Run2(OctopusSim o, float seconds, Action? each = null)
    {
        for (var t = 0f; t < seconds; t += Dt)
        {
            o.Update(Dt);
            each?.Invoke();
        }
    }

    private static string ContentPath(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var path = Path.Combine(dir.FullName, "content", "data", file);
            if (File.Exists(path))
                return path;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("repo root");
    }
}
