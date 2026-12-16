using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Story;
using OpenSandbox2D.Travel;

namespace OpenSandbox2D.Tests;

public class ExpressLineTests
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

    private static StationDef S(StationCatalog c, string id)
    {
        Assert.True(c.TryGet(id, out var s));
        return s;
    }

    private static StationCatalog TwoLines() => new(
        new[]
        {
            new StationDef("hub", "", "Hub", "m", 1, 1, 1, 2, lines: new[] { "local", "fast" }),
            new StationDef("near", "", "Near", "m", 3, 1, 3, 2),
            new StationDef("far", "", "Far", "m", 5, 1, 5, 2, lines: new[] { "fast" })
        },
        ticketPrice: 15,
        rideSeconds: 2f,
        lines: new[] { TrainLine.Local, new TrainLine("fast", "Fast", "express", 60) },
        trains: new[] { new TrainDef("express", "The Express", "le", "lw", "c", 4, 124, 112, -11, -46, 0f) });

    [Fact]
    public void DestinationsFrom_OnlyReachesStationsOnASharedLine()
    {
        var c = TwoLines();
        Assert.Equal(new[] { "near", "far" }, c.DestinationsFrom("hub").Select(s => s.Id));
        Assert.Equal(new[] { "hub" }, c.DestinationsFrom("near").Select(s => s.Id));
        Assert.Equal(new[] { "hub" }, c.DestinationsFrom("far").Select(s => s.Id));
    }

    [Fact]
    public void FareBetween_UsesTheLineFareOrTheDefaultPrice()
    {
        var c = TwoLines();
        Assert.Equal(15, c.FareBetween(S(c, "hub"), S(c, "near")));
        Assert.Equal(60, c.FareBetween(S(c, "hub"), S(c, "far")));
        Assert.Equal("fast", c.LineBetween(S(c, "far"), S(c, "hub"))!.Id);
        Assert.Null(c.LineBetween(S(c, "near"), S(c, "far")));
    }

    [Fact]
    public void TryBuy_ChargesTheExpressFareAndRefusesUnlinkedStations()
    {
        var c = TwoLines();
        var wallet = new Wallet(100);
        Assert.True(TicketPurchase.TryBuy(c, wallet, "hub", "far", out _));
        Assert.Equal(40, wallet.Balance);
        Assert.False(TicketPurchase.TryBuy(c, wallet, "near", "far", out _));
        Assert.Equal(40, wallet.Balance);
    }

    private sealed class Flags : IStoryState
    {
        private readonly HashSet<string> _flags;
        public Flags(params string[] flags) => _flags = new(flags, StringComparer.OrdinalIgnoreCase);
        public bool HasFlag(string flag) => _flags.Contains(flag);
        public void SetFlag(string flag) => _flags.Add(flag);
        public void ClearFlag(string flag) => _flags.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => false;
        public string MapId => "terminus";
        public int Day => 1;
        public float Hour => 8f;
        public bool IsNpcDead(string npcId) => false;
    }

    private static Func<TrainLine, bool> Open(IStoryState s) => line => line.Requires.Evaluate(s);

    [Fact]
    public void RealData_MoscowOnlyConnectsToTheTerminus()
    {
        var c = LoadStations();
        Assert.Equal(new[] { "terminus" }, c.DestinationsFrom("moscow").Select(s => s.Id));
        Assert.Contains(c.DestinationsFrom("terminus"), s => s.Id == "moscow");
        Assert.DoesNotContain(c.DestinationsFrom("central"), s => s.Id == "moscow");
        Assert.DoesNotContain(c.DestinationsFrom("beach"), s => s.Id == "moscow");
        Assert.Equal("express", c.TrainBetween(S(c, "terminus"), S(c, "moscow")).Id);
        Assert.Equal(TrainDef.Local.Id, c.TrainBetween(S(c, "terminus"), S(c, "central")).Id);
        Assert.True(c.FareBetween(S(c, "terminus"), S(c, "moscow")) > c.FareBetween(S(c, "central"), S(c, "beach")));
    }

    [Fact]
    public void RealData_StoryGatesTheExpress()
    {
        var c = LoadStations();
        bool Reaches(IStoryState s) => c.DestinationsFrom("terminus", Open(s)).Any(d => d.Id == "moscow");
        Func<StationDef, bool> StationOpen(IStoryState s) => st => st.Requires.Evaluate(s);

        Assert.True(Reaches(new Flags()), "A game with no story progress (free play) has the Express.");
        Assert.False(Reaches(new Flags("prologue_done")), "Story: no Express before the cut-off will discovery.");
        Assert.True(Reaches(new Flags("prologue_done", "will_moscow_discovered")), "Story: the cut-off will unlocks the Express.");
        Assert.False(Reaches(new Flags("prologue_done", "will_moscow_discovered", "moscow_blockade")), "Blockade: no way home.");
        Assert.Empty(c.DestinationsFrom("moscow", Open(new Flags("prologue_done", "will_moscow_discovered", "moscow_blockade"))));
        Assert.Contains(c.DestinationsFrom("terminus", Open(new Flags("prologue_done"))), d => d.Id == "central");

        // Outer local stops require train_finalized in Story mode, while Free Play keeps them open.
        var preCoal = c.DestinationsFrom("central", Open(new Flags("prologue_done")), StationOpen(new Flags("prologue_done")));
        Assert.Equal(new[] { "pressworks" }, preCoal.Select(d => d.Id));
        var postCoal = c.DestinationsFrom("central", Open(new Flags("prologue_done", "train_finalized")), StationOpen(new Flags("prologue_done", "train_finalized")));
        Assert.Contains(postCoal, d => d.Id == "beach");
        Assert.Contains(postCoal, d => d.Id == "terminus");
        var freePlay = c.DestinationsFrom("central", Open(new Flags()), StationOpen(new Flags()));
        Assert.Contains(freePlay, d => d.Id == "beach");
    }

    [Fact]
    public void ExpressCutscene_RunsTheExpressConsistAndArrivesOnTheMoscowPlatform()
    {
        var c = LoadStations();
        Assert.True(c.TryGet("terminus", out var terminus));
        Assert.True(c.TryGet("moscow", out var moscow));
        var train = c.TrainBetween(terminus, moscow);

        var runner = new CutsceneRunner();
        runner.Start(TrainCutsceneBuilder.Build(terminus, moscow, train));
        var maps = new List<CutsceneMapEvent>();
        var sprites = new HashSet<string>();
        var maxProps = 0;
        for (var frame = 0; frame < 60 * 30 && runner.Active; frame++)
        {
            runner.Advance(1f / 60f);
            foreach (var ev in runner.DrainEvents())
                if (ev is CutsceneMapEvent m)
                    maps.Add(m);
            maxProps = Math.Max(maxProps, runner.Props.Count);
            foreach (var p in runner.Props)
                sprites.Add(p.SpriteId);
        }

        Assert.True(runner.Finished);
        Assert.Equal(5, maxProps);
        Assert.Contains("train_express_coach", sprites);
        Assert.DoesNotContain(TrainCutsceneBuilder.LocoEastSprite, sprites);
        Assert.Equal(new[] { "terminus", "interior_moscow_station" }, maps.Select(m => m.MapId));   // the platform is inside Central Terminal
        Assert.Equal(moscow.ArriveX, maps[1].SpawnX);
        Assert.Equal(moscow.ArriveY, maps[1].SpawnY);
    }
}
