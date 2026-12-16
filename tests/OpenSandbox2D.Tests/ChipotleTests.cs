using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Story;
using OpenSandbox2D.Travel;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

/// <summary>
/// Chipotle (Item Six): its own stop on the local line, a map the train pulls into, the crew behind the line and
/// the party in the queue. Checks the real content: the station, the map's layout, who you can talk to and where
/// everybody stands.
/// </summary>
public sealed class ChipotleTests
{
    private const string MapId = "interior_chipotle";
    private static readonly string Content = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");

    private sealed class Flags : IStoryState
    {
        private readonly HashSet<string> _f;
        public Flags(params string[] f) => _f = new HashSet<string>(f, StringComparer.OrdinalIgnoreCase);
        IEnumerable<string> IStoryState.Flags => _f;
        public bool HasFlag(string flag) => _f.Contains(flag);
        public void SetFlag(string flag) => _f.Add(flag);
        public void ClearFlag(string flag) => _f.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => false;
        public string MapId => "town_center";
        public int Day => 1;
        public float Hour => 12f;
        public bool IsNpcDead(string npcId) => false;
    }

    private static StationCatalog Stations() => StationCatalog.LoadFromFile(Path.Combine(Content, "data", "stations.json"));

    private static TileMap Map()
    {
        var defs = new Dictionary<string, PropDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.EnumerateFiles(Path.Combine(Content, "props"), "*.prop.json", SearchOption.AllDirectories))
        {
            var def = PropDef.LoadFromFile(path);
            defs[def.Id] = def;
        }

        return MapLoader.LoadFromFile(Path.Combine(Content, "maps", $"{MapId}.json"), defs);
    }

    private static bool PlayerFits(TileMap map, int tx, int ty)
    {
        var ts = map.TileSize;
        return map.InBounds(tx, ty) && !Collision.OverlapsSolid(map, tx * ts + (ts - Player.BodyWidth) / 2f,
            ty * ts + (ts - Player.BodyHeight) / 2f, Player.BodyWidth, Player.BodyHeight);
    }

    /// <summary>Every tile the player can walk to from (x, y), four-way.</summary>
    private static HashSet<(int, int)> Reach(TileMap map, int x, int y)
    {
        var seen = new HashSet<(int, int)> { (x, y) };
        var open = new Queue<(int, int)>(seen);
        while (open.Count > 0)
        {
            var (cx, cy) = open.Dequeue();
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var n = (cx + dx, cy + dy);
                if (!seen.Contains(n) && PlayerFits(map, n.Item1, n.Item2))
                {
                    seen.Add(n);
                    open.Enqueue(n);
                }
            }
        }

        return seen;
    }

    [Fact]
    public void Station_IsItsOwnStopOnTheLocalLine_OpenOnceCarlWantsChipotle()
    {
        var c = Stations();
        Assert.True(c.TryGet("chipotle", out var stop));
        Assert.Equal(MapId, stop!.MapId);
        Assert.Equal(MapId, stop.CutsceneMapId);                  // the train pulls into the restaurant itself
        Assert.True(stop.Serves(TrainLine.DefaultId));
        Assert.DoesNotContain(c.Stations, s => s.Id != "chipotle" && s.LineOrder == stop.LineOrder && s.Serves(TrainLine.DefaultId));

        Func<StationDef, bool> Open(IStoryState s) => st => st.Requires.Evaluate(s);
        Func<TrainLine, bool> Lines(IStoryState s) => l => l.Requires.Evaluate(s);
        bool Listed(IStoryState s) => c.DestinationsFrom("farm", Lines(s), Open(s)).Any(d => d.Id == "chipotle");

        Assert.True(Listed(new Flags()), "Free play: every stop is open.");
        Assert.False(Listed(new Flags("prologue_done", "train_finalized")), "Story: nobody's heard of it yet.");
        Assert.True(Listed(new Flags("prologue_done", "train_finalized", "carl_chipotle_next")), "Carl: 'Chipotle. By train. Bet?'");
        Assert.True(Listed(new Flags("prologue_done", "train_finalized", "chipotle_started")));
        var midStory = new Flags("prologue_done", "train_finalized", "chipotle_started");
        Assert.Contains(c.DestinationsFrom("chipotle", Lines(midStory), Open(midStory)),
            d => d.Id == "farm");                                   // and you can ride back out for the hens
    }

    [Fact]
    public void TrainRide_FromTheFarm_StopsAtTheChipotlePlatform()
    {
        var c = Stations();
        Assert.True(c.TryGet("farm", out var farm));
        Assert.True(c.TryGet("chipotle", out var stop));
        var runner = new CutsceneRunner();
        runner.Start(TrainCutsceneBuilder.Build(farm!, stop!, c.TrainBetween(farm!, stop!)));
        var maps = new List<CutsceneMapEvent>();
        for (var frame = 0; frame < 60 * 30 && runner.Active; frame++)
        {
            runner.Advance(1f / 60f);
            maps.AddRange(runner.DrainEvents().OfType<CutsceneMapEvent>());
        }

        Assert.True(runner.Finished);
        Assert.Equal(new[] { "farm", MapId }, maps.Select(m => m.MapId));
        Assert.Equal((stop!.ArriveX, stop.ArriveY), (maps[1].SpawnX!.Value, maps[1].SpawnY!.Value));
    }

    [Fact]
    public void Map_HasTheKioskOnThePlatform_AndNoStreetDoor()
    {
        var map = Map();
        Assert.True(Stations().TryGet("chipotle", out var stop));
        Assert.Empty(map.Doors);                                    // in and out by train only
        var ts = map.TileSize;
        Assert.Contains(map.Objects, o => o.PropId == "station_kiosk" &&
                                          (int)(o.X / ts) == stop!.TileX && (int)(o.Y / ts) == stop.TileY);
        Assert.True(PlayerFits(map, stop!.ArriveX, stop.ArriveY));
        Assert.Contains((stop.TileX, stop.TileY + 1), Reach(map, stop.ArriveX, stop.ArriveY));   // the kiosk is reachable
        for (var x = 0; x < map.Width; x++)
            Assert.True(map.IsBlocked(x, 4), "the tracks are off-limits");
        Assert.Contains(map.Objects, o => o.PropId == "chipotle_line");   // the prop the story swaps for the empty pan
    }

    [Fact]
    public void Map_YouQueueAlongTheLine_ButNeverGetIntoTheKitchen()
    {
        var map = Map();
        var reach = Reach(map, 20, 8);
        Assert.Contains((2, 13), reach);                            // LINE STARTS HERE
        Assert.Contains((10, 14), reach);                           // along the queue lane
        Assert.Contains((27, 13), reach);                           // the register
        Assert.Contains((8, 20), reach);                            // the tables
        for (var x = 6; x <= 29; x++)
            Assert.DoesNotContain((x, 11), reach);                  // the crew's side of the line
        // the rope on row 15: from the lane you only get to the tables round the east end, past the register
        for (var x = 5; x <= 27; x++)
            Assert.False(PlayerFits(map, x, 15), $"rope at x {x}");
        Assert.True(PlayerFits(map, 30, 15));
    }

    [Fact]
    public void Zoya_TalksToYouAcrossTheRegister_AndTheCrewStandBehindTheLine()
    {
        var map = Map();
        var npcs = NpcCatalog.LoadFromFile(Path.Combine(Content, "data", "npcs.json"), map.TileSize)
            .Where(n => string.Equals(n.MapId, MapId, StringComparison.OrdinalIgnoreCase)).ToList();
        var zoya = Assert.Single(npcs, n => n.Id == "chipotle_zoya");
        Assert.Equal(NpcTier.Key, zoya.Tier);
        Assert.Contains(npcs, n => n.Id == "bg_chipotle_grill");
        Assert.Contains(npcs, n => n.Id == "bg_chipotle_line");
        foreach (var n in npcs)
            Assert.False(Collision.OverlapsSolid(map, n.X, n.Y, Npc.BodyWidth, Npc.BodyHeight), n.Id);

        var crew = npcs.Where(n => n.Id is "chipotle_zoya").ToList();
        foreach (var px in new[] { 26, 27, 28 })
            Assert.Equal("chipotle_zoya", NpcTalkProbe.FindTalkTarget(crew, map, px, 13)?.Id);
        Assert.Null(NpcTalkProbe.FindTalkTarget(crew, map, 27, 15));
    }

    [Fact]
    public void Party_PlacesAtChipotle_AreOnTheMap_AndClearOfEverything()
    {
        var map = Map();
        var npcs = NpcCatalog.LoadFromFile(Path.Combine(Content, "data", "npcs.json"), map.TileSize);
        var reach = Reach(map, 20, 8);
        var ts = map.TileSize;
        foreach (var id in new[] { "friend_carl", "axo_sadie", "axo_brooke", "axo_kenzie", "axo_bea", "axo_hailey" })
        {
            var npc = Assert.Single(npcs, n => n.Id == id);
            foreach (var placeId in new[] { "chipotle_line", "chipotle_table" })
            {
                Assert.True(npc.Places.TryGetValue(placeId, out var place), $"{id}.{placeId}");
                Assert.Equal(MapId, place.MapId);
                var x = place.X * ts + (ts - Npc.BodyWidth) / 2f;
                var y = place.Y * ts + (ts - Npc.BodyHeight) / 2f;
                Assert.False(Collision.OverlapsSolid(map, x, y, Npc.BodyWidth, Npc.BodyHeight), $"{id}.{placeId}");
                Assert.Contains((place.X, place.Y), reach);
            }

            Assert.Equal(13, npc.Places["chipotle_line"].Y);       // all against the counter: row 14 stays a lane
        }
    }
}
