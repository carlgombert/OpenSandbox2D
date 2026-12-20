using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Arena;

public enum RoyaleChestState
{
    Closed = 0,
    Open = 1
}

/// <summary>A chest on the map. Supply drops fall from the sky first (<see cref="DropHeight"/> above the ground).</summary>
public sealed class RoyaleChest
{
    public int Id { get; }
    public string Kind { get; }
    /// <summary>Feet point in world pixels.</summary>
    public float X { get; }
    public float Y { get; }
    public RoyaleChestState State { get; set; }
    /// <summary>Seconds since it opened (drives the lid and the light burst).</summary>
    public float OpenAge { get; set; }
    /// <summary>Best tier inside, set when opened: the colour of the light burst.</summary>
    public RoyaleRarity BestRarity { get; set; }
    /// <summary>Pixels above the ground while a supply drop is still coming down.</summary>
    public float DropHeight { get; set; }
    /// <summary>Who is opening it right now and how far along (host only).</summary>
    public string OpenerKey { get; set; } = "";
    public float OpenProgress { get; set; }
    public float Age { get; set; }

    public bool IsOpen => State == RoyaleChestState.Open;
    public bool Landed => DropHeight <= 0f;

    public RoyaleChest(int id, string kind, float x, float y)
    {
        Id = id;
        Kind = kind;
        X = x;
        Y = y;
    }
}

/// <summary>An item lying on the ground. Weapons remember the rounds in their magazine (<see cref="Loaded"/>).</summary>
public sealed class RoyaleLootItem
{
    public int Id { get; }
    public string ItemId { get; }
    public int Count { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    /// <summary>Height above the ground during the pop-out arc.</summary>
    public float Z { get; set; }
    public float Vz { get; set; }
    public float Age { get; set; }
    /// <summary>Rounds in a dropped weapon's magazine; -1 = a full magazine.</summary>
    public int Loaded { get; set; } = -1;
    /// <summary>Seconds before walking over it collects it (so a dropped item is not grabbed straight back).</summary>
    public float PickupDelay { get; set; }
    public bool Alive { get; set; } = true;
    public bool Landed => Z <= 0f && Vz == 0f;

    public RoyaleLootItem(int id, string itemId, int count, float x, float y)
    {
        Id = id;
        ItemId = itemId;
        Count = Math.Max(1, count);
        X = x;
        Y = y;
    }
}

public enum RoyaleWorldEventKind
{
    LootSpawned,
    LootRemoved,
    LootChanged,
    ChestOpened,
    ChestAdded
}

public readonly record struct RoyaleWorldEvent(RoyaleWorldEventKind Kind, int Id);

/// <summary>
/// Chests and loose loot on the Battle Royale map (pure). The host owns it; LAN guests mirror it from the
/// host's messages. Loot pops out of chests and bodies in short arcs and settles on the ground.
/// </summary>
public sealed class RoyaleWorld
{
    public const float Gravity = 520f;
    public const float GroundFriction = 7f;
    public const float SupplyDropFallSpeed = 34f;

    private readonly List<RoyaleChest> _chests = new();
    private readonly List<RoyaleLootItem> _loot = new();
    private readonly List<RoyaleWorldEvent> _events = new();
    private readonly Random _rng;
    private int _nextLootId = 1;
    private int _nextChestId = 1;

    public RoyaleWorld(int seed = 7) => _rng = new Random(seed);

    public IReadOnlyList<RoyaleChest> Chests => _chests;
    public IReadOnlyList<RoyaleLootItem> Loot => _loot;
    /// <summary>What changed since <see cref="ClearEvents"/> (the host sends these to LAN guests).</summary>
    public IReadOnlyList<RoyaleWorldEvent> Events => _events;

    public void ClearEvents() => _events.Clear();

    public RoyaleChest AddChest(string kind, float x, float y, float dropHeight = 0f, int? id = null)
    {
        var c = new RoyaleChest(id ?? _nextChestId, kind, x, y) { DropHeight = dropHeight };
        _nextChestId = Math.Max(_nextChestId, c.Id + 1);
        _chests.Add(c);
        _events.Add(new RoyaleWorldEvent(RoyaleWorldEventKind.ChestAdded, c.Id));
        return c;
    }

    public RoyaleChest? FindChest(int id) => _chests.Find(c => c.Id == id);

    public RoyaleLootItem? FindLoot(int id) => _loot.Find(l => l.Id == id && l.Alive);

    /// <summary>Drops an item. With <paramref name="pop"/>, it flies out in a short arc toward <paramref name="dirX"/>,<paramref name="dirY"/>.</summary>
    public RoyaleLootItem Spawn(string itemId, int count, float x, float y, bool pop = true,
        float dirX = 0f, float dirY = 1f, int loaded = -1, float pickupDelay = 0f, int? id = null)
    {
        var item = new RoyaleLootItem(id ?? _nextLootId, itemId, count, x, y)
        {
            Loaded = loaded,
            PickupDelay = pickupDelay
        };
        _nextLootId = Math.Max(_nextLootId, item.Id + 1);
        if (pop)
        {
            float len = MathF.Sqrt(dirX * dirX + dirY * dirY);
            if (len < 0.01f) { dirX = 0f; dirY = 1f; len = 1f; }
            float speed = 38f + (float)_rng.NextDouble() * 26f;
            item.Vx = dirX / len * speed;
            item.Vy = dirY / len * speed;
            item.Z = 2f;
            item.Vz = 95f + (float)_rng.NextDouble() * 40f;
        }
        _loot.Add(item);
        _events.Add(new RoyaleWorldEvent(RoyaleWorldEventKind.LootSpawned, item.Id));
        return item;
    }

    /// <summary>Spills a chest's (or a body's) items in a fan, the first ones flying furthest.</summary>
    public void Spill(IReadOnlyList<ItemStack> items, float x, float y, float facingX = 0f, float facingY = 1f,
        float spread = MathF.PI * 1.1f, IReadOnlyDictionary<string, int>? loaded = null, float pickupDelay = 0.35f)
    {
        if (items.Count == 0) return;
        float baseAngle = MathF.Atan2(facingY, facingX);
        for (int i = 0; i < items.Count; i++)
        {
            float t = items.Count == 1 ? 0.5f : i / (float)(items.Count - 1);
            float a = baseAngle + (t - 0.5f) * spread + ((float)_rng.NextDouble() - 0.5f) * 0.25f;
            int ld = -1;
            if (loaded is not null && RoyaleCatalog.TryParseWeapon(items[i].Id, out var wid, out _) && loaded.TryGetValue(wid, out int l))
                ld = l;
            Spawn(items[i].Id, items[i].Count, x, y, pop: true, MathF.Cos(a), MathF.Sin(a), ld, pickupDelay);
        }
    }

    /// <summary>Marks a chest open and spills <paramref name="items"/> out of its front.</summary>
    public void OpenChest(RoyaleChest chest, IReadOnlyList<ItemStack> items)
    {
        if (chest.IsOpen) return;
        chest.State = RoyaleChestState.Open;
        chest.OpenAge = 0f;
        chest.OpenerKey = "";
        chest.OpenProgress = 0f;
        chest.BestRarity = BestRarity(items);
        _events.Add(new RoyaleWorldEvent(RoyaleWorldEventKind.ChestOpened, chest.Id));
        Spill(items, chest.X, chest.Y + 3f, 0f, 1f);
    }

    /// <summary>LAN guest: the host opened a chest; its loot arrives as separate spawn messages.</summary>
    public void MarkOpened(int chestId, RoyaleRarity best)
    {
        if (FindChest(chestId) is not { } c || c.IsOpen) return;
        c.State = RoyaleChestState.Open;
        c.OpenAge = 0f;
        c.BestRarity = best;
        c.OpenProgress = 0f;
        c.OpenerKey = "";
    }

    public static RoyaleRarity BestRarity(IReadOnlyList<ItemStack> items)
    {
        var best = RoyaleRarity.Common;
        foreach (var s in items)
            if (RoyaleCatalog.TryParseWeapon(s.Id, out _, out var r) && r > best)
                best = r;
        return best;
    }

    public bool Remove(int lootId)
    {
        var item = FindLoot(lootId);
        if (item is null) return false;
        item.Alive = false;
        _loot.Remove(item);
        _events.Add(new RoyaleWorldEvent(RoyaleWorldEventKind.LootRemoved, lootId));
        return true;
    }

    /// <summary>Part of a stack was picked up; the rest stays on the ground.</summary>
    public void SetCount(int lootId, int count)
    {
        if (FindLoot(lootId) is not { } item) return;
        if (count <= 0)
        {
            Remove(lootId);
            return;
        }
        item.Count = count;
        _events.Add(new RoyaleWorldEvent(RoyaleWorldEventKind.LootChanged, lootId));
    }

    public RoyaleChest? NearestClosedChest(float x, float y, float range)
    {
        RoyaleChest? best = null;
        float bestD = range * range;
        foreach (var c in _chests)
        {
            if (c.IsOpen || !c.Landed) continue;
            float dx = c.X - x, dy = c.Y - y;
            float d = dx * dx + dy * dy;
            if (d <= bestD)
            {
                bestD = d;
                best = c;
            }
        }
        return best;
    }

    public RoyaleLootItem? NearestLoot(float x, float y, float range, Func<RoyaleLootItem, bool>? filter = null)
    {
        RoyaleLootItem? best = null;
        float bestD = range * range;
        foreach (var l in _loot)
        {
            if (!l.Alive || !l.Landed || (filter is not null && !filter(l))) continue;
            float dx = l.X - x, dy = l.Y - y;
            float d = dx * dx + dy * dy;
            if (d <= bestD)
            {
                bestD = d;
                best = l;
            }
        }
        return best;
    }

    /// <summary>Arcs, bounces and settles loot; ages chests; brings supply drops down.</summary>
    public void Step(float dt, Func<float, float, bool>? blocked = null)
    {
        foreach (var c in _chests)
        {
            c.Age += dt;
            if (c.IsOpen) c.OpenAge += dt;
            if (c.DropHeight > 0f)
                c.DropHeight = MathF.Max(0f, c.DropHeight - SupplyDropFallSpeed * dt);
        }

        foreach (var l in _loot)
        {
            l.Age += dt;
            l.PickupDelay = MathF.Max(0f, l.PickupDelay - dt);
            if (l.Landed && l.Vx == 0f && l.Vy == 0f)
                continue;

            float nx = l.X + l.Vx * dt;
            float ny = l.Y + l.Vy * dt;
            if (blocked is not null && blocked(nx, ny))
            {
                l.Vx *= -0.3f;
                l.Vy *= -0.3f;
            }
            else
            {
                l.X = nx;
                l.Y = ny;
            }

            if (l.Z > 0f || l.Vz != 0f)
            {
                l.Vz -= Gravity * dt;
                l.Z += l.Vz * dt;
                if (l.Z <= 0f)
                {
                    l.Z = 0f;
                    if (MathF.Abs(l.Vz) > 60f)
                    {
                        l.Vz = -l.Vz * 0.32f;   // one small bounce
                        l.Vx *= 0.6f;
                        l.Vy *= 0.6f;
                    }
                    else
                    {
                        l.Vz = 0f;
                    }
                }
            }
            else
            {
                float k = MathF.Exp(-GroundFriction * dt);
                l.Vx *= k;
                l.Vy *= k;
                if (MathF.Abs(l.Vx) < 2f && MathF.Abs(l.Vy) < 2f)
                {
                    l.Vx = 0f;
                    l.Vy = 0f;
                }
            }
        }
    }

    /// <summary>LAN guest: place a loot item exactly as the host has it (already landed).</summary>
    public void MirrorSpawn(int id, string itemId, int count, float x, float y, int loaded, float vx, float vy, float vz)
    {
        if (FindLoot(id) is not null) return;
        var item = new RoyaleLootItem(id, itemId, count, x, y) { Loaded = loaded, Vx = vx, Vy = vy, Vz = vz, Z = vz > 0f ? 2f : 0f };
        _nextLootId = Math.Max(_nextLootId, id + 1);
        _loot.Add(item);
    }

    public void MirrorRemove(int id)
    {
        if (FindLoot(id) is { } item)
        {
            item.Alive = false;
            _loot.Remove(item);
        }
    }
}
