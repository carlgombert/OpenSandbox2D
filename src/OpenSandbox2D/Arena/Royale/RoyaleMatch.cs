using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Arena;

public enum RoyaleMatchEventKind
{
    /// <summary>A new safe circle is shown; it starts closing in <see cref="RoyaleMatchEvent.Value"/> seconds.</summary>
    StormWait,
    StormShrink,
    SupplyDrop
}

public readonly record struct RoyaleMatchEvent(RoyaleMatchEventKind Kind, float X = 0f, float Y = 0f, int Value = 0);

/// <summary>
/// The Battle Royale layer of an Arena match (pure): storm, chests and ground loot, and each fighter's kit.
/// The host seeds and steps it; a LAN guest mirrors the host's world and storm.
/// </summary>
public sealed class RoyaleMatch
{
    public const float SupplyDropHeight = 230f;
    public const float ChestReach = 22f;
    public const float LootReach = 18f;

    private readonly Random _rng;
    private readonly Func<float, float, bool> _walkable;
    private readonly List<RoyaleMatchEvent> _events = new();

    public RoyaleCatalog Catalog { get; }
    public RoyaleMapDef Map { get; }
    public RoyaleStorm Storm { get; }
    public RoyaleWorld World { get; }
    public int TileSize { get; }
    public float WorldWidth { get; }
    public float WorldHeight { get; }
    public bool RichLoot { get; }
    public IReadOnlyList<RoyaleMatchEvent> Events => _events;

    public RoyaleMatch(
        RoyaleCatalog catalog,
        RoyaleMapDef map,
        int tileSize,
        int mapWidthTiles,
        int mapHeightTiles,
        int seed,
        float stormTimeScale,
        bool richLoot,
        Func<float, float, bool>? walkable = null)
    {
        Catalog = catalog;
        Map = map;
        TileSize = Math.Max(1, tileSize);
        WorldWidth = mapWidthTiles * TileSize;
        WorldHeight = mapHeightTiles * TileSize;
        RichLoot = richLoot;
        _rng = new Random(seed ^ 0x5a17);
        _walkable = walkable ?? ((_, _) => true);
        World = new RoyaleWorld(seed + 11);
        Storm = new RoyaleStorm(catalog.Storm, WorldWidth, WorldHeight, seed + 23, stormTimeScale, catalog.OuterStormDamage, _walkable);
        Storm.WaitStarted += OnStormWait;
        Storm.ShrinkStarted += s => _events.Add(new RoyaleMatchEvent(RoyaleMatchEventKind.StormShrink, s.NextX, s.NextY, (int)MathF.Ceiling(s.Timer)));
    }

    public static float StormScale(int pace) => pace switch
    {
        0 => 0.75f,
        2 => 1.35f,
        _ => 1f
    };

    public void ClearEvents() => _events.Clear();

    /// <summary>Host: roll which chests stand this match and what lies on the floor spots.</summary>
    public void SeedLoot()
    {
        float bonus = RichLoot ? 0.2f : 0f;
        foreach (var spot in Map.ChestSpots)
        {
            if (_rng.NextDouble() >= Math.Clamp(spot.Chance + bonus, 0f, 1f))
                continue;
            string kind = Catalog.HasChest(spot.Kind) ? spot.Kind : Catalog.Chests[0].Kind;
            World.AddChest(kind, (spot.X + 0.5f) * TileSize, (spot.Y + 1f) * TileSize - 2f);
        }

        double floorChance = RichLoot ? 0.85 : 0.6;
        foreach (var f in Map.FloorSpots)
        {
            if (_rng.NextDouble() >= floorChance)
                continue;
            var items = RoyaleLoot.RollFloor(Catalog, _rng);
            float x = (f.X + 0.5f) * TileSize;
            float y = (f.Y + 0.5f) * TileSize;
            for (int i = 0; i < items.Count; i++)
                World.Spawn(items[i].Id, items[i].Count, x + i * 7f - (items.Count - 1) * 3.5f, y + (i % 2) * 3f, pop: false);
        }
        World.ClearEvents();
    }

    /// <summary>Host: storm, supply drops, loot physics.</summary>
    public void Step(float dt)
    {
        Storm.Step(dt);
        World.Step(dt, (x, y) => !_walkable(x, y));
    }

    /// <summary>Guest: loot physics and storm motion between the host's storm snapshots.</summary>
    public void StepGuest(float dt)
    {
        Storm.Step(dt);
        World.Step(dt, (x, y) => !_walkable(x, y));
    }

    /// <summary>Rolls the contents of a chest for an opener carrying the given ammo types, and opens it.</summary>
    public List<ItemStack> OpenChest(RoyaleChest chest, IReadOnlyCollection<string>? openerAmmo)
    {
        var items = RoyaleLoot.RollChest(Catalog, Catalog.Chest(chest.Kind), _rng, openerAmmo);
        World.OpenChest(chest, items);
        return items;
    }

    /// <summary>A bot's landing: a weighted point of interest, a little off its centre, on walkable ground.</summary>
    public (float X, float Y) PickBotLanding()
    {
        if (Map.Pois.Count > 0)
        {
            int total = Map.Pois.Sum(p => Math.Max(1, p.LootWeight));
            int pick = _rng.Next(total);
            foreach (var poi in Map.Pois)
            {
                pick -= Math.Max(1, poi.LootWeight);
                if (pick >= 0) continue;
                for (int i = 0; i < 16; i++)
                {
                    float a = (float)(_rng.NextDouble() * Math.PI * 2);
                    float d = (float)_rng.NextDouble() * poi.Radius * TileSize;
                    float x = (poi.X + 0.5f) * TileSize + MathF.Cos(a) * d;
                    float y = (poi.Y + 0.5f) * TileSize + MathF.Sin(a) * d;
                    if (_walkable(x, y))
                        return (x, y);
                }
                break;
            }
        }
        return RandomLanding();
    }

    /// <summary>Anywhere walkable (players who never clicked the map land on a random landing spot).</summary>
    public (float X, float Y) RandomLanding()
    {
        if (Map.LandingSpots.Count > 0)
        {
            var s = Map.LandingSpots[_rng.Next(Map.LandingSpots.Count)];
            return ((s.X + 0.5f) * TileSize, (s.Y + 0.5f) * TileSize);
        }
        for (int i = 0; i < 64; i++)
        {
            float x = (float)_rng.NextDouble() * WorldWidth;
            float y = (float)_rng.NextDouble() * WorldHeight;
            if (_walkable(x, y))
                return (x, y);
        }
        return (WorldWidth * 0.5f, WorldHeight * 0.5f);
    }

    /// <summary>The nearest walkable point to a clicked landing (the spiral search stops at 6 tiles).</summary>
    public (float X, float Y) ResolveLanding(float x, float y)
    {
        x = Math.Clamp(x, TileSize * 3f, WorldWidth - TileSize * 3f);
        y = Math.Clamp(y, TileSize * 3f, WorldHeight - TileSize * 3f);
        if (_walkable(x, y))
            return (x, y);
        for (int r = 1; r <= 6; r++)
        for (int dy = -r; dy <= r; dy++)
        for (int dx = -r; dx <= r; dx++)
        {
            if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
            float px = x + dx * TileSize, py = y + dy * TileSize;
            if (_walkable(px, py))
                return (px, py);
        }
        return RandomLanding();
    }

    public string? PoiNameAt(float x, float y)
    {
        foreach (var p in Map.Pois)
        {
            float dx = x / TileSize - p.X, dy = y / TileSize - p.Y;
            if (dx * dx + dy * dy <= p.Radius * p.Radius)
                return p.NameEn;
        }
        return null;
    }

    private void OnStormWait(RoyaleStorm s)
    {
        _events.Add(new RoyaleMatchEvent(RoyaleMatchEventKind.StormWait, s.NextX, s.NextY, (int)MathF.Ceiling(s.Timer)));
        // Supply drops come down inside the next circle in the middle phases.
        if (s.Phase is >= 1 and <= 3 && Catalog.HasChest("supply_drop"))
        {
            for (int i = 0; i < 24; i++)
            {
                float a = (float)(_rng.NextDouble() * Math.PI * 2);
                float d = MathF.Sqrt((float)_rng.NextDouble()) * s.NextRadius * 0.8f;
                float x = s.NextX + MathF.Cos(a) * d;
                float y = s.NextY + MathF.Sin(a) * d;
                if (!_walkable(x, y) || !_walkable(x - 8f, y) || !_walkable(x + 8f, y))
                    continue;
                World.AddChest("supply_drop", x, y, SupplyDropHeight);
                _events.Add(new RoyaleMatchEvent(RoyaleMatchEventKind.SupplyDrop, x, y));
                break;
            }
        }
    }
}
