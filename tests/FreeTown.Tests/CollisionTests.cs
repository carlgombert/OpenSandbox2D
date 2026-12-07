using FreeTown.World;

namespace FreeTown.Tests;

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
}
