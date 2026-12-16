using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class CollisionTests
{
    private static TileMap MakeHallway()
    {
        // 5x3: open middle row, solid top/bottom
        var tiles = new[]
        {
            4, 4, 4, 4, 4,
            1, 1, 1, 1, 1,
            4, 4, 4, 4, 4
        };
        var collision = new[]
        {
            true, true, true, true, true,
            false, false, false, false, false,
            true, true, true, true, true
        };
        return new TileMap("hall", 5, 3, 16, tiles, collision, 1, 1);
    }

    [Fact]
    public void Move_AgainstWall_StopsWithoutOverlap()
    {
        var map = MakeHallway();
        float x = 16f;
        float y = 18f;
        const float w = 12f;
        const float h = 12f;

        Collision.Move(map, ref x, ref y, w, h, 0f, -20f);

        Assert.False(Collision.OverlapsSolid(map, x, y, w, h));
        Assert.True(y >= 16f);
    }

    [Fact]
    public void Move_AlongOpenRow_Advances()
    {
        var map = MakeHallway();
        float x = 16f;
        float y = 18f;

        Collision.Move(map, ref x, ref y, 12f, 12f, 10f, 0f);

        Assert.Equal(26f, x);
        Assert.False(Collision.OverlapsSolid(map, x, y, 12f, 12f));
    }

    [Fact]
    public void OutOfBounds_IsBlocked()
    {
        var map = MakeHallway();
        Assert.True(map.IsBlocked(-1, 1));
        Assert.True(map.IsBlocked(5, 1));
    }

    // The clinic back room bug: a cutscene left the player 1.2 px into the wall row below them, and Move's resolve
    // (which assumes the body starts clear) threw them a tile further down every frame they walked up.
    [Fact]
    public void Move_StartingInsideAWall_IsWhatFindFreeSpotIsFor()
    {
        var map = MakeHallway();
        float x = 18f, y = 21.2f; // bottom edge at 33.2: 1.2 px into the solid bottom row
        Assert.True(Collision.OverlapsSolid(map, x, y, 12f, 12f));
        Collision.Move(map, ref x, ref y, 12f, 12f, 0f, -1f);
        Assert.True(y >= 32f, "the old resolve shoves the body into the wall row, not back into the hall");
    }

    [Fact]
    public void FindFreeSpot_BodyAlreadyClear_StaysPut()
    {
        var map = MakeHallway();
        Assert.Equal((18f, 18f), Collision.FindFreeSpot(map, 18f, 18f, 12f, 12f));
    }

    [Fact]
    public void FindFreeSpot_OnePixelIntoAWall_MovesToTheNearestClearTile()
    {
        var map = MakeHallway();
        var spot = Collision.FindFreeSpot(map, 34f, 21.2f, 12f, 12f);
        Assert.NotNull(spot);
        Assert.False(Collision.OverlapsSolid(map, spot!.Value.X, spot.Value.Y, 12f, 12f));
        Assert.Equal(34f, spot.Value.X); // same column, tile 2 of the hall
        Assert.Equal(18f, spot.Value.Y);
    }

    [Fact]
    public void FindFreeSpot_OffTheMap_ComesBackInside()
    {
        var map = MakeHallway();
        var spot = Collision.FindFreeSpot(map, 40f, 120f, 12f, 12f);
        Assert.NotNull(spot);
        Assert.Equal(18f, spot!.Value.Y);
        Assert.InRange(spot.Value.X, 0f, 5 * 16f - 12f);
    }

    [Fact]
    public void FindFreeSpot_NothingClear_ReturnsNull()
    {
        var collision = Enumerable.Repeat(true, 9).ToArray();
        var map = new TileMap("rock", 3, 3, 16, new int[9], collision, 1, 1);
        Assert.Null(Collision.FindFreeSpot(map, 18f, 18f, 12f, 12f));
    }
}
