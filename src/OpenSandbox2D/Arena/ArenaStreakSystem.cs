namespace OpenSandbox2D.Arena;

public enum ArenaStreakKind
{
    None = 0,
    UavRecon = 3,
    HeavyFlakVest = 5,
    MortarStrike = 7
}

public sealed class ActiveUav
{
    public string OwnerKey { get; }
    public ArenaTeam Team { get; }
    public float Remaining { get; set; }

    public ActiveUav(string ownerKey, ArenaTeam team, float duration)
    {
        OwnerKey = ownerKey;
        Team = team;
        Remaining = duration;
    }
}

public sealed class ActiveMortarBarrage
{
    public string OwnerKey { get; }
    public int OwnerSimId { get; }
    public string? OwnerBotId { get; }
    public ArenaTeam Team { get; }
    public float CenterX { get; }
    public float CenterY { get; }
    public float Radius { get; }
    public float WarningRemaining { get; set; }
    public float TotalWarning { get; }
    public int ShellsRemaining { get; set; }
    public float NextShellTimer { get; set; }

    public ActiveMortarBarrage(
        string ownerKey,
        int ownerSimId,
        string? ownerBotId,
        ArenaTeam team,
        float centerX,
        float centerY,
        float radius = 64f,
        float warningSeconds = 1.2f,
        int shells = 4)
    {
        OwnerKey = ownerKey;
        OwnerSimId = ownerSimId;
        OwnerBotId = ownerBotId;
        Team = team;
        CenterX = centerX;
        CenterY = centerY;
        Radius = radius;
        WarningRemaining = warningSeconds;
        TotalWarning = warningSeconds;
        ShellsRemaining = shells;
        NextShellTimer = 0f;
    }
}

public readonly record struct MortarShellImpact(
    string OwnerKey,
    int OwnerSimId,
    string? OwnerBotId,
    ArenaTeam Team,
    float X,
    float Y,
    float BlastRadius,
    int BlastDamage);

/// <summary>
/// Manages the 3 Arena killstreaks:
/// - 3 kills: UAV Recon (15s enemy radar sweep; bypassed by Ghost perk)
/// - 5 kills: Heavy Flak Vest (+60 absorptive armor shield)
/// - 7 kills: Mortar Strike (1.2s warning whistle + pulsing ring, then 4 staggered shells)
/// </summary>
public sealed class ArenaStreakSystem
{
    public const float UavDuration = 15f;
    public const int FlakArmorGrant = 60;
    public const float MortarWarningSeconds = 1.2f;
    public const float MortarZoneRadius = 64f;
    public const float MortarShellBlastRadius = 54f;
    public const int MortarShellDamage = 95;
    public const float MortarShellSpacing = 0.35f;

    private readonly List<ActiveUav> _uavs = new();
    private readonly List<ActiveMortarBarrage> _mortars = new();
    private readonly List<MortarShellImpact> _impacts = new();
    private readonly Random _rng;

    public ArenaStreakSystem(int seed = 17)
    {
        _rng = new Random(seed);
    }

    public IReadOnlyList<ActiveUav> ActiveUavs => _uavs;
    public IReadOnlyList<ActiveMortarBarrage> ActiveMortars => _mortars;

    public void Clear()
    {
        _uavs.Clear();
        _mortars.Clear();
        _impacts.Clear();
    }

    /// <summary>Check if a newly incremented killstreak unlocks a reward.</summary>
    public ArenaStreakKind OnKillEarned(ArenaCombatant killer, bool enabled)
    {
        if (!enabled)
            return ArenaStreakKind.None;

        if (killer.CurrentStreak == 3)
        {
            killer.UavReady = true;
            return ArenaStreakKind.UavRecon;
        }
        if (killer.CurrentStreak == 5)
        {
            killer.FlakReady = true;
            return ArenaStreakKind.HeavyFlakVest;
        }
        if (killer.CurrentStreak == 7)
        {
            killer.MortarReady = true;
            return ArenaStreakKind.MortarStrike;
        }
        return ArenaStreakKind.None;
    }

    /// <summary>Returns the highest ready killstreak on a combatant.</summary>
    public static ArenaStreakKind HighestReady(ArenaCombatant c)
    {
        if (c.MortarReady) return ArenaStreakKind.MortarStrike;
        if (c.FlakReady) return ArenaStreakKind.HeavyFlakVest;
        if (c.UavReady) return ArenaStreakKind.UavRecon;
        return ArenaStreakKind.None;
    }

    public static string StreakName(ArenaStreakKind kind) => kind switch
    {
        ArenaStreakKind.UavRecon => "UAV Recon",
        ArenaStreakKind.HeavyFlakVest => "Heavy Flak Vest",
        ArenaStreakKind.MortarStrike => "Mortar Strike",
        _ => ""
    };

    /// <summary>Activate the highest ready killstreak for <paramref name="owner"/>.</summary>
    public ArenaStreakKind ActivateHighestReady(ArenaCombatant owner, float targetX, float targetY)
    {
        var kind = HighestReady(owner);
        if (kind == ArenaStreakKind.None)
            return ArenaStreakKind.None;
        Activate(kind, owner, targetX, targetY);
        return kind;
    }

    /// <summary>
    /// Starts <paramref name="kind"/> for <paramref name="owner"/> whether or not this copy thinks it is ready
    /// (a LAN guest mirroring the host's call: the host already checked).
    /// </summary>
    public void Activate(ArenaStreakKind kind, ArenaCombatant owner, float targetX, float targetY)
    {
        switch (kind)
        {
            case ArenaStreakKind.UavRecon:
                owner.UavReady = false;
                _uavs.Add(new ActiveUav(owner.Key, owner.Team, UavDuration));
                break;

            case ArenaStreakKind.HeavyFlakVest:
                owner.FlakReady = false;
                owner.ArmorHp = Math.Min(100, owner.ArmorHp + FlakArmorGrant);
                owner.MaxArmorHp = Math.Max(owner.MaxArmorHp, owner.ArmorHp);
                break;

            case ArenaStreakKind.MortarStrike:
                owner.MortarReady = false;
                _mortars.Add(new ActiveMortarBarrage(
                    owner.Key, owner.SimId, owner.BotId, owner.Team,
                    targetX, targetY, MortarZoneRadius, MortarWarningSeconds, shells: 4));
                break;
        }
    }

    public bool HasUavFor(string viewerKey, ArenaTeam viewerTeam, bool isTeamMode)
    {
        foreach (var u in _uavs)
        {
            if (string.Equals(u.OwnerKey, viewerKey, StringComparison.OrdinalIgnoreCase))
                return true;
            if (isTeamMode && viewerTeam != ArenaTeam.None && u.Team == viewerTeam)
                return true;
        }
        return false;
    }

    public IReadOnlyList<MortarShellImpact> Step(float dt)
    {
        _impacts.Clear();

        for (int i = _uavs.Count - 1; i >= 0; i--)
        {
            _uavs[i].Remaining -= dt;
            if (_uavs[i].Remaining <= 0f)
                _uavs.RemoveAt(i);
        }

        for (int i = _mortars.Count - 1; i >= 0; i--)
        {
            var m = _mortars[i];
            if (m.WarningRemaining > 0f)
            {
                m.WarningRemaining = MathF.Max(0f, m.WarningRemaining - dt);
                continue;
            }

            m.NextShellTimer -= dt;
            while (m.ShellsRemaining > 0 && m.NextShellTimer <= 0f)
            {
                float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
                float dist = (float)Math.Sqrt(_rng.NextDouble()) * (m.Radius * 0.72f);
                float sx = m.CenterX + MathF.Cos(angle) * dist;
                float sy = m.CenterY + MathF.Sin(angle) * dist;

                _impacts.Add(new MortarShellImpact(
                    m.OwnerKey, m.OwnerSimId, m.OwnerBotId, m.Team,
                    sx, sy, MortarShellBlastRadius, MortarShellDamage));

                m.ShellsRemaining--;
                m.NextShellTimer += MortarShellSpacing;
            }

            if (m.ShellsRemaining <= 0)
                _mortars.RemoveAt(i);
        }

        return _impacts;
    }
}
