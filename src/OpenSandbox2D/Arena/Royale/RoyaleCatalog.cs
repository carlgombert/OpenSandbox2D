using System.Text.Json;

namespace OpenSandbox2D.Arena;

/// <summary>One ammo type: its inventory item, how many fit in a slot, and how many one ground box holds.</summary>
public sealed record RoyaleAmmoDef(string Type, string ItemId, string NameEn, int Stack, int Pickup);

/// <summary>A weapon that can drop in Battle Royale, the ammo it eats, and the tiers it comes in.</summary>
public sealed record RoyaleWeaponDef(string WeaponId, string AmmoType, int Weight, RoyaleRarity MinRarity, RoyaleRarity MaxRarity);

/// <summary>A heal or shield item. Use time is spent standing still-ish; the effect lands when it finishes.</summary>
public sealed record RoyaleConsumableDef(
    string ItemId,
    int Heal,
    int HealCap,
    int Shield,
    int ShieldCap,
    float UseSeconds,
    bool StopsBleeding,
    bool RestoresLimbs,
    int Stack = 1);

/// <summary>An extra item a chest may add after its weapons: a consumable, or "ammo" for smart ammo.</summary>
public sealed record RoyaleExtraDef(string ItemId, int Count, int Weight);

public sealed record RoyaleChestDef(
    string Kind,
    string NameEn,
    float OpenSeconds,
    IReadOnlyList<int> RarityWeights,
    int Weapons,
    int AmmoPerWeapon,
    int Extras,
    IReadOnlyList<string> Guaranteed,
    bool AmmoOnly);

/// <summary>One storm phase: wait with the next circle shown, then close to it over the shrink time.</summary>
public sealed record RoyaleStormPhase(float WaitSeconds, float ShrinkSeconds, float RadiusFraction, int DamagePerSecond);

/// <summary>
/// Battle Royale tuning from <c>content/data/royale.json</c>: loot pools, rarity odds, ammo, heals, chests and
/// the storm schedule. Pure data.
/// </summary>
public sealed class RoyaleCatalog
{
    public const string WeaponSeparator = "@";

    public IReadOnlyList<RoyaleAmmoDef> Ammo { get; }
    public IReadOnlyList<RoyaleWeaponDef> Weapons { get; }
    public IReadOnlyList<RoyaleConsumableDef> Consumables { get; }
    public IReadOnlyList<RoyaleChestDef> Chests { get; }
    public IReadOnlyList<RoyaleExtraDef> Extras { get; }
    public IReadOnlyList<int> FloorRarityWeights { get; }
    public IReadOnlyList<RoyaleStormPhase> Storm { get; }
    public int OuterStormDamage { get; }
    public float DeploySeconds { get; }
    public int MaxWeapons { get; }

    private readonly Dictionary<string, RoyaleAmmoDef> _ammoByType;
    private readonly Dictionary<string, RoyaleAmmoDef> _ammoByItem;
    private readonly Dictionary<string, RoyaleWeaponDef> _weaponById;
    private readonly Dictionary<string, RoyaleConsumableDef> _consumables;
    private readonly Dictionary<string, RoyaleChestDef> _chests;

    public RoyaleCatalog(
        IReadOnlyList<RoyaleAmmoDef> ammo,
        IReadOnlyList<RoyaleWeaponDef> weapons,
        IReadOnlyList<RoyaleConsumableDef> consumables,
        IReadOnlyList<RoyaleChestDef> chests,
        IReadOnlyList<RoyaleExtraDef> extras,
        IReadOnlyList<int> floorRarityWeights,
        IReadOnlyList<RoyaleStormPhase> storm,
        int outerStormDamage = 1,
        float deploySeconds = 15f,
        int maxWeapons = 3)
    {
        Ammo = ammo;
        Weapons = weapons;
        Consumables = consumables;
        Chests = chests;
        Extras = extras;
        FloorRarityWeights = floorRarityWeights;
        Storm = storm;
        OuterStormDamage = outerStormDamage;
        DeploySeconds = deploySeconds;
        MaxWeapons = maxWeapons;
        _ammoByType = ammo.ToDictionary(a => a.Type, StringComparer.OrdinalIgnoreCase);
        _ammoByItem = ammo.ToDictionary(a => a.ItemId, StringComparer.OrdinalIgnoreCase);
        _weaponById = weapons.ToDictionary(w => w.WeaponId, StringComparer.OrdinalIgnoreCase);
        _consumables = consumables.ToDictionary(c => c.ItemId, StringComparer.OrdinalIgnoreCase);
        _chests = chests.ToDictionary(c => c.Kind, StringComparer.OrdinalIgnoreCase);
    }

    // ------------------------------------------------------------------ item ids

    /// <summary>The inventory item of a weapon at a tier, e.g. <c>rifle@4</c> for a Legendary rifle.</summary>
    public static string WeaponItemId(string weaponId, RoyaleRarity rarity) => $"{weaponId}{WeaponSeparator}{(int)rarity}";

    /// <summary>Splits <c>rifle@4</c> into the weapon id and its tier. False for anything that is not a tiered weapon.</summary>
    public static bool TryParseWeapon(string? itemId, out string weaponId, out RoyaleRarity rarity)
    {
        weaponId = "";
        rarity = RoyaleRarity.Common;
        if (string.IsNullOrEmpty(itemId))
            return false;
        int at = itemId.LastIndexOf(WeaponSeparator, StringComparison.Ordinal);
        if (at <= 0 || at == itemId.Length - 1 || !int.TryParse(itemId[(at + 1)..], out int tier))
            return false;
        weaponId = itemId[..at];
        rarity = RoyaleRarities.Clamp(tier);
        return true;
    }

    public bool IsWeaponItem(string? itemId) => TryParseWeapon(itemId, out var w, out _) && _weaponById.ContainsKey(w);

    public bool IsAmmoItem(string? itemId) => itemId is not null && _ammoByItem.ContainsKey(itemId);

    public bool IsConsumable(string? itemId) => itemId is not null && _consumables.ContainsKey(itemId);

    public RoyaleWeaponDef? WeaponDef(string weaponId) => _weaponById.TryGetValue(weaponId, out var d) ? d : null;

    public RoyaleAmmoDef? AmmoForWeapon(string weaponId) =>
        _weaponById.TryGetValue(weaponId, out var w) && _ammoByType.TryGetValue(w.AmmoType, out var a) ? a : null;

    public RoyaleAmmoDef? AmmoByType(string type) => _ammoByType.TryGetValue(type, out var a) ? a : null;

    public RoyaleAmmoDef? AmmoByItem(string itemId) => _ammoByItem.TryGetValue(itemId, out var a) ? a : null;

    public RoyaleConsumableDef? Consumable(string itemId) => _consumables.TryGetValue(itemId, out var c) ? c : null;

    public RoyaleChestDef Chest(string kind) =>
        _chests.TryGetValue(kind, out var c) ? c : _chests.Values.First();

    public bool HasChest(string kind) => _chests.ContainsKey(kind);

    /// <summary>Per-slot stack size for Battle Royale items (ammo, heals); 1 for weapons and anything else.</summary>
    public int StackOf(string itemId)
    {
        if (_ammoByItem.TryGetValue(itemId, out var a)) return a.Stack;
        if (_consumables.TryGetValue(itemId, out var c)) return c.Stack;
        return 1;
    }

    // ------------------------------------------------------------------ loading

    public static RoyaleCatalog LoadFromFile(string path) => Parse(File.ReadAllText(path));

    public static RoyaleCatalog Parse(string json)
    {
        var dto = JsonSerializer.Deserialize<FileDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidDataException("royale.json is empty.");

        var ammo = (dto.Ammo ?? new()).Select(a => new RoyaleAmmoDef(
            a.Type ?? "", a.Id ?? "", a.NameEn ?? a.Id ?? "", Math.Max(1, a.Stack), Math.Max(1, a.Pickup))).ToList();
        var weapons = (dto.Weapons ?? new()).Select(w => new RoyaleWeaponDef(
            w.Id ?? "", w.Ammo ?? "", Math.Max(1, w.Weight),
            RoyaleRarities.Clamp(w.MinRarity), RoyaleRarities.Clamp(Math.Max(w.MinRarity, w.MaxRarity)))).ToList();
        var consumables = (dto.Consumables ?? new()).Select(c => new RoyaleConsumableDef(
            c.Id ?? "", Math.Max(0, c.Heal), c.HealCap <= 0 ? 100 : c.HealCap, Math.Max(0, c.Shield),
            c.ShieldCap <= 0 ? 100 : c.ShieldCap, Math.Clamp(c.UseSeconds, 0.2f, 15f), c.StopsBleeding, c.RestoresLimbs,
            Math.Max(1, c.Stack))).ToList();
        var chests = (dto.Chests ?? new()).Select(c => new RoyaleChestDef(
            c.Id ?? "", c.NameEn ?? c.Id ?? "", Math.Clamp(c.OpenSeconds, 0.1f, 5f),
            NormalizeWeights(c.RarityWeights), Math.Max(0, c.Weapons), Math.Max(0, c.AmmoPerWeapon), Math.Max(0, c.Extras),
            c.Guaranteed ?? new List<string>(), c.AmmoOnly)).ToList();
        var extras = (dto.Extras ?? new()).Select(e => new RoyaleExtraDef(e.Id ?? "", Math.Max(1, e.Count), Math.Max(1, e.Weight))).ToList();
        var storm = (dto.Storm?.Phases ?? new()).Select(p => new RoyaleStormPhase(
            Math.Max(0f, p.Wait), Math.Max(1f, p.Shrink), Math.Clamp(p.Radius, 0f, 1f), Math.Max(1, p.Dps))).ToList();

        if (ammo.Count == 0 || weapons.Count == 0 || chests.Count == 0 || storm.Count == 0)
            throw new InvalidDataException("royale.json needs ammo, weapons, chests and storm phases.");

        return new RoyaleCatalog(ammo, weapons, consumables, chests, extras, NormalizeWeights(dto.FloorRarityWeights), storm,
            Math.Max(1, dto.Storm?.OuterDps ?? 1), Math.Clamp(dto.DeploySeconds <= 0 ? 15f : dto.DeploySeconds, 5f, 60f),
            Math.Clamp(dto.MaxWeapons <= 0 ? 3 : dto.MaxWeapons, 1, 6));
    }

    private static IReadOnlyList<int> NormalizeWeights(List<int>? w)
    {
        var list = new int[RoyaleRarities.Count];
        if (w is not null)
            for (int i = 0; i < Math.Min(w.Count, list.Length); i++)
                list[i] = Math.Max(0, w[i]);
        if (list.Sum() == 0)
            list[0] = 1;
        return list;
    }

    private sealed class FileDto
    {
        public List<AmmoDto>? Ammo { get; set; }
        public List<WeaponDto>? Weapons { get; set; }
        public List<ConsumableDto>? Consumables { get; set; }
        public List<ChestDto>? Chests { get; set; }
        public List<ExtraDto>? Extras { get; set; }
        public List<int>? FloorRarityWeights { get; set; }
        public StormDto? Storm { get; set; }
        public float DeploySeconds { get; set; }
        public int MaxWeapons { get; set; }
    }

    private sealed class AmmoDto
    {
        public string? Type { get; set; }
        public string? Id { get; set; }
        public string? NameEn { get; set; }
        public int Stack { get; set; }
        public int Pickup { get; set; }
    }

    private sealed class WeaponDto
    {
        public string? Id { get; set; }
        public string? Ammo { get; set; }
        public int Weight { get; set; } = 1;
        public int MinRarity { get; set; }
        public int MaxRarity { get; set; } = 4;
    }

    private sealed class ConsumableDto
    {
        public string? Id { get; set; }
        public int Heal { get; set; }
        public int HealCap { get; set; }
        public int Shield { get; set; }
        public int ShieldCap { get; set; }
        public float UseSeconds { get; set; } = 2f;
        public bool StopsBleeding { get; set; }
        public bool RestoresLimbs { get; set; }
        public int Stack { get; set; } = 1;
    }

    private sealed class ChestDto
    {
        public string? Id { get; set; }
        public string? NameEn { get; set; }
        public float OpenSeconds { get; set; } = 0.6f;
        public List<int>? RarityWeights { get; set; }
        public int Weapons { get; set; }
        public int AmmoPerWeapon { get; set; }
        public int Extras { get; set; }
        public List<string>? Guaranteed { get; set; }
        public bool AmmoOnly { get; set; }
    }

    private sealed class ExtraDto
    {
        public string? Id { get; set; }
        public int Count { get; set; } = 1;
        public int Weight { get; set; } = 1;
    }

    private sealed class StormDto
    {
        public List<PhaseDto>? Phases { get; set; }
        public int OuterDps { get; set; } = 1;
    }

    private sealed class PhaseDto
    {
        public float Wait { get; set; }
        public float Shrink { get; set; }
        public float Radius { get; set; }
        public int Dps { get; set; } = 1;
    }
}
