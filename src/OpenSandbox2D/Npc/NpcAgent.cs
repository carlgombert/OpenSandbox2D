using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Per-NPC perception tuning (optional JSON block in npcs.json; defaults derived from tier/panic).
/// </summary>
public sealed class PerceptionProfile
{
    public float SightRange { get; init; } = 160f;
    public float SightFovDegrees { get; init; } = 135f;
    public float PeripheralRange { get; init; } = 28f;
    public float HearingScale { get; init; } = 1.0f;
    public float AimReactRange { get; init; } = 135f;
    public float AimConeDegrees { get; init; } = 22f;

    public static PerceptionProfile DefaultFor(NpcTier tier, PanicKind panic) => (tier, panic) switch
    {
        (_, PanicKind.Fight) => new PerceptionProfile { SightRange = 175f, SightFovDegrees = 145f, HearingScale = 1.15f },
        (NpcTier.Background, _) => new PerceptionProfile { SightRange = 135f, SightFovDegrees = 125f, HearingScale = 0.9f },
        _ => new PerceptionProfile()
    };
}

public enum CombatStyle
{
    Coward,
    Defensive,
    Aggressive,
    Stoic
}

/// <summary>
/// Per-NPC combat & panic tuning (optional JSON block in npcs.json; defaults derived from <see cref="PanicKind"/>).
/// </summary>
public sealed class CombatProfile
{
    public CombatStyle Style { get; init; } = CombatStyle.Stoic;
    public string WeaponId { get; init; } = "npc_pistol";
    public float PreferredRangeMin { get; init; } = 64f;
    public float PreferredRangeMax { get; init; } = 136f;
    public float TelegraphSeconds { get; init; } = 0.32f;
    public float FireInterval { get; init; } = 0.85f;
    public int BurstMagSize { get; init; } = 6;
    public float ReloadSeconds { get; init; } = 1.6f;
    /// <summary>If HP/MaxHP drops at or below this ratio, fighter breaks and flees (0 = never).</summary>
    public float FleeHealthRatio { get; init; } = 0f;
    public bool FleeThroughDoors { get; init; } = true;

    public static CombatProfile DefaultFor(PanicKind panic, string? npcId = null)
    {
        if (panic == PanicKind.Flee)
            return new CombatProfile { Style = CombatStyle.Coward, FleeThroughDoors = true };
        if (panic == PanicKind.Ignore)
            return new CombatProfile { Style = CombatStyle.Stoic, FleeThroughDoors = false };

        // Fighting cast defaults: Valera & Sergei are aggressive; shopkeeper/foreman are defensive.
        var aggressive = npcId is not null &&
                         (npcId.Contains("guard", StringComparison.OrdinalIgnoreCase) ||
                          npcId.Contains("sergei", StringComparison.OrdinalIgnoreCase));
        return aggressive
            ? new CombatProfile
            {
                Style = CombatStyle.Aggressive,
                WeaponId = "npc_pistol",
                PreferredRangeMin = 48f,
                PreferredRangeMax = 148f,
                TelegraphSeconds = 0.26f,
                FireInterval = 0.72f,
                BurstMagSize = 8,
                ReloadSeconds = 1.4f
            }
            : new CombatProfile
            {
                Style = CombatStyle.Defensive,
                WeaponId = "npc_pistol",
                PreferredRangeMin = 72f,
                PreferredRangeMax = 140f,
                TelegraphSeconds = 0.34f,
                FireInterval = 0.9f,
                BurstMagSize = 6,
                ReloadSeconds = 1.6f
            };
    }

    public static CombatStyle ParseStyle(string? raw, PanicKind fallbackPanic) =>
        (raw ?? "").Trim().ToLowerInvariant() switch
        {
            "coward" or "flee" => CombatStyle.Coward,
            "defensive" => CombatStyle.Defensive,
            "aggressive" or "guard" => CombatStyle.Aggressive,
            "stoic" or "ignore" => CombatStyle.Stoic,
            _ => fallbackPanic switch
            {
                PanicKind.Flee => CombatStyle.Coward,
                PanicKind.Fight => CombatStyle.Defensive,
                _ => CombatStyle.Stoic
            }
        };
}

/// <summary>Host-owned AI wrapper pairing an <see cref="Entities.Npc"/> with its brain state and profiles.</summary>
public sealed class NpcAgent
{
    public Entities.Npc Entity { get; }
    public NpcBlackboard Brain { get; } = new();
    public PerceptionProfile Perception { get; }
    public CombatProfile Combat { get; }

    public NpcAgent(
        Entities.Npc entity,
        PerceptionProfile? perception = null,
        CombatProfile? combat = null)
    {
        Entity = entity;
        Perception = perception ?? PerceptionProfile.DefaultFor(entity.Tier, entity.Panic);
        Combat = combat ?? CombatProfile.DefaultFor(entity.Panic, entity.Id);
        Brain.MagShotsLeft = Combat.BurstMagSize;
    }
}
