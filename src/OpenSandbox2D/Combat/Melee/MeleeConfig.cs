using System.Text.Json;

namespace OpenSandbox2D.Combat.Melee;

/// <summary>Frame data and effect of one move. Seconds and world pixels. Pure.</summary>
public sealed class MoveData
{
    /// <summary>Telegraph before the move can connect. Getting hit here cancels it.</summary>
    public float Windup { get; init; } = 0.12f;
    /// <summary>How long the move can connect.</summary>
    public float Active { get; init; } = 0.06f;
    /// <summary>Open to punishment afterwards.</summary>
    public float Recovery { get; init; } = 0.18f;
    /// <summary>Distance from the attacker's feet to the defender's feet that still connects.</summary>
    public float Reach { get; init; } = 16f;
    /// <summary>Full cone in degrees around the attack direction.</summary>
    public float Arc { get; init; } = 80f;
    /// <summary>Daze added on a clean hit (see <see cref="DazeRules.Max"/>).</summary>
    public float Daze { get; init; }
    /// <summary>Health taken on a clean hit. Melee never takes the last point unless <see cref="MeleeConfig.Lethal"/>.</summary>
    public int Damage { get; init; }
    /// <summary>Push speed (px/s) given to the defender.</summary>
    public float Knockback { get; init; }
    /// <summary>Seconds the defender reels and cannot act.</summary>
    public float Stagger { get; init; }
    /// <summary>Seconds both bodies freeze on contact.</summary>
    public float HitStop { get; init; } = 0.04f;
    /// <summary>Distance the attacker steps forward over windup and active frames.</summary>
    public float Lunge { get; init; }
    /// <summary>Seconds on the ground when this move knocks down (throws, takedown, and heavy hits on a dazed body).</summary>
    public float Knockdown { get; init; }
    /// <summary>Guard does not stop it (shove).</summary>
    public bool Unblockable { get; init; }
    /// <summary>Only hits bodies on the ground (ground-and-pound).</summary>
    public bool GroundOnly { get; init; }
    /// <summary>Camera shake (0..1) when it lands near the camera.</summary>
    public float Trauma { get; init; } = 0.06f;
}

/// <summary>How daze builds, fades and knocks someone out. Pure.</summary>
public sealed class DazeRules
{
    /// <summary>Daze at which the body drops unconscious.</summary>
    public float Max { get; init; } = 100f;
    /// <summary>Seconds after the last hit before daze starts to fade.</summary>
    public float RecoverDelay { get; init; } = 1.8f;
    /// <summary>Daze lost per second once fading.</summary>
    public float RecoverRate { get; init; } = 12f;
    /// <summary>Unconscious for this long when knocked out exactly at <see cref="Max"/>.</summary>
    public float KnockoutSeconds { get; init; } = 9f;
    /// <summary>Extra seconds out per point of daze over <see cref="Max"/>.</summary>
    public float KnockoutPerOverflow { get; init; } = 0.08f;
    public float KnockoutMaxSeconds { get; init; } = 16f;
    /// <summary>Hits on an unconscious body keep it out this many seconds longer per daze point (capped).</summary>
    public float KnockoutExtendPerDaze { get; init; } = 0.03f;
    /// <summary>Seconds of grogginess after waking up.</summary>
    public float GroggySeconds { get; init; } = 6f;
    /// <summary>Daze a body wakes up with: the next knockout comes quicker.</summary>
    public float WakeDaze { get; init; } = 40f;
    /// <summary>Daze taken while groggy is multiplied by this.</summary>
    public float GroggyDazeScale { get; init; } = 1.25f;
    /// <summary>Walking speed multiplier while groggy.</summary>
    public float GroggySpeed { get; init; } = 0.72f;
}

/// <summary>Melee tuning from <c>content/data/melee.json</c>. Pure.</summary>
public sealed class MeleeConfig
{
    public Dictionary<string, MoveData> Moves { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public DazeRules Daze { get; init; } = new();

    /// <summary>When false (default) fists and throws never take a body's last health point.</summary>
    public bool Lethal { get; init; }

    /// <summary>Seconds after a punch in which the next Attack continues the combo (jab, cross, hook).</summary>
    public float ComboWindow { get; init; } = 0.5f;
    /// <summary>A press this long before a move can start is kept and played when it can.</summary>
    public float InputBuffer { get; init; } = 0.16f;
    /// <summary>Full cone (degrees) in front of a guarding body that the guard covers.</summary>
    public float GuardArc { get; init; } = 140f;
    /// <summary>Fraction of daze that gets through a guard.</summary>
    public float GuardChip { get; init; } = 0.2f;
    /// <summary>Fraction of knockback that gets through a guard.</summary>
    public float GuardPush { get; init; } = 0.45f;
    public float GuardSpeed { get; init; } = 0.45f;
    /// <summary>Daze multiplier for a hit that interrupts the defender's wind-up.</summary>
    public float CounterScale { get; init; } = 1.5f;
    /// <summary>Daze multiplier for a hit from behind.</summary>
    public float BehindScale { get; init; } = 1.35f;
    /// <summary>Daze multiplier while the defender is staggered or held.</summary>
    public float OpenScale { get; init; } = 1.15f;
    /// <summary>A power hit (hook, kick) on a body dazed past this fraction knocks it down.</summary>
    public float KnockdownDazeFraction { get; init; } = 0.7f;
    /// <summary>Seconds on the ground for a power hit knockdown.</summary>
    public float PowerKnockdownSeconds { get; init; } = 1.1f;

    /// <summary>Feet-to-feet distance from which a grab can be started on a target.</summary>
    public float TargetRange { get; init; } = 34f;
    /// <summary>Distance the held body is kept at in front of the holder.</summary>
    public float ClinchDistance { get; init; } = 9f;
    /// <summary>The holder lets go on their own after this long.</summary>
    public float ClinchMaxSeconds { get; init; } = 5f;
    public float ClinchWalkSpeed { get; init; } = 0.4f;
    /// <summary>Struggle gained per button press while held; 1 breaks free.</summary>
    public float EscapePerPress { get; init; } = 0.17f;
    /// <summary>Struggle lost per second.</summary>
    public float EscapeDecay { get; init; } = 0.2f;
    /// <summary>A knee costs the held body this much struggle.</summary>
    public float EscapeKneeLoss { get; init; } = 0.25f;
    /// <summary>Holder reels this long when the held body breaks free.</summary>
    public float BreakStagger { get; init; } = 0.35f;

    /// <summary>A grab while sprinting at the target within this distance becomes a tackle.</summary>
    public float TackleRange { get; init; } = 30f;
    public float ThrowDistance { get; init; } = 52f;
    public float ThrowSeconds { get; init; } = 0.42f;
    public float ThrowHeight { get; init; } = 12f;
    public float SuplexSeconds { get; init; } = 0.5f;
    public float SuplexHeight { get; init; } = 20f;
    public float TakedownSeconds { get; init; } = 0.26f;
    /// <summary>A thrown body bowls over anyone it passes this close to.</summary>
    public float BowlRadius { get; init; } = 8f;
    /// <summary>Daze for a body that hits a wall mid-throw, on top of the landing.</summary>
    public float WallSlamDaze { get; init; } = 18f;
    /// <summary>Seconds for the get-up after a knockdown.</summary>
    public float GetUpSeconds { get; init; } = 0.5f;

    public float DodgeDistance { get; init; } = 22f;
    public float DodgeSeconds { get; init; } = 0.2f;
    /// <summary>Hits pass through for this long at the start of a dodge.</summary>
    public float DodgeInvulnerable { get; init; } = 0.16f;
    public float DodgeCooldown { get; init; } = 0.45f;

    /// <summary>Knockback decays by this rate per second (exponential).</summary>
    public float KnockbackDecay { get; init; } = 12f;

    public MoveData Move(MeleeMove move) =>
        Moves.TryGetValue(MeleeMoves.Key(move), out var data) ? data : Fallback(move);

    /// <summary>Built-in frame data so a missing JSON entry still plays.</summary>
    public static MoveData Fallback(MeleeMove move) => move switch
    {
        MeleeMove.Jab => new MoveData { Windup = 0.09f, Active = 0.06f, Recovery = 0.13f, Reach = 17f, Daze = 13f, Damage = 2, Knockback = 45f, Stagger = 0.22f, HitStop = 0.05f, Lunge = 3f },
        MeleeMove.Cross => new MoveData { Windup = 0.13f, Active = 0.07f, Recovery = 0.2f, Reach = 18f, Daze = 19f, Damage = 3, Knockback = 70f, Stagger = 0.3f, HitStop = 0.06f, Lunge = 4f },
        MeleeMove.Hook => new MoveData { Windup = 0.2f, Active = 0.08f, Recovery = 0.3f, Reach = 17f, Arc = 110f, Daze = 30f, Damage = 4, Knockback = 100f, Stagger = 0.45f, HitStop = 0.09f, Lunge = 4f, Trauma = 0.14f },
        MeleeMove.Kick => new MoveData { Windup = 0.22f, Active = 0.08f, Recovery = 0.32f, Reach = 23f, Arc = 70f, Daze = 22f, Damage = 3, Knockback = 140f, Stagger = 0.42f, HitStop = 0.08f, Lunge = 5f, Trauma = 0.12f },
        MeleeMove.Shove => new MoveData { Windup = 0.08f, Active = 0.06f, Recovery = 0.18f, Reach = 16f, Arc = 100f, Daze = 2f, Knockback = 190f, Stagger = 0.5f, HitStop = 0.04f, Unblockable = true, Lunge = 2f },
        MeleeMove.Grab => new MoveData { Windup = 0.12f, Active = 0.08f, Recovery = 0.34f, Reach = 16f, Arc = 90f, HitStop = 0.05f, Lunge = 4f },
        MeleeMove.Tackle => new MoveData { Windup = 0.06f, Active = 0.16f, Recovery = 0.5f, Reach = 18f, Arc = 70f, Daze = 16f, Damage = 2, HitStop = 0.1f, Lunge = 18f, Knockdown = 1.3f, Trauma = 0.2f },
        MeleeMove.Knee => new MoveData { Windup = 0.13f, Active = 0.06f, Recovery = 0.2f, Reach = 14f, Arc = 140f, Daze = 20f, Damage = 3, HitStop = 0.07f, Trauma = 0.1f },
        MeleeMove.Throw => new MoveData { Windup = 0.22f, Active = 0.05f, Recovery = 0.3f, Daze = 18f, Damage = 3, HitStop = 0.08f, Knockdown = 1.2f, Trauma = 0.22f },
        MeleeMove.Suplex => new MoveData { Windup = 0.3f, Active = 0.05f, Recovery = 0.45f, Daze = 42f, Damage = 5, HitStop = 0.12f, Knockdown = 1.6f, Trauma = 0.35f },
        MeleeMove.Takedown => new MoveData { Windup = 0.2f, Active = 0.05f, Recovery = 0.3f, Daze = 14f, Damage = 2, HitStop = 0.08f, Knockdown = 1.5f, Trauma = 0.18f },
        MeleeMove.GroundPound => new MoveData { Windup = 0.16f, Active = 0.06f, Recovery = 0.22f, Reach = 18f, Arc = 120f, Daze = 24f, Damage = 3, HitStop = 0.07f, GroundOnly = true, Trauma = 0.1f },
        MeleeMove.Release => new MoveData { Windup = 0.04f, Active = 0.04f, Recovery = 0.14f, Knockback = 120f, Stagger = 0.25f },
        MeleeMove.Dodge => new MoveData { Windup = 0f, Active = 0.2f, Recovery = 0.1f },
        _ => new MoveData()
    };

    public static MeleeConfig LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path)) : new MeleeConfig();

    public static MeleeConfig Parse(string json) =>
        JsonSerializer.Deserialize<MeleeConfig>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? new MeleeConfig();
}
