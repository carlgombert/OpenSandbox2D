using System.Text.Json;

namespace OpenSandbox2D.Combat;

public static class WeaponCatalog
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static IReadOnlyDictionary<string, Weapon> LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Weapons not found: {path}", path);
        return Parse(File.ReadAllText(path));
    }

    public static IReadOnlyDictionary<string, Weapon> Parse(string json)
    {
        var list = JsonSerializer.Deserialize<List<Weapon>>(json, Options)
                   ?? throw new InvalidDataException("weapons.json null.");

        var map = new Dictionary<string, Weapon>(StringComparer.OrdinalIgnoreCase);
        foreach (var w in list)
        {
            if (string.IsNullOrWhiteSpace(w.Id))
                throw new InvalidDataException("Weapon id required.");
            map[w.Id] = Sanitize(w);
        }

        return map;
    }

    private static Weapon Sanitize(Weapon w) => new()
    {
        Id = w.Id,
        Name = string.IsNullOrWhiteSpace(w.Name) ? w.Id.ToUpperInvariant() : w.Name,
        LoadoutSlot = (w.LoadoutSlot ?? "").Trim().ToLowerInvariant(),
        WeaponClass = (w.WeaponClass ?? "").Trim().ToLowerInvariant(),
        TwoHanded = w.TwoHanded,
        Damage = Math.Max(1, w.Damage),
        FireInterval = w.FireInterval <= 0f ? 0.25f : w.FireInterval,
        Automatic = w.Automatic,
        BurstCount = Math.Clamp(w.BurstCount <= 0 ? 1 : w.BurstCount, 1, 10),
        BurstInterval = Math.Clamp(w.BurstInterval <= 0f ? 0.055f : w.BurstInterval, 0.02f, 0.5f),
        MagazineSize = Math.Max(1, w.MagazineSize),
        ReloadTime = Math.Max(0.05f, w.ReloadTime),
        IsMelee = w.IsMelee,
        MeleeArcDegrees = Math.Clamp(w.MeleeArcDegrees <= 0f ? 90f : w.MeleeArcDegrees, 15f, 220f),
        ProjectileKind = w.ProjectileKind,
        BlastRadius = Math.Clamp(w.BlastRadius, 0f, 160f),
        BlastDamage = Math.Max(0, w.BlastDamage),
        SelfDamageScale = Math.Clamp(w.SelfDamageScale, 0f, 1.5f),
        ProjectileSpeed = w.ProjectileSpeed <= 0f ? 600f : w.ProjectileSpeed,
        SpeedJitter = Math.Clamp(w.SpeedJitter, 0f, 0.9f),
        Drag = Math.Max(0f, w.Drag),
        Range = w.Range <= 0f ? 260f : w.Range,
        PelletCount = Math.Max(1, w.PelletCount),
        PelletSpread = Math.Max(0f, w.PelletSpread),
        FalloffStart = Math.Max(0f, w.FalloffStart),
        MinDamageScale = Math.Clamp(w.MinDamageScale <= 0f ? 1f : w.MinDamageScale, 0.15f, 1f),
        ArmorPenetration = Math.Clamp(w.ArmorPenetration, 0f, 1f),
        GorePower = Math.Clamp(w.GorePower <= 0f ? 1f : w.GorePower, 0.2f, 4f),
        BleedChance = Math.Clamp(w.BleedChance, 0f, 1f),
        BleedRate = Math.Clamp(w.BleedRate <= 0f ? 3.5f : w.BleedRate, 0.5f, 20f),
        LoudnessScale = Math.Clamp(w.LoudnessScale <= 0f ? 1f : w.LoudnessScale, 0.05f, 2.5f),
        SpreadMin = Math.Max(0f, w.SpreadMin),
        SpreadPerShot = Math.Max(0f, w.SpreadPerShot),
        SpreadMax = Math.Max(0f, w.SpreadMax),
        SpreadRecovery = Math.Max(0f, w.SpreadRecovery),
        Knockback = Math.Max(0f, w.Knockback),
        SelfPush = Math.Max(0f, w.SelfPush),
        Trauma = Math.Clamp(w.Trauma, 0f, 1f),
        Kick = Math.Max(0f, w.Kick),
        Recoil = Math.Max(0f, w.Recoil),
        Climb = w.Climb,
        HitStop = Math.Clamp(w.HitStop, 0f, 0.25f),
        KillHitStop = Math.Clamp(w.KillHitStop, 0f, 0.25f),
        MoveSlow = Math.Clamp(w.MoveSlow <= 0f ? 1f : w.MoveSlow, 0.1f, 1f),
        Sprite = w.Sprite ?? "",
        GripX = w.GripX,
        GripY = w.GripY,
        MuzzleX = w.MuzzleX,
        MuzzleY = w.MuzzleY,
        HoldDistance = w.HoldDistance,
        Casing = string.IsNullOrWhiteSpace(w.Casing) ? "none" : w.Casing.Trim().ToLowerInvariant(),
        CasingDelay = Math.Max(0f, w.CasingDelay),
        FlashSize = Math.Clamp(w.FlashSize, 0f, 4f),
        Tracer = string.IsNullOrWhiteSpace(w.Tracer) ? "player" : w.Tracer.Trim().ToLowerInvariant(),
        Sound = w.Sound ?? ""
    };
}
