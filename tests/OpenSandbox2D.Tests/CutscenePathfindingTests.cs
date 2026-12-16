using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class CutscenePathfindingTests
{
    private static Dictionary<string, PropDef> LoadPropDefs(string repo)
    {
        var propsDir = Path.Combine(repo, "content", "props");
        var defs = new Dictionary<string, PropDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.EnumerateFiles(propsDir, "*.prop.json"))
        {
            var def = PropDef.LoadFromFile(path);
            defs[def.Id] = def;
        }

        return defs;
    }

    private static (NpcWorld World, Func<string, TileMap?> Lookup) BuildWorld(string repo)
    {
        var props = LoadPropDefs(repo);
        var mapsDir = Path.Combine(repo, "content", "maps");
        var cache = new Dictionary<string, TileMap>(StringComparer.OrdinalIgnoreCase);
        TileMap? Lookup(string id)
        {
            if (cache.TryGetValue(id, out var m))
                return m;
            var path = Path.Combine(mapsDir, $"{id}.json");
            if (!File.Exists(path))
                return null;
            m = MapLoader.LoadFromFile(path, props);
            cache[id] = m;
            return m;
        }

        var npcs = NpcCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "npcs.json"));
        var world = new NpcWorld(npcs, Lookup);
        return (world, Lookup);
    }

    [Fact]
    public void RealMaps_CutsceneWalkersRouteAroundObstaclesWithoutClippingOrSprinting()
    {
        var repo = CutsceneRunnerTests.FindRepoRoot();
        var (world, lookup) = BuildWorld(repo);

        var cases = new (string MapId, float FromX, float FromY, float ToX, float ToY)[]
        {
            // Boris crossing Administration around benches and partition wall into Gruzin's office
            ("interior_admin", 5.5f, 6.3f, 16.7f, 7.0f),
            // Peter walking around the octopus tank/plaques from lobby to Exhibit 7
            ("interior_aquarium", 19.0f, 19.4f, 31.2f, 18.2f),
            // Peter backing around the octopus tank to cover behind the marble column
            ("interior_aquarium", 31.2f, 17.7f, 16.0f, 13.0f),
            // Tamara exiting Pressworks yard around the electrical transformer
            ("pressworks", 17.4f, 10.2f, 22.0f, 14.2f),
            // Peter leaving the wooden beach pier without stepping into water
            ("beach", 32.0f, 33.6f, 30.8f, 28.5f),
        };

        foreach (var (mapId, fx, fy, tx, ty) in cases)
        {
            var map = lookup(mapId)!;
            var runner = new CutsceneRunner
            {
                GetCurrentMapId = () => mapId,
                FindPath = (m, sx, sy, gx, gy, allow) => world.FindCutscenePath(m, sx, sy, gx, gy, allow)
            };
            runner.Start(new CutsceneScript($"path_{mapId}", new CutsceneStep[]
            {
                new SpawnActorStep("walker", "npc_peter", fx, fy, "south"),
                new MoveActorStep("walker", tx, ty, Facing: "north", Pace: "walk"),
                new WaitStep(0.1f)
            }));

            const float dt = 1f / 60f;
            var prevX = fx;
            var prevY = fy;
            var walkedFrames = 0;
            var animTime = 0f;
            var animFrame = 0;
            var seenFrames = new HashSet<int>();

            for (var step = 0; step < 60 * 15 && runner.Active; step++)
            {
                runner.Advance(dt);
                if (runner.Actors.Count == 0)
                    break;
                var a = runner.Actors[0];
                if (a.Moving)
                {
                    walkedFrames++;
                    var movedTiles = MathF.Sqrt((a.TileX - prevX) * (a.TileX - prevX) + (a.TileY - prevY) * (a.TileY - prevY));
                    var speedTilesPerSec = movedTiles / dt;
                    Assert.True(speedTilesPerSec <= CutscenePathWalker.DefaultWalkSpeed + 0.05f,
                        $"{mapId}: sprinted at {speedTilesPerSec:0.00} t/s");

                    // Every point along the walk must stay clear of solid tiles and prop hitboxes!
                    var ox = a.TileX * map.TileSize + (map.TileSize - Npc.BodyWidth) * 0.5f;
                    var oy = a.TileY * map.TileSize + (map.TileSize - Npc.BodyHeight) * 0.5f;
                    Assert.False(Collision.OverlapsSolid(map, ox, oy, Npc.BodyWidth, Npc.BodyHeight),
                        $"{mapId}: clipped solid obstacle at ({a.TileX:0.00}, {a.TileY:0.00})");
                }

                WalkAnim.Step(a.Moving, dt, ref animTime, ref animFrame);
                if (a.Moving)
                    seenFrames.Add(animFrame);

                prevX = a.TileX;
                prevY = a.TileY;
            }

            Assert.False(runner.Active, $"{mapId}: walker never reached destination");
            Assert.True(walkedFrames > 20, $"{mapId}: expected sustained walking");
            Assert.Contains(1, seenFrames);
            Assert.Contains(3, seenFrames);
        }
    }

    [Fact]
    public void Walker_FacesTravelDirectionWhileWalkingAndTurnsToEndFacingOnArrival()
    {
        var runner = new CutsceneRunner();
        runner.Start(new CutsceneScript("facing_test", new CutsceneStep[]
        {
            new SpawnActorStep("a", "npc_peter", 2f, 2f, "south"),
            new MoveActorStep("a", 8f, 2f, Facing: "north", Pace: "walk"),
            new WaitStep(0.5f)
        }));

        // Mid-walk heading east: must face east, NOT locked north!
        runner.AdvanceFixed(0.6f);
        var actor = Assert.Single(runner.Actors);
        Assert.True(actor.Moving);
        Assert.Equal("east", actor.Facing);

        // After arriving (6 tiles / 2.875 t/s ~= 2.09s): stops and turns to requested ending pose "north".
        runner.AdvanceFixed(1.7f);
        actor = Assert.Single(runner.Actors);
        Assert.False(actor.Moving);
        Assert.Equal("north", actor.Facing);
    }

    [Fact]
    public void MovePlayer_ChainedMovesKeepLegAnimationContinuous()
    {
        var runner = new CutsceneRunner();
        runner.Start(new CutsceneScript("chain_player", new CutsceneStep[]
        {
            new MovePlayerStep(5f, 2f, Facing: "south", FromTileX: 2f, FromTileY: 2f, Pace: "walk"),
            new MovePlayerStep(5f, 5f, Facing: "west", Pace: "walk")
        }));

        var player = new Player(0, 2f * 16f, 2f * 16f);
        var seenFrames = new HashSet<int>();
        const float dt = 1f / 60f;
        for (var i = 0; i < 60 * 5 && runner.Active; i++)
        {
            runner.Advance(dt);
            foreach (var ev in runner.DrainEvents())
            {
                if (ev is CutscenePlayerMoveEvent m)
                {
                    var facing = m.Facing switch
                    {
                        "north" => Facing.North,
                        "east" => Facing.East,
                        "west" => Facing.West,
                        _ => Facing.South
                    };
                    player.SetCutscenePose(m.TileX * 16f, m.TileY * 16f, facing, m.Moving, dt);
                    player.Anim.Tick(dt, player.AnimInput);   // the world ticks every body once a frame
                    if (m.Moving)
                        seenFrames.Add(player.AnimFrame);
                }
            }
        }

        Assert.False(runner.Active);
        Assert.Contains(1, seenFrames);
        Assert.Contains(2, seenFrames);
        Assert.Contains(3, seenFrames);
        Assert.Equal(Facing.West, player.Facing);
    }
}
