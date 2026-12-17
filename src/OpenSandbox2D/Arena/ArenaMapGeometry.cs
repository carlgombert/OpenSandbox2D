using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

/// <summary>
/// The collision geometry of an arena map as the game plays it, for recordings: wall tiles as text rows and every
/// solid prop as its exact hitbox. Line of sight, bullets and movement can be rebuilt from this alone, without
/// the map file or the prop art it was loaded with.
/// <para>Row characters: <c>#</c> wall (blocks movement and bullets), <c>~</c> solid tile that bullets pass through,
/// <c>.</c> open floor. Props are not in the rows; they are in <see cref="Solids"/>.</para>
/// </summary>
public sealed record ArenaMapGeometry(
    string Id,
    int Width,
    int Height,
    int TileSize,
    IReadOnlyList<string> Walls,
    IReadOnlyList<float[]> Solids,
    IReadOnlyList<ArenaMapGeometry.Prop> Props)
{
    public sealed record Prop(string Id, float X, float Y, bool Solid);

    public static ArenaMapGeometry Capture(TileMap map)
    {
        var nav = new NavGrid(map);
        var rows = new string[map.Height];
        var row = new char[map.Width];
        for (int ty = 0; ty < map.Height; ty++)
        {
            for (int tx = 0; tx < map.Width; tx++)
            {
                bool tileSolid = map.IsBlocked(tx, ty);
                row[tx] = !tileSolid ? '.' : nav.IsBulletBlockedTile(tx, ty) ? '#' : '~';
            }
            rows[ty] = new string(row);
        }

        return new ArenaMapGeometry(map.Id, map.Width, map.Height, map.TileSize, rows, SolidsOf(map.SolidBoxes),
            map.Objects.Select(o => new Prop(o.PropId, o.X, o.Y, o.Solid)).ToList());
    }

    /// <summary>Hitboxes as [x, y, width, height] in world pixels.</summary>
    public static IReadOnlyList<float[]> SolidsOf(IReadOnlyList<WorldSolidBox> boxes) =>
        boxes.Select(b => new[] { b.X, b.Y, b.W, b.H }).ToList();
}
