using OpenSandbox2D.Combat;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class NpcAiTests
{
    [Fact]
    public void ScheduleResolver_WrapsAcrossMidnight()
    {
        var blocks = new[]
        {
            new ScheduleBlock(22, 6, "home", NpcActivity.Sleep),
            new ScheduleBlock(6, 22, "work", NpcActivity.Work)
        };
        Assert.True(ScheduleResolver.TryResolve(blocks, 23f, out var night));
        Assert.Equal("home", night.PlaceId);
        Assert.True(ScheduleResolver.TryResolve(blocks, 5f, out var early));
        Assert.Equal("home", early.PlaceId);
        Assert.True(ScheduleResolver.TryResolve(blocks, 10f, out var day));
        Assert.Equal("work", day.PlaceId);
    }

    [Fact]
    public void ScheduleResolver_ExclusiveTo()
    {
        var blocks = new[]
        {
            new ScheduleBlock(8, 18, "work", NpcActivity.Work),
            new ScheduleBlock(18, 24, "home", NpcActivity.Idle)
        };
        Assert.True(ScheduleResolver.TryResolve(blocks, 18f, out var atEighteen));
        Assert.Equal("home", atEighteen.PlaceId);
    }

    [Fact]
    public void GridPathfinder_FindsPath_AndBlockedGoal()
    {
        var grid = new ArrayWalkGrid(5, 5, blocked: new HashSet<(int, int)> { (2, 1), (2, 2), (2, 3) });
        var path = GridPathfinder.FindPath(grid, 1, 2, 3, 2);
        Assert.NotEmpty(path);
        Assert.Equal((3, 2), path[^1]);

        var blocked = GridPathfinder.FindPath(grid, 0, 0, 2, 2);
        Assert.Empty(blocked);
    }

    [Fact]
    public void NpcBrain_CrossMapSchedule_Teleports()
    {
        var home = MakeMap("home", 8, 8);
        var work = MakeMap("work", 8, 8);
        var places = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["home"] = new NpcPlace("home", 2, 2),
            ["work"] = new NpcPlace("work", 4, 4)
        };
        var schedule = new List<ScheduleBlock>
        {
            new(0, 12, "home", NpcActivity.Idle),
            new(12, 24, "work", NpcActivity.Work)
        };
        var npc = new Npc("a", "А", "A", "home", 2, 2, 16, "", "fog",
            places: places, schedule: schedule);
        var maps = new Dictionary<string, TileMap>(StringComparer.OrdinalIgnoreCase)
        {
            ["home"] = home,
            ["work"] = work
        };
        TileMap? Lookup(string id) => maps.TryGetValue(id, out var m) ? m : null;
        var shots = new List<ShotRequest>();
        NpcBrain.Tick(npc, 13f, 0.1f, Lookup, null, null, null, new Random(1), shots);
        Assert.Equal("work", npc.MapId);
        Assert.Equal(NpcActivity.Work, npc.Activity);
        Assert.Equal(4, npc.TileX(16));
        Assert.Equal(4, npc.TileY(16));
    }

    [Fact]
    public void NpcBrain_SameMap_PathsTowardPlace()
    {
        var map = MakeMap("m", 10, 10);
        var places = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["spot"] = new NpcPlace("m", 7, 5)
        };
        var schedule = new List<ScheduleBlock> { new(0, 24, "spot", NpcActivity.Idle) };
        var npc = new Npc("b", "Б", "B", "m", 2, 5, 16, "", "fog",
            places: places, schedule: schedule);
        var shots = new List<ShotRequest>();
        TileMap? Lookup(string id) => map;
        NpcBrain.Tick(npc, 10f, 0.05f, Lookup, null, null, null, new Random(1), shots);
        Assert.True(npc.Path.Count > 0 || (npc.TileX(16) == 7 && npc.TileY(16) == 5));
        for (var i = 0; i < 200; i++)
            NpcBrain.Tick(npc, 10f, 0.05f, Lookup, null, null, null, new Random(1), shots);
        Assert.Equal(7, npc.TileX(16));
        Assert.Equal(5, npc.TileY(16));
    }

    [Fact]
    public void NpcBrain_PanicOverrides_ThenCalms()
    {
        var map = MakeMap("m", 12, 12);
        var places = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["spot"] = new NpcPlace("m", 6, 6)
        };
        var schedule = new List<ScheduleBlock> { new(0, 24, "spot", NpcActivity.Idle) };
        var npc = new Npc("c", "В", "C", "m", 6, 6, 16, "", "fog", PanicKind.Flee,
            places: places, schedule: schedule);
        npc.Alerted = true;
        var shots = new List<ShotRequest>();
        TileMap? Lookup(string id) => map;
        NpcBrain.Tick(npc, 10f, 0.1f, Lookup, 6f * 16, 6f * 16, "m", new Random(1), shots);
        Assert.Equal(NpcMode.Panic, npc.Mode);

        // Threat far away — calm accumulates
        for (var i = 0; i < 50; i++)
            NpcBrain.Tick(npc, 10f, 0.1f, Lookup, 0f, 0f, "m", new Random(1), shots);
        Assert.Equal(NpcMode.Schedule, npc.Mode);
        Assert.False(npc.Alerted);
    }

    [Fact]
    public void TileLos_BlockedByWall()
    {
        var grid = new ArrayWalkGrid(5, 5, blocked: new HashSet<(int, int)> { (2, 2) });
        Assert.False(TileLos.HasClearLos(grid, 1, 2, 3, 2));
        Assert.True(TileLos.HasClearLos(grid, 0, 0, 1, 0));
    }

    [Fact]
    public void FightShot_RequiresLos()
    {
        var collision = new bool[7 * 7];
        var tiles = new int[7 * 7];
        Array.Fill(tiles, 1);
        // Wall column between NPC and target
        for (var y = 0; y < 7; y++)
            collision[y * 7 + 3] = true;
        var walled = new TileMap("m", 7, 7, 16, tiles, collision, 1, 3);
        var open = MakeMap("m", 7, 7);
        var active = walled;
        var npc = new Npc("f", "F", "F", "m", 1, 3, 16, "", "fog", PanicKind.Fight);
        npc.Alerted = true;
        npc.Mode = NpcMode.Panic;
        var shots = new List<ShotRequest>();
        TileMap? Lookup(string id) => active;
        // Target on other side of wall
        NpcBrain.Tick(npc, 10f, 1f, Lookup, 5 * 16f + 8f, 3 * 16f + 8f, "m", new Random(1), shots);
        Assert.Empty(shots);

        // Open map — should fire
        active = open;
        npc.FightCooldown = 0f;
        NpcBrain.Tick(npc, 10f, 1f, Lookup, 5 * 16f + 8f, 3 * 16f + 8f, "m", new Random(1), shots);
        Assert.NotEmpty(shots);
    }

    [Fact]
    public void ShopHours_RequiresOwnerAtWork()
    {
        var shop = new ShopDef("s", "interior_shop", "м", "s", new[] { "crate" },
            ownerId: "shopkeeper_ivan", openHour: 8, closeHour: 18);
        Assert.False(ShopHours.IsOpen(shop, 10f, owner: null));

        var ivan = new Npc("shopkeeper_ivan", "И", "I", "interior_shop", 5, 4, 16, "d", "rust");
        ivan.Activity = NpcActivity.Idle;
        Assert.False(ShopHours.IsOpen(shop, 10f, ivan));

        ivan.Activity = NpcActivity.Work;
        Assert.True(ShopHours.IsOpen(shop, 10f, ivan));
        Assert.False(ShopHours.IsOpen(shop, 20f, ivan));
    }

    [Fact]
    public void NpcsJson_LoadsSchedules()
    {
        var root = FindRepoRoot();
        var npcs = NpcCatalog.LoadFromFile(Path.Combine(root, "content", "data", "npcs.json"));
        var ivan = Assert.Single(npcs, n => n.Id == "shopkeeper_ivan");
        Assert.Equal(NpcTier.Key, ivan.Tier);
        Assert.True(ivan.Places.ContainsKey("work"));
        Assert.NotEmpty(ivan.Schedule);
        Assert.Contains(npcs, n => n.Tier == NpcTier.Background);
    }

    private static TileMap MakeMap(string id, int w, int h)
    {
        var tiles = new int[w * h];
        var collision = new bool[w * h];
        Array.Fill(tiles, 1);
        return new TileMap(id, w, h, 16, tiles, collision, 1, 1);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("repo root");
    }

    private sealed class ArrayWalkGrid : IWalkGrid
    {
        private readonly HashSet<(int, int)> _blocked;
        public int Width { get; }
        public int Height { get; }

        public ArrayWalkGrid(int width, int height, HashSet<(int, int)> blocked)
        {
            Width = width;
            Height = height;
            _blocked = blocked;
        }

        public bool IsBlocked(int tx, int ty) =>
            tx < 0 || ty < 0 || tx >= Width || ty >= Height || _blocked.Contains((tx, ty));
    }
}
