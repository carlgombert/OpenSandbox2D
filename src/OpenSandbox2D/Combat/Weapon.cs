using System.Text.Json.Serialization;

namespace OpenSandbox2D.Combat;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ProjectileKind
{
    Bullet,
    Bolt,
    Rocket,
    Blade
}

/// <summary>
/// Gun definition loaded from <c>content/data/weapons.json</c>. Pure data: feel, ballistics and art hooks.
/// Angles are degrees in JSON; distances are world pixels; speeds are px/s.
/// </summary>
public sealed class Weapon
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    /// <summary>"primary", "secondary", or "npc".</summary>
    public string LoadoutSlot { get; init; } = "";
    /// <summary>Weapon class tag ("ar", "burst", "dmr", "smg", "shotgun", "sniper", "lmg", "special", "pistol", "machine_pistol", "launcher", "melee").</summary>
    public string WeaponClass { get; init; } = "";
    /// <summary>Held in both hands (long guns, the launcher): with one arm gone it sways badly.</summary>
    public bool TwoHanded { get; init; }

    // Trigger and magazine
    public int Damage { get; init; } = 1;
    public float FireInterval { get; init; } = 0.25f;
    public bool Automatic { get; init; }
    /// <summary>Shots fired per trigger pull (&gt; 1 = burst fire, e.g. 3 for a 3-round burst rifle).</summary>
    public int BurstCount { get; init; } = 1;
    /// <summary>Seconds between individual rounds inside a burst.</summary>
    public float BurstInterval { get; init; } = 0.055f;
    public int MagazineSize { get; init; } = 12;
    public float ReloadTime { get; init; } = 1f;

    // Melee & Explosives
    public bool IsMelee { get; init; }
    /// <summary>Total cleave cone in degrees for melee swings.</summary>
    public float MeleeArcDegrees { get; init; } = 90f;
    public ProjectileKind ProjectileKind { get; init; } = ProjectileKind.Bullet;
    /// <summary>Explosion blast radius in world pixels (0 = non-explosive).</summary>
    public float BlastRadius { get; init; }
    /// <summary>Peak explosion damage at epicenter (falls off linearly with distance).</summary>
    public int BlastDamage { get; init; }
    /// <summary>Multiplier for blast damage dealt to the shooter themselves.</summary>
    public float SelfDamageScale { get; init; } = 0.65f;

    // Ballistics
    public float ProjectileSpeed { get; init; } = 600f;
    /// <summary>Per-pellet speed variation as a fraction (0.1 = ±10%).</summary>
    public float SpeedJitter { get; init; }
    /// <summary>Exponential speed decay per second (shotgun pellets slow down).</summary>
    public float Drag { get; init; }
    public float Range { get; init; } = 260f;
    public int PelletCount { get; init; } = 1;
    /// <summary>Total cone the pellets fan across, degrees.</summary>
    public float PelletSpread { get; init; }

    // Damage model & trauma
    /// <summary>Distance (px) before damage begins falling off toward <see cref="MinDamageScale"/>. 0 = no falloff.</summary>
    public float FalloffStart { get; init; }
    /// <summary>Minimum damage multiplier at max range (0.2..1).</summary>
    public float MinDamageScale { get; init; } = 1f;
    /// <summary>Fraction of torso body armor bypassed by this round (0..1).</summary>
    public float ArmorPenetration { get; init; }
    /// <summary>Dismemberment &amp; gore multiplier (0.5 = light pistol, 2.5 = sniper / close shotgun).</summary>
    public float GorePower { get; init; } = 1f;
    /// <summary>Probability per hit of inflicting active bleeding (0..1).</summary>
    public float BleedChance { get; init; } = 0.25f;
    /// <summary>HP lost per second when bleeding is inflicted by this weapon.</summary>
    public float BleedRate { get; init; } = 3.5f;
    /// <summary>Gunshot noise multiplier over global AlertRadius.</summary>
    public float LoudnessScale { get; init; } = 1f;

    // Accuracy bloom
    public float SpreadMin { get; init; }
    public float SpreadPerShot { get; init; }
    public float SpreadMax { get; init; }
    /// <summary>Bloom recovery, degrees per second.</summary>
    public float SpreadRecovery { get; init; } = 30f;

    // Impact and feel
    public float Knockback { get; init; } = 60f;
    /// <summary>Shooter pushback, px.</summary>
    public float SelfPush { get; init; }
    /// <summary>Screen-shake trauma added per shot (0..1).</summary>
    public float Trauma { get; init; } = 0.15f;
    /// <summary>Camera kick opposite the aim, px.</summary>
    public float Kick { get; init; } = 2f;
    /// <summary>Gun sprite slide-back, px.</summary>
    public float Recoil { get; init; } = 2f;
    /// <summary>Muzzle climb, degrees (visual only).</summary>
    public float Climb { get; init; } = 6f;
    public float HitStop { get; init; } = 0.02f;
    public float KillHitStop { get; init; } = 0.06f;
    /// <summary>Movement speed multiplier while the trigger is held.</summary>
    public float MoveSlow { get; init; } = 1f;

    // Art hooks
    public string Sprite { get; init; } = "";
    public int GripX { get; init; }
    public int GripY { get; init; }
    public int MuzzleX { get; init; }
    public int MuzzleY { get; init; }
    /// <summary>Distance from the shoulder to the grip, px.</summary>
    public float HoldDistance { get; init; } = 4f;
    /// <summary>"brass", "shell" or "none".</summary>
    public string Casing { get; init; } = "brass";
    /// <summary>Seconds after the shot before the casing ejects (pump action).</summary>
    public float CasingDelay { get; init; }
    public float FlashSize { get; init; } = 1f;
    /// <summary>"player" (warm) or "enemy" (red) tracer palette.</summary>
    public string Tracer { get; init; } = "player";
    public string Sound { get; init; } = "";

    /// <summary>Muzzle distance from the grip along the barrel, px.</summary>
    public float MuzzleLength => MathF.Max(1f, MuzzleX - GripX);

    /// <summary>True for suppressed/silent weapons that stay off the Arena tactical radar.</summary>
    public bool IsSuppressed => LoudnessScale < 0.50f;

    /// <summary>True when this weapon fires explosive ordnance.</summary>
    public bool IsExplosive => BlastRadius > 0f && BlastDamage > 0;

    public static float DegToRad(float degrees) => degrees * (MathF.PI / 180f);
}
