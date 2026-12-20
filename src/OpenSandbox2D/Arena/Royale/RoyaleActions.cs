using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Arena;

public enum RoyaleChestTick
{
    None,
    Opening,
    Opened
}

/// <summary>What a pickup did, for the HUD feed and sounds.</summary>
public readonly record struct RoyalePickup(RoyaleTakeResult Result, string ItemId, int Count, string? SwappedItemId = null)
{
    public bool Took => Result is RoyaleTakeResult.Taken or RoyaleTakeResult.Partial or RoyaleTakeResult.Swapped;
}

/// <summary>
/// What a fighter does with the loot layer (pure, host side): pick up, drop, open a chest, use a heal, and spill
/// everything on elimination. Guns keep their magazine across the ground through <see cref="RoyaleKit.Loaded"/>.
/// </summary>
public static class RoyaleActions
{
    /// <summary>Seconds a dropped or swapped item sits before anyone can take it.</summary>
    public const float DropPickupDelay = 0.6f;

    public static RoyalePickup Pickup(RoyaleMatch royale, RoyaleKit kit, RoyaleLootItem item)
    {
        if (!item.Alive || item.PickupDelay > 0f)
            return new RoyalePickup(RoyaleTakeResult.Nothing, item.ItemId, 0);
        var cat = royale.Catalog;
        bool isGun = RoyaleCatalog.TryParseWeapon(item.ItemId, out var gunId, out _);

        // A swapped gun's rounds must be read before the new gun of the same kind overwrites them.
        var result = RoyaleInventory.TryTake(kit, cat, item.ItemId, item.Count, out int taken, out var swapped, out _);
        if (taken <= 0)
            return new RoyalePickup(result, item.ItemId, 0);

        string? swappedId = null;
        if (swapped is { } old)
        {
            swappedId = old.Id;
            int oldLoaded = -1;
            if (RoyaleCatalog.TryParseWeapon(old.Id, out var oldGun, out _) && kit.Loaded.TryGetValue(oldGun, out int l))
            {
                oldLoaded = l;
                kit.Loaded.Remove(oldGun);
            }
            royale.World.Spawn(old.Id, old.Count, item.X, item.Y, pop: true, 0.3f, 1f, oldLoaded, DropPickupDelay);
        }

        if (isGun)
        {
            if (item.Loaded >= 0) kit.Loaded[gunId] = item.Loaded;
            else kit.Loaded.Remove(gunId);
        }

        royale.World.SetCount(item.Id, item.Count - taken);
        return new RoyalePickup(result, item.ItemId, taken, swappedId);
    }

    /// <summary>Drops up to <paramref name="count"/> from an inventory slot in front of the fighter.</summary>
    public static RoyaleLootItem? Drop(RoyaleMatch royale, RoyaleKit kit, int slot, int count, float x, float y, float dirX, float dirY)
    {
        if (kit.Inventory[slot] is not { } stack || count <= 0)
            return null;
        var taken = kit.Inventory.TakeFromSlot(slot, Math.Min(count, stack.Count));
        if (taken is not { } t)
            return null;
        int loaded = -1;
        if (RoyaleCatalog.TryParseWeapon(t.Id, out var gun, out _) && kit.Loaded.TryGetValue(gun, out int l))
        {
            loaded = l;
            kit.Loaded.Remove(gun);
        }
        if (string.Equals(kit.UsingItemId, t.Id, StringComparison.OrdinalIgnoreCase) && !kit.Inventory.Has(t.Id))
            kit.CancelUse();
        return royale.World.Spawn(t.Id, t.Count, x, y, pop: true, dirX, dirY, loaded, DropPickupDelay);
    }

    /// <summary>Everything the fighter carried bursts out around where they fell.</summary>
    public static void SpillAll(RoyaleMatch royale, RoyaleKit kit, float x, float y)
    {
        var loaded = new Dictionary<string, int>(kit.Loaded, StringComparer.OrdinalIgnoreCase);
        var items = kit.DropAll();
        kit.Loaded.Clear();
        royale.World.Spill(items, x, y, 0f, 1f, MathF.PI * 2f, loaded, pickupDelay: 0.4f);
    }

    /// <summary>
    /// One frame of holding the interact key at a chest. Letting go (or walking off) loses the progress, like
    /// any held action. Returns <see cref="RoyaleChestTick.Opened"/> on the frame it opens.
    /// </summary>
    public static RoyaleChestTick StepChest(RoyaleMatch royale, RoyaleKit kit, string openerKey, RoyaleChest? chest, bool holding, float dt)
    {
        if (chest is null || chest.IsOpen || !chest.Landed)
        {
            ReleaseChest(royale, kit, openerKey);
            return RoyaleChestTick.None;
        }
        if (!holding || (chest.OpenerKey.Length > 0 && !string.Equals(chest.OpenerKey, openerKey, StringComparison.OrdinalIgnoreCase)))
        {
            ReleaseChest(royale, kit, openerKey);
            return RoyaleChestTick.None;
        }

        if (kit.OpeningChestId != chest.Id)
            ReleaseChest(royale, kit, openerKey);
        kit.OpeningChestId = chest.Id;
        chest.OpenerKey = openerKey;
        chest.OpenProgress += dt;
        float need = royale.Catalog.Chest(chest.Kind).OpenSeconds;
        if (chest.OpenProgress < need)
            return RoyaleChestTick.Opening;

        royale.OpenChest(chest, RoyaleInventory.AmmoTypesCarried(kit.Inventory, royale.Catalog));
        kit.ChestsOpened++;
        kit.OpeningChestId = -1;
        return RoyaleChestTick.Opened;
    }

    public static void ReleaseChest(RoyaleMatch royale, RoyaleKit kit, string openerKey)
    {
        if (kit.OpeningChestId < 0)
            return;
        if (royale.World.FindChest(kit.OpeningChestId) is { } c && string.Equals(c.OpenerKey, openerKey, StringComparison.OrdinalIgnoreCase))
        {
            c.OpenerKey = "";
            c.OpenProgress = 0f;
        }
        kit.OpeningChestId = -1;
    }

    /// <summary>Starts using a heal or shield item when it would help. False when it would do nothing.</summary>
    public static bool BeginUse(RoyaleCatalog catalog, RoyaleKit kit, string itemId, int health, int maxHealth, int shield)
    {
        if (catalog.Consumable(itemId) is not { } def || !kit.Inventory.Has(itemId))
            return false;
        if (!RoyaleConsumables.CanUse(def, health, maxHealth, shield))
            return false;
        if (string.Equals(kit.UsingItemId, itemId, StringComparison.OrdinalIgnoreCase))
            return true;
        kit.UsingItemId = itemId;
        kit.UseProgress = 0f;
        kit.UseSeconds = def.UseSeconds;
        return true;
    }

    /// <summary>
    /// Advances a heal in progress. On completion takes one item and returns the new health and shield.
    /// </summary>
    public static bool StepUse(RoyaleCatalog catalog, RoyaleKit kit, float dt, int health, int maxHealth, int shield,
        out int newHealth, out int newShield, out RoyaleConsumableDef? used)
    {
        newHealth = health;
        newShield = shield;
        used = null;
        if (!kit.IsUsing)
            return false;
        if (catalog.Consumable(kit.UsingItemId) is not { } def || !kit.Inventory.Has(kit.UsingItemId) ||
            !RoyaleConsumables.CanUse(def, health, maxHealth, shield))
        {
            kit.CancelUse();
            return false;
        }

        kit.UseProgress += dt;
        if (kit.UseProgress < kit.UseSeconds)
            return false;

        kit.Inventory.TryTake(def.ItemId, 1);
        (newHealth, newShield) = RoyaleConsumables.Apply(def, health, maxHealth, shield);
        used = def;
        kit.CancelUse();
        return true;
    }

    /// <summary>Whether a bot (or the auto-pickup) wants a ground item.</summary>
    public static bool Wants(RoyaleCatalog catalog, RoyaleKit kit, string itemId)
    {
        if (catalog.IsWeaponItem(itemId))
            return RoyaleInventory.IsUpgrade(kit.Inventory, catalog, itemId);
        if (catalog.AmmoByItem(itemId) is { } ammo)
        {
            if (kit.Ammo.Room(itemId) <= 0) return false;
            foreach (var g in RoyaleInventory.Weapons(kit.Inventory, catalog))
                if (catalog.AmmoForWeapon(g.WeaponId) is { } a && a.Type == ammo.Type)
                    return true;
            return kit.Ammo.Get(itemId) < ammo.Pickup;   // a little of any ammo, for the next gun
        }
        return catalog.IsConsumable(itemId) && kit.Inventory.Room(itemId) > 0;
    }
}
