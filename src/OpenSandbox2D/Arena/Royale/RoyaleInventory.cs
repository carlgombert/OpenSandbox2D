using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Arena;

public enum RoyaleTakeResult
{
    Nothing,
    Taken,
    /// <summary>Some of the stack fit; the rest stays on the ground.</summary>
    Partial,
    /// <summary>A weapon went in and the held one came out (it goes on the ground).</summary>
    Swapped,
    /// <summary>No room (weapon limit, or a full bag).</summary>
    Full
}

/// <summary>
/// Battle Royale rules on top of the normal <see cref="Inventory"/> (pure): at most
/// <see cref="RoyaleCatalog.MaxWeapons"/> guns, one of each kind, guns and heals to the hotbar first, and ammo
/// to the kit's <see cref="RoyaleAmmoPouch"/> (no slot); reloads draw from the pouch.
/// </summary>
public static class RoyaleInventory
{
    public static int WeaponCount(Inventory inv, RoyaleCatalog catalog)
    {
        int n = 0;
        for (int i = 0; i < Inventory.Size; i++)
            if (inv[i] is { } s && catalog.IsWeaponItem(s.Id))
                n++;
        return n;
    }

    /// <summary>The slot holding a gun of this kind (any tier), or -1.</summary>
    public static int SlotOfWeapon(Inventory inv, string weaponId)
    {
        for (int i = 0; i < Inventory.Size; i++)
            if (inv[i] is { } s && RoyaleCatalog.TryParseWeapon(s.Id, out var w, out _) &&
                string.Equals(w, weaponId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    /// <summary>Every gun carried, hotbar first: (slot, weapon id, tier).</summary>
    public static List<(int Slot, string WeaponId, RoyaleRarity Rarity)> Weapons(Inventory inv, RoyaleCatalog catalog)
    {
        var list = new List<(int, string, RoyaleRarity)>();
        for (int i = 0; i < Inventory.Size; i++)
            if (inv[i] is { } s && catalog.IsWeaponItem(s.Id) && RoyaleCatalog.TryParseWeapon(s.Id, out var w, out var r))
                list.Add((i, w, r));
        return list;
    }

    /// <summary>Ammo types the guns carried shoot (for smart loot).</summary>
    public static HashSet<string> AmmoTypesCarried(Inventory inv, RoyaleCatalog catalog)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, w, _) in Weapons(inv, catalog))
            if (catalog.WeaponDef(w) is { } d)
                set.Add(d.AmmoType);
        return set;
    }

    public static int Reserve(RoyaleKit kit, RoyaleCatalog catalog, string weaponId) =>
        catalog.AmmoForWeapon(weaponId) is { } a ? kit.Ammo.Get(a.ItemId) : 0;

    /// <summary>Takes up to <paramref name="wanted"/> rounds for a reload; returns how many it got.</summary>
    public static int DrawAmmo(RoyaleKit kit, RoyaleCatalog catalog, string weaponId, int wanted)
    {
        if (wanted <= 0 || catalog.AmmoForWeapon(weaponId) is not { } a)
            return 0;
        return kit.Ammo.Take(a.ItemId, wanted);
    }

    /// <summary>
    /// Adds items to the slots, hotbar first. Returns how many did not fit. Never breaks the weapon rules (use
    /// <see cref="TryTake"/> for guns), and ammo belongs in the pouch, not here.
    /// </summary>
    public static int Give(Inventory inv, RoyaleCatalog catalog, string itemId, int amount)
    {
        if (amount <= 0) return 0;
        int max = inv.MaxStackOf(itemId);
        int left = amount;
        for (int i = 0; i < Inventory.Size && left > 0; i++)
        {
            if (inv[i] is { } s && string.Equals(s.Id, itemId, StringComparison.OrdinalIgnoreCase) && s.Count < max)
            {
                int add = Math.Min(left, max - s.Count);
                inv.Set(i, s with { Count = s.Count + add });
                left -= add;
            }
        }

        for (int i = 0; i < Inventory.Size; i++)
        {
            if (left <= 0) break;
            if (inv[i] is null)
            {
                int add = Math.Min(left, max);
                inv.Set(i, new ItemStack(itemId, add));
                left -= add;
            }
        }

        return left;
    }

    /// <summary>
    /// Picks up a ground item. A gun of a kind already carried replaces it (the old one is returned to drop);
    /// with the gun limit reached, the gun in the selected slot (or the first gun) is swapped out.
    /// </summary>
    public static RoyaleTakeResult TryTake(
        RoyaleKit kit,
        RoyaleCatalog catalog,
        string itemId,
        int count,
        out int taken,
        out ItemStack? swappedOut,
        out int swappedSlot)
    {
        taken = 0;
        swappedOut = null;
        swappedSlot = -1;
        if (count <= 0) return RoyaleTakeResult.Nothing;
        var inv = kit.Inventory;

        if (catalog.IsAmmoItem(itemId))
        {
            taken = kit.Ammo.Add(itemId, count);
            return taken == 0 ? RoyaleTakeResult.Full : taken < count ? RoyaleTakeResult.Partial : RoyaleTakeResult.Taken;
        }

        if (catalog.IsWeaponItem(itemId) && RoyaleCatalog.TryParseWeapon(itemId, out var weaponId, out _))
        {
            int same = SlotOfWeapon(inv, weaponId);
            int target = -1;
            if (same >= 0)
            {
                target = same;
            }
            else if (WeaponCount(inv, catalog) >= catalog.MaxWeapons)
            {
                int sel = inv.SelectedHotbar;
                target = inv[sel] is { } held && catalog.IsWeaponItem(held.Id) ? sel : Weapons(inv, catalog)[0].Slot;
            }

            if (target >= 0)
            {
                swappedOut = inv[target];
                swappedSlot = target;
                inv.Set(target, new ItemStack(itemId, 1));
                taken = 1;
                return RoyaleTakeResult.Swapped;
            }

            // Hotbar first, else anywhere.
            for (int i = 0; i < Inventory.Size; i++)
            {
                if (inv[i] is null)
                {
                    inv.Set(i, new ItemStack(itemId, 1));
                    taken = 1;
                    return RoyaleTakeResult.Taken;
                }
            }
            return RoyaleTakeResult.Full;
        }

        int left = Give(inv, catalog, itemId, count);
        taken = count - left;
        return taken == 0 ? RoyaleTakeResult.Full : left > 0 ? RoyaleTakeResult.Partial : RoyaleTakeResult.Taken;
    }

    /// <summary>True when walking over the item should collect it without a key press (ammo and heals with room).</summary>
    public static bool AutoPickup(RoyaleKit kit, RoyaleCatalog catalog, string itemId) =>
        catalog.IsAmmoItem(itemId) ? kit.Ammo.Room(itemId) > 0
        : catalog.IsConsumable(itemId) && kit.Inventory.Room(itemId) > 0;

    /// <summary>
    /// Whether a bot (or the autopicker) wants this gun: it fills an empty gun slot, or beats the worst gun of a
    /// different kind, or is a higher tier of a kind already carried.
    /// </summary>
    public static bool IsUpgrade(Inventory inv, RoyaleCatalog catalog, string itemId)
    {
        if (!RoyaleCatalog.TryParseWeapon(itemId, out var w, out var r) || catalog.WeaponDef(w) is null)
            return false;
        var guns = Weapons(inv, catalog);
        foreach (var g in guns)
            if (string.Equals(g.WeaponId, w, StringComparison.OrdinalIgnoreCase))
                return r > g.Rarity;
        if (guns.Count < catalog.MaxWeapons)
            return true;
        int worst = guns.Min(g => WeaponScore(g.WeaponId, g.Rarity));
        return WeaponScore(w, r) > worst + 6;
    }

    /// <summary>Rough worth of a gun for bots: its class, then its tier.</summary>
    public static int WeaponScore(string weaponId, RoyaleRarity rarity)
    {
        int baseScore = weaponId switch
        {
            "rifle" or "burst_rifle" or "as_val" => 40,
            "battle_rifle" or "lmg" => 42,
            "auto_shotgun" or "shotgun" => 38,
            "smg" => 34,
            "sniper" or "bolt_sniper" => 33,
            "rpg" => 30,
            "sawed_off" => 28,
            "stechkin" => 24,
            "revolver" => 22,
            "crossbow" => 20,
            "pb_pistol" or "pistol" => 16,
            _ => 18
        };
        return baseScore + (int)rarity * 5;
    }
}
