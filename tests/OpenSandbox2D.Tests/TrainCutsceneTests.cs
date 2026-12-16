using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Travel;

namespace OpenSandbox2D.Tests;

public class TrainCutsceneTests
{
    private static StationCatalog LoadStations()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var path = Path.Combine(dir.FullName, "content", "data", "stations.json");
            if (File.Exists(path))
                return StationCatalog.LoadFromFile(path);
            dir = dir.Parent;
        }

        throw new InvalidOperationException("stations.json not found.");
    }

    [Fact]
    public void CentralToBeach_LeavesTownCenterEastAndArrivesAtBeach()
    {
        var catalog = LoadStations();
        Assert.True(catalog.TryGet("central", out var central));
        Assert.True(catalog.TryGet("beach", out var beach));

        var script = TrainCutsceneBuilder.Build(central, beach);
        var runner = new CutsceneRunner();
        runner.Start(script);

        var maps = new List<CutsceneMapEvent>();
        var sfx = new List<string>();
        bool sawOriginTrain = false;
        bool sawDestBanner = false;
        float? locoStartOrigin = null;
        float? locoLaterOrigin = null;

        // Step through the entire cutscene at 60Hz and collect observations.
        for (var frame = 0; frame < 60 * 20 && runner.Active; frame++)
        {
            runner.Advance(1f / 60f);
            foreach (var ev in runner.DrainEvents())
            {
                if (ev is CutsceneMapEvent m)
                    maps.Add(m);
                else if (ev is CutsceneSfxEvent s)
                    sfx.Add(s.SfxId);
            }

            if (maps.Count == 1 && runner.Props.Count == 3)
            {
                sawOriginTrain = true;
                var loco = runner.Props[0];
                Assert.Equal(TrainCutsceneBuilder.LocoEastSprite, loco.SpriteId);
                locoStartOrigin ??= loco.TileX;
                locoLaterOrigin = loco.TileX;
            }

            if (maps.Count == 2 && runner.BannerTitle is { } b && b.Contains("BEACH"))
                sawDestBanner = true;
        }

        Assert.True(runner.Finished);
        Assert.Equal(2, maps.Count);
        Assert.Equal("town_center", maps[0].MapId);
        Assert.Equal("beach", maps[1].MapId);
        Assert.Equal(beach.ArriveX, maps[1].SpawnX);
        Assert.Equal(beach.ArriveY, maps[1].SpawnY);

        Assert.True(sawOriginTrain);
        Assert.True(locoLaterOrigin > locoStartOrigin + 15f, "Train should accelerate east out of Central.");
        Assert.True(sawDestBanner);
        Assert.Contains("train_horn", sfx);
        Assert.Contains("train_chug", sfx);
        Assert.Contains("train_brake", sfx);
    }

    [Fact]
    public void TerminusToCentral_LeavesWestAwayFromBuffersAndArrivesAtCentralPlatform()
    {
        var catalog = LoadStations();
        Assert.True(catalog.TryGet("terminus", out var terminus));
        Assert.True(catalog.TryGet("central", out var central));

        var script = TrainCutsceneBuilder.Build(terminus, central);
        var runner = new CutsceneRunner();
        runner.Start(script);

        var maps = new List<CutsceneMapEvent>();
        float? locoStart = null;
        float? locoMin = null;
        string? locoSprite = null;

        for (var frame = 0; frame < 60 * 20 && runner.Active; frame++)
        {
            runner.Advance(1f / 60f);
            foreach (var ev in runner.DrainEvents())
            {
                if (ev is CutsceneMapEvent m)
                    maps.Add(m);
            }

            if (maps.Count == 1 && runner.Props.Count > 0)
            {
                var loco = runner.Props[0];
                locoSprite = loco.SpriteId;
                locoStart ??= loco.TileX;
                locoMin = locoMin.HasValue ? Math.Min(locoMin.Value, loco.TileX) : loco.TileX;
            }
        }

        Assert.True(runner.Finished);
        Assert.Equal(TrainCutsceneBuilder.LocoWestSprite, locoSprite);
        Assert.True(locoMin < locoStart - 15f, "Train should depart west away from Terminus buffer stops.");
        Assert.Equal(2, maps.Count);
        Assert.Equal("terminus", maps[0].MapId);
        Assert.Equal("town_center", maps[1].MapId);
        Assert.Equal(central.ArriveX, maps[1].SpawnX);
        Assert.Equal(central.ArriveY, maps[1].SpawnY);
    }

    [Fact]
    public void SkippingTrainCutscene_StillLandsAtDestination()
    {
        var catalog = LoadStations();
        Assert.True(catalog.TryGet("farm", out var farm));
        Assert.True(catalog.TryGet("pressworks", out var pressworks));

        var runner = new CutsceneRunner();
        runner.Start(TrainCutsceneBuilder.Build(farm, pressworks));
        runner.AdvanceFixed(0.5f);
        runner.DrainEvents();

        runner.Advance(0.016f, skipPressed: true);
        Assert.True(runner.Finished);
        var events = runner.DrainEvents();
        Assert.Contains(events, e => e is CutsceneMapEvent { MapId: "pressworks", SpawnX: 13, SpawnY: 9 });
    }
}
