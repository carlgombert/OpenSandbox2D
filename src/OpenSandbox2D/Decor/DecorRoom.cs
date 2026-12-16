namespace OpenSandbox2D.Decor;

/// <summary>Why a piece can or cannot go somewhere.</summary>
public enum PlaceCheck
{
    Ok,
    /// <summary>Off the floor (wall, outside the room, fixed fittings).</summary>
    NotFloor,
    /// <summary>Wall pieces need the strip of wall right above the floor.</summary>
    NeedsWall,
    /// <summary>Another piece is already there.</summary>
    Occupied,
    /// <summary>Would stand on someone, the doorway, or cut the way out.</summary>
    BlocksWay
}

/// <summary>
/// The room a layout lives in, as predicates over tiles. Pure C#: the scene builds it from
/// map collision, wall rows, door and actor positions.
/// </summary>
public sealed class DecorRoom
{
    public int Width { get; }
    public int Height { get; }
    /// <summary>Open floor (not wall, not fixed fittings).</summary>
    public Func<int, int, bool> IsFloor { get; }
    /// <summary>Wall face tile directly above floor where wall pieces hang.</summary>
    public Func<int, int, bool> IsWallSlot { get; }
    /// <summary>Tiles solid pieces must keep clear (doorway, people standing there).</summary>
    public Func<int, int, bool> IsReserved { get; }
    /// <summary>Tile inside the door that must stay reachable from <see cref="Start"/>.</summary>
    public (int X, int Y)? Exit { get; }
    /// <summary>Where the player stands.</summary>
    public (int X, int Y)? Start { get; }

    public DecorRoom(
        int width,
        int height,
        Func<int, int, bool> isFloor,
        Func<int, int, bool>? isWallSlot = null,
        Func<int, int, bool>? isReserved = null,
        (int X, int Y)? exit = null,
        (int X, int Y)? start = null)
    {
        Width = width;
        Height = height;
        IsFloor = (x, y) => x >= 0 && y >= 0 && x < width && y < height && isFloor(x, y);
        IsWallSlot = isWallSlot is null
            ? (_, _) => false
            : (x, y) => x >= 0 && y >= 0 && x < width && y < height && isWallSlot(x, y);
        IsReserved = isReserved ?? ((_, _) => false);
        Exit = exit;
        Start = start;
    }

    /// <summary>Open rectangle room for tests and legacy callers.</summary>
    public static DecorRoom Open(int width, int height, Func<int, int, bool> isBlocked) =>
        new(width, height, (x, y) => !isBlocked(x, y));
}
