using System.Diagnostics;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class NavGridTests
{
    [Fact]
    public void NavGrid_BlocksSolidBoxes_AndAStarRoutesAroundProps()
    {
        var tiles = new int[7 * 5];
        var collision = new bool[7 * 5];
        Array.Fill(tiles, 11); // sidewalk
        // Solid prop wall across column x=3 for y=1..3 (not stamped into TileMap.Collision!)
        var boxes = new List<WorldSolidBox>
        {
            new(3 * 16f, 1 * 16f, 16f, 3 * 16f)
        };
        var map = new TileMap("prop_test", 7, 5, 16, tiles, collision, 1, 2, solidBoxes: boxes);
        var nav = new NavGrid(map);

        Assert.False(map.IsBlocked(3, 2)); // raw tile collision unaware
        Assert.True(nav.IsBlocked(3, 1));
        Assert.True(nav.IsBlocked(3, 2));
        Assert.True(nav.IsBlocked(3, 3));
        Assert.False(nav.IsBlocked(3, 0));

        var path = new List<(int X, int Y)>();
        Assert.True(AStarPathfinder.FindPath(nav, new NavScratch(), 1, 2, 5, 2, path));
        Assert.NotEmpty(path);
        Assert.Equal((5, 2), path[^1]);
        Assert.DoesNotContain(path, p => p.X == 3 && p.Y is >= 1 and <= 3);
    }

    [Fact]
    public void AStar_PrefersSidewalkOverMud()
    {
        // 7x5 map: middle row y=2 is mud (14, cost 2.4), upper detour y=1 is sidewalk (11, cost 1.0).
        var w = 7;
        var h = 5;
        var tiles = new int[w * h];
        var collision = new bool[w * h];
        Array.Fill(tiles, 14); // mud everywhere
        for (var x = 1; x <= 5; x++)
        {
            tiles[1 * w + x] = 11; // sidewalk detour along y=1
        }
        tiles[2 * w + 1] = 11; // start
        tiles[2 * w + 5] = 11; // goal

        var map = new TileMap("terrain_test", w, h, 16, tiles, collision, 1, 2);
        var nav = new NavGrid(map);
        var path = new List<(int X, int Y)>();
        Assert.True(AStarPathfinder.FindPath(nav, new NavScratch(), 1, 2, 5, 2, path, useTerrainCosts: true));
        // Straight through mud costs 3*2.4 + 1.0 = 8.2; detour via sidewalk y=1 costs 6*1.0 = 6.0.
        Assert.Contains(path, p => p.Y == 1);
    }

    [Fact]
    public void NavGrid_HasClearSight_BlocksSolidBoxes_PassesOverWater()
    {
        var tiles = new int[7 * 5];
        var collision = new bool[7 * 5];
        Array.Fill(tiles, 3); // plaza
        // Water column at x=3 (solid for walking, pass-through for sight/bullets)
        for (var y = 0; y < 5; y++)
        {
            tiles[y * 7 + 3] = 5; // water
            collision[y * 7 + 3] = true;
        }

        // Prop box at (3, 1) blocks sight on row 1 only.
        var boxes = new List<WorldSolidBox> { new(3 * 16f, 1 * 16f, 16f, 16f) };
        var map = new TileMap("sight_test", 7, 5, 16, tiles, collision, 1, 2, solidBoxes: boxes);
        var nav = new NavGrid(map);

        // Across water on row 3: clear sight
        var a = nav.TileCenter(1, 3);
        var b = nav.TileCenter(5, 3);
        Assert.True(nav.HasClearSight(a.X, a.Y, b.X, b.Y));

        // Across solid prop on row 1: blocked sight
        var c = nav.TileCenter(1, 1);
        var d = nav.TileCenter(5, 1);
        Assert.False(nav.HasClearSight(c.X, c.Y, d.X, d.Y));

        // Cover mask: tile (2, 1) has cover to the East from the prop box; (2, 3) has NO cover from water.
        Assert.True((nav.CoverMask(2, 1) & NavGrid.CoverEast) != 0);
        Assert.Equal(0, nav.CoverMask(2, 3));
    }

    [Fact]
    public void TacticalField_SingleFlood_FastForThirtyFleeingNpcsOnTownCenter()
    {
        var root = FindRepoRoot();
        var townPath = Path.Combine(root, "content", "maps", "town_center.json");
        var map = MapLoader.LoadFromFile(townPath);
        var nav = new NavGrid(map);
        var scratch = new NavScratch();
        var reachable = new List<ReachableTile>(256);
        var path = new List<(int X, int Y)>(16);

        var (sx, sy) = nav.ResolveWalkable(27, 34);
        // Warmup
        TacticalField.Flood(nav, scratch, sx, sy, 10, reachable);
        Assert.True(reachable.Count > 10);

        var sw = Stopwatch.StartNew();
        for (var i = 0; i < 30; i++)
        {
            TacticalField.Flood(nav, scratch, sx, sy, 10, reachable);
            TacticalField.ReconstructPath(reachable, reachable.Count - 1, path);
        }
        sw.Stop();

        Assert.NotEmpty(path);
        // 30 tactical floods on 128x56 should finish in a couple milliseconds (generous CI ceiling 50ms).
        Assert.True(sw.ElapsedMilliseconds < 50, $"30 floods took {sw.ElapsedMilliseconds}ms");
    }

    [Fact]
    public void NpcLocomotion_SeparatesOverlappingPeers()
    {
        var tiles = new int[10 * 10];
        var collision = new bool[10 * 10];
        Array.Fill(tiles, 11);
        var map = new TileMap("sep", 10, 10, 16, tiles, collision, 2, 2);

        var a = new Npc("npc_a", "", "A", "sep", 2, 5, 16, "", "fog");
        var b = new Npc("npc_b", "", "B", "sep", 2, 5, 16, "", "fog");
        NpcMover.SetPath(a, new List<(int X, int Y)> { (7, 5) });
        NpcMover.SetPath(b, new List<(int X, int Y)> { (7, 5) });
        var peers = new List<Npc> { a, b };

        for (var i = 0; i < 30; i++)
        {
            NpcLocomotion.StepPath(a, map, 1f / 60f, MovePace.Walk, peers);
            NpcLocomotion.StepPath(b, map, 1f / 60f, MovePace.Walk, peers);
        }

        var dist = MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        Assert.True(dist > 2f, $"Expected overlapping peers to separate, dist={dist:0.##}");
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
}
