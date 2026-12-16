namespace OpenSandbox2D.World;

/// <summary>
/// A walk-through exit: stepping into the tile rect (X..X+W-1, Y..Y+H-1) changes map at once,
/// with no key press (a bridge or a path off the map edge). Doors stay press-to-use.
/// </summary>
public readonly record struct MapWarp(int X, int Y, int W, int H, string Target, int SpawnX, int SpawnY)
{
    public bool Contains(int tx, int ty) =>
        tx >= X && ty >= Y && tx < X + W && ty < Y + H;
}
