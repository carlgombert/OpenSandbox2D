using OpenSandbox2D.Combat;
using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Arena;

/// <summary>
/// One fighter's Battle Royale state: their inventory (guns, ammo, heals), rounds in each gun's magazine,
/// a heal in progress, where they chose to land, and their result.
/// </summary>
public sealed class RoyaleKit
{
    public Inventory Inventory { get; }
    /// <summary>Rounds in each carried gun's magazine, by weapon id (bots; the local player's live in its guns).</summary>
    public Dictionary<string, int> Loaded { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Finishing place (1 = winner); 0 while still in.</summary>
    public int Placement { get; set; }
    public int DamageDealt { get; set; }
    public float TimeAlive { get; set; }
    public int ChestsOpened { get; set; }

    /// <summary>Heal or shield item being used, its progress and length (empty = none).</summary>
    public string UsingItemId { get; set; } = "";
    public float UseProgress { get; set; }
    public float UseSeconds { get; set; }
    public bool IsUsing => UsingItemId.Length > 0;

    public bool HasLandingPick { get; set; }
    public float LandingX { get; set; }
    public float LandingY { get; set; }

    /// <summary>Fractional storm damage carried between ticks.</summary>
    public float StormTimer { get; set; }

    /// <summary>A human fighter's weapon in hand (base weapon id; the knife when the slot holds no gun).</summary>
    public string HeldWeaponId { get; set; } = "combat_knife";

    /// <summary>Tier of the gun in hand (drives the shot damage scale).</summary>
    public RoyaleRarity HeldRarity { get; set; } = RoyaleRarity.Legendary;

    // Bot strategy (set by RoyaleBotPlanner, read by the brain).
    public bool HasBotGoal { get; set; }
    public float BotGoalX { get; set; }
    public float BotGoalY { get; set; }
    /// <summary>The goal moved: the brain re-plans its route now.</summary>
    public bool BotGoalChanged { get; set; }
    /// <summary>Outrunning the storm: the goal wins over chasing an enemy out of sight.</summary>
    public bool BotGoalUrgent { get; set; }
    /// <summary>Healing or opening a chest: stand still unless fighting.</summary>
    public bool BotBusy { get; set; }
    public bool BotArmed { get; set; }
    public float BotThinkTimer { get; set; }
    public float BotWanderTimer { get; set; }
    /// <summary>Chest being opened (bots), or -1.</summary>
    public int OpeningChestId { get; set; } = -1;
    public float SinceThreat { get; set; } = 99f;

    /// <summary>Ammo by item id, carried apart from the inventory slots.</summary>
    public RoyaleAmmoPouch Ammo { get; }

    public RoyaleKit(Inventory inventory)
    {
        Inventory = inventory;
        Ammo = new RoyaleAmmoPouch(inventory.MaxStackOf);
    }

    public void CancelUse()
    {
        UsingItemId = "";
        UseProgress = 0f;
        UseSeconds = 0f;
    }

    /// <summary>Rounds in a gun's magazine; a gun never drawn holds a full magazine.</summary>
    public int LoadedFor(Weapon? weapon)
    {
        if (weapon is null) return 0;
        if (weapon.IsMelee) return 99;
        return Loaded.TryGetValue(weapon.Id, out int n) ? n : weapon.MagazineSize;
    }

    /// <summary>
    /// What a bot holds: its two best guns that can still shoot (rounds in the magazine or in the bag), best
    /// first, falling back to the knife.
    /// </summary>
    public (string Primary, RoyaleRarity PrimaryRarity, string Secondary, RoyaleRarity SecondaryRarity) BotWeapons(
        RoyaleCatalog catalog, IReadOnlyDictionary<string, Weapon> weapons)
    {
        var usable = RoyaleInventory.Weapons(Inventory, catalog)
            .Where(g => weapons.TryGetValue(g.WeaponId, out var w) &&
                        (LoadedFor(w) > 0 || RoyaleInventory.Reserve(this, catalog, g.WeaponId) > 0))
            .OrderByDescending(g => RoyaleInventory.WeaponScore(g.WeaponId, g.Rarity))
            .ToList();
        const string knife = "combat_knife";
        if (usable.Count == 0)
            return (knife, RoyaleRarity.Legendary, knife, RoyaleRarity.Legendary);
        if (usable.Count == 1)
            return (usable[0].WeaponId, usable[0].Rarity, knife, RoyaleRarity.Legendary);
        return (usable[0].WeaponId, usable[0].Rarity, usable[1].WeaponId, usable[1].Rarity);
    }

    public RoyaleRarity RarityOf(RoyaleCatalog catalog, string weaponId)
    {
        int slot = RoyaleInventory.SlotOfWeapon(Inventory, weaponId);
        return slot >= 0 && RoyaleCatalog.TryParseWeapon(Inventory[slot]?.Id, out _, out var r) ? r : RoyaleRarity.Legendary;
    }

    /// <summary>Everything carried (slots and ammo), for the loot spill when this fighter is eliminated.</summary>
    public List<ItemStack> DropAll()
    {
        var list = Ammo.TakeAll();
        for (int i = 0; i < Inventory.Size; i++)
        {
            if (Inventory[i] is { } s)
            {
                list.Add(s);
                Inventory.Set(i, null);
            }
        }
        CancelUse();
        return list;
    }
}

/// <summary>Heal and shield item effects (pure).</summary>
public static class RoyaleConsumables
{
    public const int MaxShield = 100;

    /// <summary>True when using it would do something (health or shield below what it restores to).</summary>
    public static bool CanUse(RoyaleConsumableDef def, int health, int maxHealth, int shield, int maxShield = MaxShield)
    {
        bool heals = def.Heal > 0 && health < Math.Min(def.HealCap, maxHealth);
        bool shields = def.Shield > 0 && shield < Math.Min(def.ShieldCap, maxShield);
        return heals || shields;
    }

    /// <summary>Health and shield after the item takes effect.</summary>
    public static (int Health, int Shield) Apply(RoyaleConsumableDef def, int health, int maxHealth, int shield, int maxShield = MaxShield)
    {
        int h = health;
        int s = shield;
        if (def.Heal > 0)
        {
            int cap = Math.Min(def.HealCap, maxHealth);
            if (h < cap) h = Math.Min(cap, h + def.Heal);
        }
        if (def.Shield > 0)
        {
            int cap = Math.Min(def.ShieldCap, maxShield);
            if (s < cap) s = Math.Min(cap, s + def.Shield);
        }
        return (h, s);
    }
}
