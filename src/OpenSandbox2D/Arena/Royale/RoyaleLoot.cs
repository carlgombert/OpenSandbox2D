using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Rolls what a chest, a floor spot or a supply drop holds. Seeded and pure: the same seed gives the same loot.
/// "Smart" ammo leans toward the ammo types the opener's guns use, so a gun is rarely left without rounds.
/// </summary>
public static class RoyaleLoot
{
    /// <summary>Chance that a smart ammo roll gives a type the opener already shoots.</summary>
    public const double SmartAmmoBias = 0.70;
    public const string SmartAmmoToken = "ammo";

    public static List<ItemStack> RollChest(
        RoyaleCatalog catalog,
        RoyaleChestDef chest,
        Random rng,
        IReadOnlyCollection<string>? openerAmmoTypes = null)
    {
        var items = new List<ItemStack>();
        if (chest.AmmoOnly)
        {
            for (int i = 0; i < Math.Max(1, chest.Extras); i++)
                items.Add(SmartAmmo(catalog, rng, openerAmmoTypes, 1));
            return Merge(items);
        }

        for (int i = 0; i < chest.Weapons; i++)
        {
            var (weaponId, rarity) = RollWeapon(catalog, chest.RarityWeights, rng);
            items.Add(new ItemStack(RoyaleCatalog.WeaponItemId(weaponId, rarity), 1));
            if (chest.AmmoPerWeapon > 0 && catalog.AmmoForWeapon(weaponId) is { } ammo)
                items.Add(new ItemStack(ammo.ItemId, ammo.Pickup * chest.AmmoPerWeapon));
        }

        foreach (var g in chest.Guaranteed)
            items.Add(ResolveExtra(catalog, new RoyaleExtraDef(g, 1, 1), rng, openerAmmoTypes));

        for (int i = 0; i < chest.Extras; i++)
        {
            if (PickExtra(catalog, rng) is { } extra)
                items.Add(ResolveExtra(catalog, extra, rng, openerAmmoTypes));
        }

        return Merge(items);
    }

    /// <summary>A loose floor spot: a weapon with ammo, an ammo box, or a heal.</summary>
    public static List<ItemStack> RollFloor(RoyaleCatalog catalog, Random rng, IReadOnlyCollection<string>? nearbyAmmo = null)
    {
        double roll = rng.NextDouble();
        var items = new List<ItemStack>();
        if (roll < 0.45)
        {
            var (weaponId, rarity) = RollWeapon(catalog, catalog.FloorRarityWeights, rng);
            items.Add(new ItemStack(RoyaleCatalog.WeaponItemId(weaponId, rarity), 1));
            if (catalog.AmmoForWeapon(weaponId) is { } ammo)
                items.Add(new ItemStack(ammo.ItemId, ammo.Pickup));
        }
        else if (roll < 0.75)
        {
            items.Add(SmartAmmo(catalog, rng, nearbyAmmo, 1));
        }
        else if (PickExtra(catalog, rng, consumablesOnly: true) is { } extra)
        {
            items.Add(ResolveExtra(catalog, extra, rng, nearbyAmmo));
        }
        return items;
    }

    public static RoyaleRarity RollRarity(IReadOnlyList<int> weights, Random rng)
    {
        int total = 0;
        foreach (int w in weights) total += Math.Max(0, w);
        if (total <= 0) return RoyaleRarity.Common;
        int pick = rng.Next(total);
        for (int i = 0; i < weights.Count; i++)
        {
            pick -= Math.Max(0, weights[i]);
            if (pick < 0)
                return RoyaleRarities.Clamp(i);
        }
        return RoyaleRarity.Common;
    }

    /// <summary>Rolls a tier, then a weapon that comes in that tier (weighted by its pool weight).</summary>
    public static (string WeaponId, RoyaleRarity Rarity) RollWeapon(RoyaleCatalog catalog, IReadOnlyList<int> rarityWeights, Random rng)
    {
        var rarity = RollRarity(rarityWeights, rng);
        var pool = catalog.Weapons.Where(w => w.MinRarity <= rarity && rarity <= w.MaxRarity).ToList();
        if (pool.Count == 0)
        {
            var any = Weighted(catalog.Weapons, w => w.Weight, rng);
            var clamped = (RoyaleRarity)Math.Clamp((int)rarity, (int)any.MinRarity, (int)any.MaxRarity);
            return (any.WeaponId, clamped);
        }
        return (Weighted(pool, w => w.Weight, rng).WeaponId, rarity);
    }

    /// <summary>An ammo box: usually of a type the opener shoots, otherwise any type the loot pool uses.</summary>
    public static ItemStack SmartAmmo(RoyaleCatalog catalog, Random rng, IReadOnlyCollection<string>? preferTypes, int boxes)
    {
        RoyaleAmmoDef? ammo = null;
        if (preferTypes is { Count: > 0 } && rng.NextDouble() < SmartAmmoBias)
        {
            var list = preferTypes.ToList();
            ammo = catalog.AmmoByType(list[rng.Next(list.Count)]);
        }
        if (ammo is null)
        {
            // Weighted by how often the pool drops a gun of each type.
            var w = Weighted(catalog.Weapons, x => x.Weight, rng);
            ammo = catalog.AmmoByType(w.AmmoType) ?? catalog.Ammo[rng.Next(catalog.Ammo.Count)];
        }
        return new ItemStack(ammo.ItemId, ammo.Pickup * Math.Max(1, boxes));
    }

    private static RoyaleExtraDef? PickExtra(RoyaleCatalog catalog, Random rng, bool consumablesOnly = false)
    {
        var pool = consumablesOnly
            ? catalog.Extras.Where(e => !string.Equals(e.ItemId, SmartAmmoToken, StringComparison.OrdinalIgnoreCase)).ToList()
            : catalog.Extras.ToList();
        return pool.Count == 0 ? null : Weighted(pool, e => e.Weight, rng);
    }

    private static ItemStack ResolveExtra(RoyaleCatalog catalog, RoyaleExtraDef extra, Random rng, IReadOnlyCollection<string>? ammoTypes)
    {
        if (string.Equals(extra.ItemId, SmartAmmoToken, StringComparison.OrdinalIgnoreCase))
            return SmartAmmo(catalog, rng, ammoTypes, extra.Count);
        if (catalog.AmmoByItem(extra.ItemId) is { } ammo)
            return new ItemStack(ammo.ItemId, ammo.Pickup * extra.Count);
        return new ItemStack(extra.ItemId, extra.Count);
    }

    private static T Weighted<T>(IReadOnlyList<T> items, Func<T, int> weight, Random rng)
    {
        int total = 0;
        foreach (var it in items) total += Math.Max(0, weight(it));
        if (total <= 0) return items[rng.Next(items.Count)];
        int pick = rng.Next(total);
        foreach (var it in items)
        {
            pick -= Math.Max(0, weight(it));
            if (pick < 0) return it;
        }
        return items[^1];
    }

    /// <summary>Same item ids are added together (two ammo boxes of one type become one pile).</summary>
    private static List<ItemStack> Merge(List<ItemStack> items)
    {
        var merged = new List<ItemStack>();
        foreach (var s in items)
        {
            if (s.Count <= 0) continue;
            int i = merged.FindIndex(m => string.Equals(m.Id, s.Id, StringComparison.OrdinalIgnoreCase) && !RoyaleCatalog.TryParseWeapon(s.Id, out _, out _));
            if (i >= 0) merged[i] = merged[i] with { Count = merged[i].Count + s.Count };
            else merged.Add(s);
        }
        return merged;
    }
}
