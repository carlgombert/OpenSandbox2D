using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.World;

namespace FreeTown.NpcAi;

/// <summary>
/// Cached navigation + visibility grid for one <see cref="TileMap"/>.
/// Bakes both <see cref="TileMap.Collision"/> and <see cref="TileMap.SolidBoxes"/>,
/// terrain movement costs, cover masks, and unified line-of-sight matching <see cref="CombatSystem"/>.
/// Pure C# (no MonoGame types).
/// </summary>
public sealed class NavGrid : IWalkGrid
{
    public const byte CoverNorth = 1;
    public const byte CoverEast = 2;
    public const byte CoverSouth = 4;
    public const byte CoverWest = 8;

    private readonly TileMap _map;
    private readonly bool[] _blocked;
    private readonly bool[] _bulletBlocked;
    private readonly float[] _moveCost;
    private readonly byte[] _coverMask;
    private readonly HashSet<int> _passThroughTileIds;

    public TileMap Map => _map;
    public string MapId => _map.Id;
    public int Width => _map.Width;
    public int Height => _map.Height;
    public int TileSize => _map.TileSize;
    public int Version { get; private set; }

    public NavGrid(TileMap map, IEnumerable<int>? passThroughTileIds = null)
    {
        _map = map;
        var count = map.Width * map.Height;
        _blocked = new bool[count];
        _bulletBlocked = new bool[count];
        _moveCost = new float[count];
        _coverMask = new byte[count];
        // Default pass-through: water (tile id 5, matching combat.json "passThroughTiles": ["water"]).
        _passThroughTileIds = passThroughTileIds is not null
            ? new HashSet<int>(passThroughTileIds)
            : new HashSet<int> { 5 };
        Rebuild();
    }

    /// <summary>Re-bakes collision, prop hitboxes, terrain costs, and cover adjacency.</summary>
    public void Rebuild()
    {
        var w = _map.Width;
        var h = _map.Height;
        var ts = _map.TileSize;
        var boxes = _map.SolidBoxes;
        var insetX = (ts - Entities.Npc.BodyWidth) * 0.5f;
        var insetY = (ts - Entities.Npc.BodyHeight) * 0.5f;

        for (var ty = 0; ty < h; ty++)
        {
            for (var tx = 0; tx < w; tx++)
            {
                var idx = ty * w + tx;
                var tileId = _map.Tiles[idx];
                var tileSolid = _map.Collision[idx];
                var propSolid = false;

                if (boxes.Count > 0)
                {
                    var bx = tx * ts + insetX;
                    var by = ty * ts + insetY;
                    for (var i = 0; i < boxes.Count; i++)
                    {
                        if (boxes[i].Intersects(bx, by, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight))
                        {
                            propSolid = true;
                            break;
                        }
                    }
                }

                _blocked[idx] = tileSolid || propSolid;
                _bulletBlocked[idx] = (tileSolid && !_passThroughTileIds.Contains(tileId)) || propSolid;
                _moveCost[idx] = TerrainCostForTile(tileId);
            }
        }

        // Precompute cardinal cover bits: a walkable tile has cover on a side if that neighbor blocks bullets.
        for (var ty = 0; ty < h; ty++)
        {
            for (var tx = 0; tx < w; tx++)
            {
                var idx = ty * w + tx;
                if (_blocked[idx])
                {
                    _coverMask[idx] = 0;
                    continue;
                }

                byte mask = 0;
                if (IsBulletBlockedCell(tx, ty - 1)) mask |= CoverNorth;
                if (IsBulletBlockedCell(tx + 1, ty)) mask |= CoverEast;
                if (IsBulletBlockedCell(tx, ty + 1)) mask |= CoverSouth;
                if (IsBulletBlockedCell(tx - 1, ty)) mask |= CoverWest;
                _coverMask[idx] = mask;
            }
        }

        Version++;
    }

    public bool InBounds(int tx, int ty) =>
        tx >= 0 && ty >= 0 && tx < Width && ty < Height;

    public bool IsBlocked(int tx, int ty) =>
        !InBounds(tx, ty) || _blocked[ty * Width + tx];

    public bool IsBulletBlockedCell(int tx, int ty) =>
        !InBounds(tx, ty) || _bulletBlocked[ty * Width + tx];

    /// <summary>Tile-only bullet block check (matches CombatSystem.FirstWall tile pass).</summary>
    public bool IsBulletBlockedTile(int tx, int ty)
    {
        if (!InBounds(tx, ty))
            return true;
        var idx = ty * Width + tx;
        return _map.Collision[idx] && !_passThroughTileIds.Contains(_map.Tiles[idx]);
    }

    public float MoveCost(int tx, int ty) =>
        InBounds(tx, ty) ? _moveCost[ty * Width + tx] : 999f;

    public byte CoverMask(int tx, int ty) =>
        InBounds(tx, ty) ? _coverMask[ty * Width + tx] : (byte)0;

    public bool HasAnyCover(int tx, int ty) => CoverMask(tx, ty) != 0;

    /// <summary>Center of tile (tx, ty) in world pixels.</summary>
    public (float X, float Y) TileCenter(int tx, int ty) =>
        (tx * TileSize + TileSize * 0.5f, ty * TileSize + TileSize * 0.5f);

    /// <summary>Top-left world position for an NPC body centered in tile (tx, ty).</summary>
    public (float X, float Y) NpcOriginForTile(int tx, int ty) =>
        (tx * TileSize + (TileSize - Entities.Npc.BodyWidth) * 0.5f,
         ty * TileSize + (TileSize - Entities.Npc.BodyHeight) * 0.5f);

    /// <summary>
    /// Nearest walkable tile (respecting both TileMap.Collision and SolidBoxes) to (tileX, tileY).
    /// Prefers south first (exterior door apron convention), expanding up to <paramref name="maxRadius"/>.
    /// </summary>
    public (int X, int Y) ResolveWalkable(int tileX, int tileY, int maxRadius = 4)
    {
        if (!IsBlocked(tileX, tileY))
            return (tileX, tileY);

        ReadOnlySpan<(int dx, int dy)> near =
        [
            (0, 1), (0, -1), (-1, 0), (1, 0),
            (0, 2), (-1, 1), (1, 1), (-1, -1), (1, -1)
        ];
        foreach (var (dx, dy) in near)
        {
            var nx = tileX + dx;
            var ny = tileY + dy;
            if (!IsBlocked(nx, ny))
                return (nx, ny);
        }

        for (var r = 2; r <= maxRadius; r++)
        {
            for (var dy = -r; dy <= r; dy++)
            {
                for (var dx = -r; dx <= r; dx++)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dy) != r)
                        continue;
                    var nx = tileX + dx;
                    var ny = tileY + dy;
                    if (!IsBlocked(nx, ny))
                        return (nx, ny);
                }
            }
        }

        return (tileX, tileY);
    }

    /// <summary>Walkable apron tile adjacent to a door tile (doors themselves are solid tiles).</summary>
    public bool TryGetDoorApproach(Door door, out int ax, out int ay)
    {
        ReadOnlySpan<(int dx, int dy)> dirs = [(0, 1), (0, -1), (-1, 0), (1, 0)];
        foreach (var (dx, dy) in dirs)
        {
            var nx = door.X + dx;
            var ny = door.Y + dy;
            if (!IsBlocked(nx, ny))
            {
                ax = nx;
                ay = ny;
                return true;
            }
        }

        var (rx, ry) = ResolveWalkable(door.X, door.Y, maxRadius: 2);
        if (!IsBlocked(rx, ry))
        {
            ax = rx;
            ay = ry;
            return true;
        }

        ax = door.X;
        ay = door.Y;
        return false;
    }

    /// <summary>
    /// Exact line-of-sight test matching <see cref="CombatSystem"/> wall geometry:
    /// checks solid bullet-blocking tiles (Amanatides–Woo DDA) and all <see cref="TileMap.SolidBoxes"/>.
    /// </summary>
    public bool HasClearSight(float x0, float y0, float x1, float y1)
    {
        if (BulletSweep.SegmentTiles(_map, IsBulletBlockedTile, x0, y0, x1, y1, out _, out _, out _, out _, out _))
            return false;

        var boxes = _map.SolidBoxes;
        for (var i = 0; i < boxes.Count; i++)
        {
            var b = boxes[i];
            if (BulletSweep.SegmentAabb(x0, y0, x1, y1, b.X, b.Y, b.W, b.H, out _, out _, out _))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Checks whether an NPC body centered at (x0, y0) can walk straight to (x1, y1) without clipping
    /// any solid tile or prop hitbox (used for waypoint string-pulling).
    /// </summary>
    public bool HasClearWalkSegment(float x0, float y0, float x1, float y1)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.01f)
            return true;

        var hw = Entities.Npc.BodyWidth * 0.5f;
        var hh = Entities.Npc.BodyHeight * 0.5f;
        // Sample at half-tile intervals to test full body AABB against Collision.OverlapsSolid.
        var step = Math.Max(4f, TileSize * 0.4f);
        var count = Math.Max(1, (int)MathF.Ceiling(len / step));
        for (var i = 1; i <= count; i++)
        {
            var t = i / (float)count;
            var cx = x0 + dx * t;
            var cy = y0 + dy * t;
            if (Collision.OverlapsSolid(_map, cx - hw, cy - hh, Entities.Npc.BodyWidth, Entities.Npc.BodyHeight))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Preferred terrain costs aligned with <c>content/data/tile_kinds.json</c>.
    /// Sidewalks, plazas, and indoor floors cost 1.0; off-road grass/mud/rails cost more.
    /// </summary>
    public static float TerrainCostForTile(int tileId) => tileId switch
    {
        // Preferred walking surfaces: plaza, cobble, sidewalk, interior floors, platform
        3 or 9 or 11 or 25 or 26 or 27 or 33 or 36 or 37 or 38 => 1.0f,
        // Secondary hard surfaces: path, gravel, asphalt, dock
        2 or 10 or 12 or 22 => 1.15f,
        // Off-road: grass, dirt, sand, flowers
        1 or 8 or 13 or 16 => 1.55f,
        // Rough / awkward: mud, tallgrass, rubble, hazard paint
        14 or 15 or 23 or 39 => 2.4f,
        // Railway ballast/tracks: strongly avoid during calm walking
        21 => 3.2f,
        _ => 1.2f
    };
}
