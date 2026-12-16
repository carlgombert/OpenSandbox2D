using OpenSandbox2D.Combat;
using OpenSandbox2D.Looks;

namespace OpenSandbox2D.Arena;

/// <summary>
/// One saved custom Arena class: Primary weapon, Secondary weapon, 1-slot Combat Perk,
/// and optional military Outfit / Headgear override (null = keep the player's current look).
/// </summary>
public sealed record LoadoutDef(
    string Id,
    string Name,
    string PrimaryWeaponId,
    string SecondaryWeaponId,
    string PerkId,
    string? OutfitId = null,
    string? HeadgearId = null);

/// <summary>A player's 5 saved Arena loadouts plus the currently equipped slot index.</summary>
public sealed class LoadoutProfile
{
    public const int SlotCount = 5;

    public int ActiveIndex { get; set; }
    public List<LoadoutDef> Slots { get; set; } = new();

    public LoadoutDef Active => Slots[Math.Clamp(ActiveIndex, 0, Math.Max(0, Slots.Count - 1))];
}

/// <summary>
/// Filters primary/secondary weapons from <see cref="WeaponCatalog"/>, builds balanced starter
/// loadouts, and validates saved profiles against current game content.
/// </summary>
public static class LoadoutCatalog
{
    public const int MaxNameLength = 18;

    private static readonly string[] PreferredPrimaryOrder =
    {
        "rifle", "burst_rifle", "battle_rifle", "as_val",
        "smg", "shotgun", "auto_shotgun",
        "sniper", "bolt_sniper", "lmg", "crossbow"
    };

    private static readonly string[] PreferredSecondaryOrder =
    {
        "pistol", "revolver", "stechkin", "pb_pistol",
        "rpg", "ballistic_knife", "combat_knife"
    };

    public static IReadOnlyList<Weapon> PrimaryWeapons(IReadOnlyDictionary<string, Weapon> weapons) =>
        OrderedBySlot(weapons, "primary", PreferredPrimaryOrder);

    public static IReadOnlyList<Weapon> SecondaryWeapons(IReadOnlyDictionary<string, Weapon> weapons) =>
        OrderedBySlot(weapons, "secondary", PreferredSecondaryOrder);

    public static LoadoutProfile CreateDefault(
        IReadOnlyDictionary<string, Weapon> weapons,
        LookCatalog? looks = null)
    {
        var starters = new List<LoadoutDef>
        {
            new("slot_1", "Assault", "rifle", "pistol", ArenaPerks.SleightOfHand, "mil_woodland", "helmet_steel"),
            new("slot_2", "Burst Ops", "burst_rifle", "stechkin", ArenaPerks.Lightweight, "mil_spetsnaz", "helmet_tactical"),
            new("slot_3", "Ghost Recon", "as_val", "pb_pistol", ArenaPerks.Ghost, "mil_urban", "balaclava"),
            new("slot_4", "Breacher", "auto_shotgun", "ballistic_knife", ArenaPerks.BallisticPlate, "mil_vdv", "beret_vdv"),
            new("slot_5", "Demolitions", "lmg", "rpg", ArenaPerks.FieldMedic, "mil_fatigues", "ushanka_mil")
        };

        var profile = new LoadoutProfile { ActiveIndex = 0, Slots = starters };
        return SanitizeProfile(profile, weapons, looks);
    }

    public static LoadoutDef Sanitize(
        LoadoutDef raw,
        int slotIndex,
        IReadOnlyDictionary<string, Weapon> weapons,
        LookCatalog? looks = null)
    {
        var primaries = PrimaryWeapons(weapons);
        var secondaries = SecondaryWeapons(weapons);
        string fallbackPrimary = primaries.Count > 0 ? primaries[0].Id : weapons.Keys.FirstOrDefault() ?? "rifle";
        string fallbackSecondary = secondaries.Count > 0 ? secondaries[0].Id : weapons.Keys.FirstOrDefault() ?? "pistol";

        string id = string.IsNullOrWhiteSpace(raw.Id) ? $"slot_{slotIndex + 1}" : raw.Id.Trim();
        string name = SanitizeName(raw.Name, $"Class {slotIndex + 1}");

        string primary = IsAllowedWeapon(raw.PrimaryWeaponId, weapons, "primary") ? raw.PrimaryWeaponId : fallbackPrimary;
        string secondary = IsAllowedWeapon(raw.SecondaryWeaponId, weapons, "secondary") ? raw.SecondaryWeaponId : fallbackSecondary;
        string perk = ArenaPerks.Get(raw.PerkId).Id;

        string? outfit = NormalizeLookId(raw.OutfitId, looks, LookSlot.Outfit);
        string? headgear = NormalizeLookId(raw.HeadgearId, looks, LookSlot.Headgear);

        return new LoadoutDef(id, name, primary, secondary, perk, outfit, headgear);
    }

    public static LoadoutProfile SanitizeProfile(
        LoadoutProfile? raw,
        IReadOnlyDictionary<string, Weapon> weapons,
        LookCatalog? looks = null)
    {
        var defaults = new[]
        {
            new LoadoutDef("slot_1", "Assault", "rifle", "pistol", ArenaPerks.SleightOfHand, "mil_woodland", "helmet_steel"),
            new LoadoutDef("slot_2", "Burst Ops", "burst_rifle", "stechkin", ArenaPerks.Lightweight, "mil_spetsnaz", "helmet_tactical"),
            new LoadoutDef("slot_3", "Ghost Recon", "as_val", "pb_pistol", ArenaPerks.Ghost, "mil_urban", "balaclava"),
            new LoadoutDef("slot_4", "Breacher", "auto_shotgun", "ballistic_knife", ArenaPerks.BallisticPlate, "mil_vdv", "beret_vdv"),
            new LoadoutDef("slot_5", "Demolitions", "lmg", "rpg", ArenaPerks.FieldMedic, "mil_fatigues", "ushanka_mil")
        };

        var result = new List<LoadoutDef>(LoadoutProfile.SlotCount);
        for (int i = 0; i < LoadoutProfile.SlotCount; i++)
        {
            var src = raw?.Slots is not null && i < raw.Slots.Count && raw.Slots[i] is not null
                ? raw.Slots[i]
                : defaults[i];
            result.Add(Sanitize(src, i, weapons, looks));
        }

        int active = raw is null ? 0 : Math.Clamp(raw.ActiveIndex, 0, LoadoutProfile.SlotCount - 1);
        return new LoadoutProfile { ActiveIndex = active, Slots = result };
    }

    /// <summary>Apply a loadout's optional outfit/headgear overrides onto a player's base appearance.</summary>
    public static PlayerAppearance ApplyLookOverride(PlayerAppearance baseLook, LoadoutDef loadout, LookCatalog looks)
    {
        string outfit = !string.IsNullOrWhiteSpace(loadout.OutfitId) ? loadout.OutfitId! : baseLook.Outfit;
        string headgear = !string.IsNullOrWhiteSpace(loadout.HeadgearId) ? loadout.HeadgearId! : baseLook.Headgear;
        return looks.Normalize(baseLook with { Outfit = outfit, Headgear = headgear });
    }

    public static string SanitizeName(string? name, string fallback)
    {
        if (string.IsNullOrWhiteSpace(name))
            return fallback;
        var cleaned = new string(name.Trim().Where(c => c >= 32 && c < 127).ToArray());
        if (cleaned.Length == 0)
            return fallback;
        return cleaned.Length > MaxNameLength ? cleaned[..MaxNameLength] : cleaned;
    }

    /// <summary>Short badge describing a weapon's firing style or role (English only).</summary>
    public static string FireModeTag(Weapon w)
    {
        if (w.IsMelee) return "MELEE";
        if (w.IsExplosive) return "ROCKET";
        if (w.ProjectileKind == ProjectileKind.Bolt) return "SILENT BOLT";
        if (w.ProjectileKind == ProjectileKind.Blade) return "THROWN BLADE";
        if (w.BurstCount > 1) return $"{w.BurstCount}-RD BURST";
        if (w.IsSuppressed) return w.Automatic ? "SUPPRESSED AUTO" : "SUPPRESSED";
        if (w.PelletCount > 1) return w.Automatic ? "AUTO SHOTGUN" : "PUMP SHOTGUN";
        if (string.Equals(w.WeaponClass, "sniper", StringComparison.OrdinalIgnoreCase)) return w.FireInterval >= 0.9f ? "BOLT SNIPER" : "DMR SNIPER";
        return w.Automatic ? "FULL AUTO" : "SEMI-AUTO";
    }

    private static bool IsAllowedWeapon(string? id, IReadOnlyDictionary<string, Weapon> weapons, string slot)
    {
        if (string.IsNullOrWhiteSpace(id) || !weapons.TryGetValue(id, out var w))
            return false;
        return string.Equals(w.LoadoutSlot, slot, StringComparison.OrdinalIgnoreCase);
    }

    private static string? NormalizeLookId(string? id, LookCatalog? looks, LookSlot slot)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;
        string trimmed = id.Trim();
        if (looks is null)
            return trimmed;
        return looks.Options(slot).Any(o => string.Equals(o.Id, trimmed, StringComparison.OrdinalIgnoreCase))
            ? trimmed
            : null;
    }

    private static IReadOnlyList<Weapon> OrderedBySlot(
        IReadOnlyDictionary<string, Weapon> weapons,
        string slot,
        string[] preferredOrder)
    {
        var orderMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < preferredOrder.Length; i++)
            orderMap[preferredOrder[i]] = i;

        return weapons.Values
            .Where(w => string.Equals(w.LoadoutSlot, slot, StringComparison.OrdinalIgnoreCase))
            .OrderBy(w => orderMap.TryGetValue(w.Id, out int idx) ? idx : 999)
            .ThenBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
