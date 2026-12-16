using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class SleepInBedTests
{
    private const int Ts = 16;

    // A bed whose sprite covers roughly tiles x 1..3, rows 4..6 (as in the generated flats: prop at tile (1.6, 5.2)).
    private const float BedX = 1.6f * Ts + 8f;
    private const float BedY = 5.2f * Ts + 15f;

    [Fact]
    public void BodyPosition_And_BedFromBody_AreInverse()
    {
        var bed = new BedSpot(BedX, BedY);
        var (x, y) = BedRest.BodyPosition(bed);
        var back = BedRest.BedFromBody(x, y);
        Assert.Equal(bed.PropX, back.PropX, 0.001f);
        Assert.Equal(bed.PropY, back.PropY, 0.001f);
        var (left, top) = BedRest.SpriteTopLeft(bed);
        Assert.InRange(x, left, left + 34f - 12f);            // body box inside the bed sprite
        Assert.InRange(y, top, top + 38f - 16f);
    }

    [Fact]
    public void TryFindBed_PicksNearestFreeBedWithinReach()
    {
        var props = new List<(string, float, float)>
        {
            ("table", 3 * Ts, 5 * Ts),
            ("bed", BedX, BedY),
            ("bed", BedX + 200f, BedY),                    // too far
            ("bed_side", 3 * Ts + 8f, 5 * Ts + 15f)       // not a sleeping bed
        };
        var cx = 3 * Ts + 8f;                              // bedside tile (3, 5) centre
        var cy = 5 * Ts + 8f;

        Assert.True(BedRest.TryFindBed(props, cx, cy, null, out var bed));
        Assert.Equal(BedX, bed.PropX);

        Assert.False(BedRest.TryFindBed(props, cx, cy, _ => true, out _));
        Assert.False(BedRest.TryFindBed(props, 10 * Ts, 9 * Ts, null, out _));
    }

    [Fact]
    public void Sleeper_LiesInBed_StaysThere_AndGetsUpOnTheBedsideTile()
    {
        var map = MakeBedroom();
        var npc = MakeSleeper("nina", bedsideX: 3);
        var world = new NpcWorld([npc], _ => map);
        var bedside = (npc.X, npc.Y);

        for (var i = 0; i < 200; i++)
        {
            var frame = WorldPerceptionFrame.Create(hour: 2f);
            world.TickAll(in frame, 0.05f);
            Assert.False(npc.IsMoving, "a sleeper should not walk back and forth to the bedside");
        }

        Assert.True(npc.InBed);
        var expected = BedRest.BodyPosition(new BedSpot(BedX, BedY));
        Assert.Equal(expected.X, npc.X, 0.01f);
        Assert.Equal(expected.Y, npc.Y, 0.01f);

        // Morning: off to work. They step out of bed onto the bedside tile first.
        // (No player on this map, so the NPC thinks at the off-map rate: tick until it wakes.)
        var frameDay = WorldPerceptionFrame.Create(hour: 9f);
        for (var i = 0; i < 40 && npc.InBed; i++)
            world.TickAll(in frameDay, 0.05f);
        Assert.False(npc.InBed);
        Assert.Equal(bedside.X, npc.X, 16f);   // up on the bedside tile (it may already have taken a step)
        Assert.Equal(bedside.Y, npc.Y, 16f);

        // ...and it walks off to work rather than being stuck in the bed's hitbox.
        for (var i = 0; i < 400 && !(npc.TileX(Ts) == 8 && npc.TileY(Ts) == 8); i++)
            world.TickAll(in frameDay, 0.05f);
        Assert.Equal((8, 8), (npc.TileX(Ts), npc.TileY(Ts)));
    }

    [Fact]
    public void OneBed_TwoSleepers_OnlyOneGetsIn()
    {
        var map = MakeBedroom();
        var a = MakeSleeper("a", bedsideX: 3);
        var b = MakeSleeper("b", bedsideX: 4);
        var world = new NpcWorld([a, b], _ => map);
        for (var i = 0; i < 100; i++)
        {
            var frame = WorldPerceptionFrame.Create(hour: 2f);
            world.TickAll(in frame, 0.05f);
        }

        Assert.True(a.InBed ^ b.InBed);
    }

    private static Npc MakeSleeper(string id, int bedsideX)
    {
        var places = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["home"] = new("room", bedsideX, 5, Facing.West),
            ["work"] = new("room", 8, 8, Facing.South)
        };
        var schedule = new List<ScheduleBlock>
        {
            new(0, 8, "home", NpcActivity.Sleep),
            new(8, 24, "work", NpcActivity.Work)
        };
        return new Npc(id, "", id, "room", bedsideX, 5, Ts, "", "fog", PanicKind.Flee, places: places, schedule: schedule);
    }

    /// <summary>10×10 room, walls round the edge, one solid bed against the west wall.</summary>
    private static TileMap MakeBedroom()
    {
        const int w = 10, h = 10;
        var tiles = new int[w * h];
        var collision = new bool[w * h];
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            tiles[y * w + x] = 36;
            collision[y * w + x] = x == 0 || y == 0 || x == w - 1 || y == h - 1;
        }

        var bed = new MapProp("bed", BedX, BedY, solid: true);
        // the bed's hitbox (1, 10, 32, 27) relative to its 34×38 sprite anchored at (17, 37)
        var box = new WorldSolidBox(BedX - 17f + 1f, BedY - 37f + 10f, 32f, 27f);
        return new TileMap("room", w, h, Ts, tiles, collision, 5, 5, objects: [bed], solidBoxes: [box]);
    }
}
