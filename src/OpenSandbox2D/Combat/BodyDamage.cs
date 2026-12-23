namespace OpenSandbox2D.Combat;

/// <summary>Anatomical region struck on a character's 16×24 3/4 body sprite. Pure C#.</summary>
public enum HitZone : byte
{
    Torso = 0,
    Head = 1,
    LeftArm = 2,
    RightArm = 3,
    LeftLeg = 4,
    RightLeg = 5
}

/// <summary>Severed body parts and catastrophic torso trauma tracked on an actor. Pure C#.</summary>
[Flags]
public enum DismemberedParts : byte
{
    None = 0,
    Head = 1 << 0,
    LeftArm = 1 << 1,
    RightArm = 1 << 2,
    LeftLeg = 1 << 3,
    RightLeg = 1 << 4,
    TorsoShredded = 1 << 5,
    /// <summary>Completely blown apart by a close explosive blast; no intact corpse remains.</summary>
    Obliterated = 1 << 6
}

/// <summary>
/// A persistent bullet wound or gore mark in 16×24 south-facing character sprite coordinates.
/// Pure data; the renderer stamps these onto a cached damaged sheet using palette colors only.
/// </summary>
public readonly record struct WoundMark(
    HitZone Zone,
    byte SpriteX,
    byte SpriteY,
    byte Severity,
    byte Seed);

/// <summary>
/// Per-actor anatomical trauma: wounds, severed limbs/head, active bleeding, and mobility/combat impairments.
/// Pure C# (no MonoGame types).
/// </summary>
public sealed class BodyDamageState
{
    public const int MaxWounds = 24;
    private const float DripIntervalBase = 0.55f;

    private readonly List<WoundMark> _wounds = new();
    private float _bleedAccum;
    private float _dripTimer;

    public DismemberedParts Severed { get; private set; }
    public IReadOnlyList<WoundMark> Wounds => _wounds;

    public int HeadDamage { get; private set; }
    public int TorsoDamage { get; private set; }
    public int LeftArmDamage { get; private set; }
    public int RightArmDamage { get; private set; }
    public int LeftLegDamage { get; private set; }
    public int RightLegDamage { get; private set; }

    /// <summary>Active HP lost per second while bleeding.</summary>
    public float BleedRate { get; private set; }
    /// <summary>Seconds remaining on active bleeding.</summary>
    public float BleedTimer { get; private set; }
    /// <summary>Seconds elapsed since lethal death (lets same-blast shotgun pellets keep tearing a falling body).</summary>
    public float TimeSinceDeath { get; set; }
    /// <summary>Monotonic revision counter; increments whenever sprite appearance changes.</summary>
    public int Version { get; private set; }

    public bool IsBleeding => BleedTimer > 0f && BleedRate > 0f;
    public bool IsDecapitated => (Severed & DismemberedParts.Head) != 0;
    public bool HasMissingArm => (Severed & (DismemberedParts.LeftArm | DismemberedParts.RightArm)) != 0;
    public bool HasMissingLeg => (Severed & (DismemberedParts.LeftLeg | DismemberedParts.RightLeg)) != 0;
    public bool IsTorsoShredded => (Severed & DismemberedParts.TorsoShredded) != 0;
    public bool IsObliterated => (Severed & DismemberedParts.Obliterated) != 0;

    /// <summary>Both arms gone: no weapons at all, player or NPC.</summary>
    public bool IsDisarmed => (Severed & BothArms) == BothArms;

    /// <summary>Exactly one arm gone: guns still work, two-handed ones sway badly.</summary>
    public bool IsOneArmed => HasMissingArm && !IsDisarmed;

    private const DismemberedParts BothArms = DismemberedParts.LeftArm | DismemberedParts.RightArm;
    private const DismemberedParts BothLegs = DismemberedParts.LeftLeg | DismemberedParts.RightLeg;

    /// <summary>Spread multiplier for a gun in these hands: one arm can't steady a long gun.</summary>
    public float HandlingSpreadScale(bool twoHanded) => IsOneArmed ? (twoHanded ? 2.4f : 1.35f) : 1f;

    /// <summary>How the body gets around: on two legs, hopping on one, or crawling on none.</summary>
    public Gait Gait =>
        (Severed & BothLegs) == BothLegs ? Gait.Crawl
        : HasMissingLeg ? Gait.Hop
        : Gait.Normal;

    /// <summary>Sprinting needs two working legs.</summary>
    public bool CanSprint => Gait == Gait.Normal && LeftLegDamage < 28 && RightLegDamage < 28;

    public bool IsCrippled => HasMissingLeg || LeftLegDamage >= 28 || RightLegDamage >= 28;

    /// <summary>Movement speed multiplier from leg wounds and dismemberment.</summary>
    public float MoveSpeedScale
    {
        get
        {
            if (Gait == Gait.Crawl)
                return 0.18f;
            if (Gait == Gait.Hop)
                return 0.42f;
            var leftHurt = LeftLegDamage >= 28;
            var rightHurt = RightLegDamage >= 28;
            if (leftHurt && rightHurt)
                return 0.45f;
            if (leftHurt || rightHurt)
                return 0.68f;
            return 1f;
        }
    }

    public int ZoneDamage(HitZone zone) => zone switch
    {
        HitZone.Head => HeadDamage,
        HitZone.LeftArm => LeftArmDamage,
        HitZone.RightArm => RightArmDamage,
        HitZone.LeftLeg => LeftLegDamage,
        HitZone.RightLeg => RightLegDamage,
        _ => TorsoDamage
    };

    public bool IsZoneSevered(HitZone zone) => (Severed & PartForZone(zone)) != 0;

    public static DismemberedParts PartForZone(HitZone zone) => zone switch
    {
        HitZone.Head => DismemberedParts.Head,
        HitZone.LeftArm => DismemberedParts.LeftArm,
        HitZone.RightArm => DismemberedParts.RightArm,
        HitZone.LeftLeg => DismemberedParts.LeftLeg,
        HitZone.RightLeg => DismemberedParts.RightLeg,
        _ => DismemberedParts.None
    };

    public void RecordHit(
        HitZone zone,
        int damage,
        byte spriteX,
        byte spriteY,
        byte severity,
        byte seed,
        float bleedRate,
        float bleedDuration)
    {
        switch (zone)
        {
            case HitZone.Head: HeadDamage += damage; break;
            case HitZone.LeftArm: LeftArmDamage += damage; break;
            case HitZone.RightArm: RightArmDamage += damage; break;
            case HitZone.LeftLeg: LeftLegDamage += damage; break;
            case HitZone.RightLeg: RightLegDamage += damage; break;
            default: TorsoDamage += damage; break;
        }

        var mark = new WoundMark(
            zone,
            (byte)Math.Clamp((int)spriteX, 0, 15),
            (byte)Math.Clamp((int)spriteY, 0, 23),
            (byte)Math.Clamp((int)severity, 1, 3),
            seed);

        if (_wounds.Count >= MaxWounds)
            _wounds.RemoveAt(0);
        _wounds.Add(mark);

        if (bleedRate > 0f && bleedDuration > 0f)
            AddBleed(bleedRate, bleedDuration);

        Version++;
    }

    public bool Sever(DismemberedParts part)
    {
        if (part == DismemberedParts.None || (Severed & part) == part)
            return false;
        Severed |= part;
        Version++;
        return true;
    }

    /// <summary>Severs any flags in <paramref name="parts"/> not already severed, returning only the newly added flags.</summary>
    public DismemberedParts SeverMask(DismemberedParts parts)
    {
        var added = parts & ~Severed;
        if (added == DismemberedParts.None)
            return DismemberedParts.None;
        Severed |= added;
        Version++;
        return added;
    }

    public void AddBleed(float rate, float duration)
    {
        if (rate <= 0f || duration <= 0f)
            return;
        BleedRate = MathF.Min(18f, MathF.Max(BleedRate, rate) + MathF.Min(BleedRate, rate) * 0.35f);
        BleedTimer = MathF.Min(25f, MathF.Max(BleedTimer, duration));
    }

    /// <summary>Advances active bleeding; returns integer HP lost and whether to spawn a ground blood drip.</summary>
    public void TickBleed(float dt, out int bleedDamage, out bool shouldDrip)
    {
        bleedDamage = 0;
        shouldDrip = false;
        if (dt <= 0f || !IsBleeding)
            return;

        var step = MathF.Min(dt, BleedTimer);
        BleedTimer = MathF.Max(0f, BleedTimer - dt);
        _bleedAccum += BleedRate * step;
        if (_bleedAccum >= 1f)
        {
            bleedDamage = (int)_bleedAccum;
            _bleedAccum -= bleedDamage;
        }

        var dripInterval = Math.Clamp(DripIntervalBase * (4f / MathF.Max(1.5f, BleedRate)), 0.16f, 0.75f);
        _dripTimer += dt;
        if (_dripTimer >= dripInterval)
        {
            _dripTimer -= dripInterval;
            shouldDrip = true;
        }

        if (BleedTimer <= 0f)
        {
            BleedRate = 0f;
            _bleedAccum = 0f;
        }
    }

    public void StopBleeding()
    {
        BleedRate = 0f;
        BleedTimer = 0f;
        _bleedAccum = 0f;
        _dripTimer = 0f;
    }

    public void ReduceBleeding(float fraction)
    {
        if (!IsBleeding)
            return;
        var keep = Math.Clamp(1f - fraction, 0f, 1f);
        if (keep <= 0.05f)
        {
            StopBleeding();
            return;
        }

        BleedRate *= keep;
        BleedTimer *= keep;
    }

    /// <summary>Clear superficial wounds when healed back to full HP (e.g. player eats or bandages to full).</summary>
    public void ClearSuperficialWounds()
    {
        if (Severed == DismemberedParts.None && _wounds.Count > 0)
        {
            _wounds.Clear();
            HeadDamage = TorsoDamage = LeftArmDamage = RightArmDamage = LeftLegDamage = RightLegDamage = 0;
            Version++;
        }
    }

    /// <summary>
    /// Puts severed limbs back (field dressing). The head and torso are not limbs: a body missing those is dead anyway.
    /// Wounds on the restored limbs go with them.
    /// </summary>
    public bool RestoreLimbs()
    {
        var limbs = Severed & (BothArms | BothLegs);
        if (limbs == DismemberedParts.None)
            return false;
        Severed &= ~limbs;
        _wounds.RemoveAll(w => (limbs & PartForZone(w.Zone)) != 0);
        if ((limbs & DismemberedParts.LeftArm) != 0) LeftArmDamage = 0;
        if ((limbs & DismemberedParts.RightArm) != 0) RightArmDamage = 0;
        if ((limbs & DismemberedParts.LeftLeg) != 0) LeftLegDamage = 0;
        if ((limbs & DismemberedParts.RightLeg) != 0) RightLegDamage = 0;
        Version++;
        return true;
    }

    /// <summary>Loads saved or synced limb loss: exactly <paramref name="limbs"/> are missing afterwards.</summary>
    public void SetSeveredLimbs(DismemberedParts limbs)
    {
        limbs &= BothArms | BothLegs;
        var next = (Severed & ~(BothArms | BothLegs)) | limbs;
        if (next == Severed)
            return;
        Severed = next;
        Version++;
    }

    /// <summary>LAN: every part the body's owner reports gone (limbs, head, torso, blown apart), exactly.</summary>
    public void SetSeveredAll(DismemberedParts parts)
    {
        if (parts == Severed)
            return;
        Severed = parts;
        Version++;
    }

    /// <summary>The limbs (arms and legs) currently missing.</summary>
    public DismemberedParts SeveredLimbs => Severed & (BothArms | BothLegs);

    public void Reset()
    {
        var changed = Severed != DismemberedParts.None || _wounds.Count > 0;
        Severed = DismemberedParts.None;
        _wounds.Clear();
        HeadDamage = 0;
        TorsoDamage = 0;
        LeftArmDamage = 0;
        RightArmDamage = 0;
        LeftLegDamage = 0;
        RightLegDamage = 0;
        StopBleeding();
        TimeSinceDeath = 0f;
        if (changed)
            Version++;
    }
}
