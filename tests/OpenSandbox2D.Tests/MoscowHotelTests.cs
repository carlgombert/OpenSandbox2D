using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public sealed class MoscowHotelTests
{
    private static readonly string Content = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");

    private static Dictionary<string, PropDef> LoadProps(params string[] propIds)
    {
        var defs = new Dictionary<string, PropDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in propIds)
            defs[id] = PropDef.LoadFromFile(Path.Combine(Content, "props", $"{id}.prop.json"));
        return defs;
    }

    [Fact]
    public void HotelLobby_PlayerCanTalkToLyudaAcrossFrontDesk()
    {
        var props = LoadProps("hotel_desk", "palm_pot");
        var lobby = MapLoader.LoadFromFile(Path.Combine(Content, "maps", "interior_moscow_hotel.json"), props);
        var npcs = NpcCatalog.LoadFromFile(
            Path.Combine(Content, "data", "npcs.json"),
            lobby.TileSize);

        var lobbyNpcs = npcs.Where(n => string.Equals(n.MapId, lobby.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        var lyuda = Assert.Single(lobbyNpcs, n => n.Id == "hotel_clerk_lyuda");
        Assert.DoesNotContain(lobbyNpcs, n => n.Id == "bg_msk_reception");
        Assert.Equal((15, 4), (lyuda.TileX(lobby.TileSize), lyuda.TileY(lobby.TileSize)));
        Assert.False(Collision.OverlapsSolid(lobby, lyuda.X, lyuda.Y, Npc.BodyWidth, Npc.BodyHeight));

        // Standing directly in front of the reception desk reaches Lyuda across hotel_desk.
        foreach (var px in new[] { 14, 15, 16 })
        {
            var target = NpcTalkProbe.FindTalkTarget(lobbyNpcs, lobby, px, 6);
            Assert.NotNull(target);
            Assert.Equal("hotel_clerk_lyuda", target!.Id);
        }

        // Standing further back in the lobby does not reach her.
        Assert.Null(NpcTalkProbe.FindTalkTarget(lobbyNpcs, lobby, 15, 8));
    }

    [Fact]
    public void NpcTalkProbe_DoesNotTalkThroughWallsOrOpenAir()
    {
        const int w = 7, h = 7, ts = 16;
        var tiles = new int[w * h];
        var collision = new bool[w * h];
        // Solid wall row across y = 3
        for (var x = 0; x < w; x++)
            collision[3 * w + x] = true;

        var solidBoxOnWall = new WorldSolidBox(3 * ts, 3 * ts, ts, ts);
        var wallMap = new TileMap("wall", w, h, ts, tiles, collision, 1, 1, solidBoxes: [solidBoxOnWall]);
        var npc = new Npc("clerk", "", "Clerk", "wall", 3, 2, ts, "hotel_clerk_lyuda", "wine");

        // Wall tile blocks talking even if a solid box overlaps it.
        Assert.Null(NpcTalkProbe.FindTalkTarget([npc], wallMap, 3, 4));

        // Open air (no counter/solid prop) at distance 2 also does not reach.
        var openMap = new TileMap("open", w, h, ts, tiles, new bool[w * h], 1, 1);
        Assert.Null(NpcTalkProbe.FindTalkTarget([npc], openMap, 3, 4));

        // Direct adjacency still works in open air.
        Assert.Same(npc, NpcTalkProbe.FindTalkTarget([npc], openMap, 3, 3));
    }

    [Fact]
    public void Room304_BedHasSleepUse_AndIsReachableFromAllWalkableSides()
    {
        var props = LoadProps("bed", "nightstand", "wardrobe", "tv");
        var room = MapLoader.LoadFromFile(Path.Combine(Content, "maps", "interior_moscow_hotel_room.json"), props);

        var bed = Assert.Single(room.Objects, o => o.PropId == "bed");
        Assert.Equal("sleep", bed.Use);

        PropDef? Lookup(string id) => props.TryGetValue(id, out var d) ? d : null;

        // West side beside bed (tile 8..9, y=4..5)
        Assert.Same(bed, ReadablePropProbe.FindNearestUsable(room.Objects, Lookup, "sleep", 136f, 70f, Player.BodyWidth, Player.BodyHeight));
        // South foot of bed (flush against bed hitbox Y=89)
        Assert.Same(bed, ReadablePropProbe.FindNearestUsable(room.Objects, Lookup, "sleep", 162f, 89f, Player.BodyWidth, Player.BodyHeight));
        // East gap between bed and nightstand
        Assert.Same(bed, ReadablePropProbe.FindNearestUsable(room.Objects, Lookup, "sleep", 184f, 70f, Player.BodyWidth, Player.BodyHeight));
        // Across the room by the door: out of reach
        Assert.Null(ReadablePropProbe.FindNearestUsable(room.Objects, Lookup, "sleep", 50f, 128f, Player.BodyWidth, Player.BodyHeight));
    }

    [Fact]
    public void OtherNpcBeds_AreNotTaggedSleepable()
    {
        var props = LoadProps("bed");
        var shop = MapLoader.LoadFromFile(Path.Combine(Content, "maps", "interior_shop.json"), props);
        var shopBed = Assert.Single(shop.Objects, o => o.PropId == "bed");
        Assert.Null(shopBed.Use);
    }
}
