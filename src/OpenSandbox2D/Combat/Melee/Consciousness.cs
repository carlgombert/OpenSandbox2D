namespace OpenSandbox2D.Combat.Melee;

/// <summary>What changed in a body's consciousness this tick.</summary>
public enum ConsciousnessChange : byte
{
    None = 0,
    KnockedOut,
    WokeUp
}

/// <summary>
/// A body's grip on consciousness, separate from lethal <see cref="Health"/>: blunt hits add daze, daze fades
/// when the hits stop, and full daze knocks the body out for a while. It wakes up groggy (slower, dazed easier).
/// Players and NPCs each own one. Pure C#.
/// </summary>
public sealed class Consciousness
{
    private float _sinceHit = float.MaxValue;

    /// <summary>0..<see cref="DazeRules.Max"/>. Reset to the wake-up level on waking.</summary>
    public float Daze { get; private set; }
    /// <summary>Seconds left unconscious (0 = awake).</summary>
    public float KnockoutTimer { get; private set; }
    /// <summary>How long the current knockout lasts in total.</summary>
    public float KnockoutDuration { get; private set; }
    /// <summary>Seconds of grogginess left after waking.</summary>
    public float GroggyTimer { get; private set; }
    /// <summary>Times knocked out since the last full reset (respawn or revive).</summary>
    public int Knockouts { get; private set; }

    public bool IsUnconscious => KnockoutTimer > 0f;
    public bool IsGroggy => !IsUnconscious && GroggyTimer > 0f;

    /// <summary>0..1 share of the way to a knockout.</summary>
    public float DazeFraction(DazeRules rules) => rules.Max <= 0f ? 0f : Math.Clamp(Daze / rules.Max, 0f, 1f);

    /// <summary>Walking speed multiplier from grogginess.</summary>
    public float SpeedScale(DazeRules rules) => IsGroggy ? rules.GroggySpeed : 1f;

    /// <summary>
    /// Adds daze from a blunt hit. Returns true when this hit knocked the body out. Hits on a body that is already out
    /// keep it out a little longer instead.
    /// </summary>
    public bool AddDaze(float amount, DazeRules rules)
    {
        if (amount <= 0f)
            return false;
        _sinceHit = 0f;
        if (IsUnconscious)
        {
            var extra = amount * rules.KnockoutExtendPerDaze;
            KnockoutTimer = MathF.Min(rules.KnockoutMaxSeconds, KnockoutTimer + extra);
            KnockoutDuration = MathF.Max(KnockoutDuration, KnockoutTimer);
            return false;
        }

        if (IsGroggy)
            amount *= rules.GroggyDazeScale;
        Daze += amount;
        if (Daze < rules.Max)
            return false;

        var overflow = Daze - rules.Max;
        KnockOut(rules.KnockoutSeconds + overflow * rules.KnockoutPerOverflow, rules);
        return true;
    }

    /// <summary>Out cold for <paramref name="seconds"/> (clamped to the rules' maximum).</summary>
    public void KnockOut(float seconds, DazeRules rules)
    {
        var wasOut = IsUnconscious;
        Daze = rules.Max;
        KnockoutTimer = Math.Clamp(seconds, 0.1f, rules.KnockoutMaxSeconds);
        KnockoutDuration = KnockoutTimer;
        GroggyTimer = 0f;
        if (!wasOut)
            Knockouts++;
    }

    public ConsciousnessChange Tick(float dt, DazeRules rules)
    {
        if (dt <= 0f)
            return ConsciousnessChange.None;

        if (IsUnconscious)
        {
            KnockoutTimer = MathF.Max(0f, KnockoutTimer - dt);
            if (KnockoutTimer > 0f)
                return ConsciousnessChange.None;
            Daze = MathF.Min(rules.Max * 0.95f, rules.WakeDaze);
            GroggyTimer = rules.GroggySeconds;
            _sinceHit = 0f;
            return ConsciousnessChange.WokeUp;
        }

        GroggyTimer = MathF.Max(0f, GroggyTimer - dt);
        if (_sinceHit < float.MaxValue)
            _sinceHit += dt;
        if (_sinceHit >= rules.RecoverDelay && Daze > 0f)
            Daze = MathF.Max(0f, Daze - rules.RecoverRate * dt);
        return ConsciousnessChange.None;
    }

    /// <summary>Wakes immediately, clear-headed (respawn, revive, story reset).</summary>
    public void Reset()
    {
        Daze = 0f;
        KnockoutTimer = 0f;
        KnockoutDuration = 0f;
        GroggyTimer = 0f;
        Knockouts = 0;
        _sinceHit = float.MaxValue;
    }

    /// <summary>Overwrite from an authority (a LAN host's snapshot).</summary>
    public void Set(float daze, float knockoutTimer, float groggyTimer)
    {
        Daze = MathF.Max(0f, daze);
        KnockoutTimer = MathF.Max(0f, knockoutTimer);
        KnockoutDuration = MathF.Max(KnockoutDuration, KnockoutTimer);
        GroggyTimer = MathF.Max(0f, groggyTimer);
    }
}
