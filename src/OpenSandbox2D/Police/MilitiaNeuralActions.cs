using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;

namespace OpenSandbox2D.Police;

/// <summary>How a neural militia unit moves this tick.</summary>
public enum MilitiaMove
{
    Stop,
    /// <summary>Walk along <see cref="MilitiaIntent.DirX"/>, <see cref="MilitiaIntent.DirY"/> (compass moves 0..7).</summary>
    Step,
    /// <summary>A* toward the target in sight, else the freshest known position.</summary>
    Pursue,
    Cover,
    FlankLeft,
    FlankRight,
    Retreat
}

/// <summary>A decoded policy action, ready for the militia unit's locomotion and shot path.</summary>
public readonly record struct MilitiaIntent(MilitiaMove Move, float DirX, float DirY, int Aim, bool Fire, bool Reload);

/// <summary>
/// Maps the arena policy's (Move, Aim, Combat) action onto a militia intent, by the same rules the arena bots
/// execute it (<see cref="ArenaBotBrain"/>): cover needs a gun and a threat, flank/retreat need a threat (layout 2
/// only), swap and killstreak do nothing in town. Also holds the arena's fair-play numbers so the militia plays by
/// them: walk speed never above the player's, aim turn rate, aim error and fire cadence. Pure C#.
/// </summary>
public static class MilitiaNeuralActions
{
    /// <summary>Aim turn rate of arena Neural bots, rad/s.</summary>
    public const float TurnSpeed = 7.8f;
    /// <summary>Random aim error of arena Neural bots at the moment of firing, degrees.</summary>
    public const float AimErrorDegrees = 2.2f;
    /// <summary>Fire interval multiplier of arena Neural bots.</summary>
    public const float FireCadenceScale = 0.88f;
    /// <summary>A remembered position older than this is no longer a threat to flank, retreat from or hide from (layout 2).</summary>
    public const float ThreatMemorySeconds = 6f;
    /// <summary>Within this distance an enemy is sensed in any direction; beyond it only inside the awareness arc.</summary>
    public const float CloseSenseRange = 84f;
    /// <summary>Half-width of the arena bots' awareness arc around the aim (~230° in all), radians.</summary>
    public const float AwarenessHalfArc = 2.0f;

    /// <summary>
    /// Top walking speed before leg injuries: the player's walking speed, as for arena bots. Locomotion applies
    /// the body's own leg multiplier on top, so it can only be slower.
    /// </summary>
    public static float WalkSpeed => Player.Speed;

    public static MilitiaIntent Decode(ArenaNeuralAction a, int layout, bool hasThreat, bool isMelee)
    {
        var move = MilitiaMove.Stop;
        float dx = 0f, dy = 0f;
        if (a.Move is >= 0 and < 8)
        {
            move = MilitiaMove.Step;
            (dx, dy) = ArenaNeuralObs.MoveActionVector(a.Move);
        }
        else if (a.Move == ArenaNeuralPolicy.MoveNavPursuit)
        {
            move = MilitiaMove.Pursue;
        }
        else if (a.Move == ArenaNeuralPolicy.MoveNavCover)
        {
            move = !isMelee && hasThreat ? MilitiaMove.Cover : MilitiaMove.Stop;
        }
        else if (layout == 2 && hasThreat)
        {
            move = a.Move switch
            {
                ArenaNeuralPolicy.MoveFlankLeft => MilitiaMove.FlankLeft,
                ArenaNeuralPolicy.MoveFlankRight => MilitiaMove.FlankRight,
                ArenaNeuralPolicy.MoveRetreat => MilitiaMove.Retreat,
                _ => MilitiaMove.Stop
            };
        }

        bool fire = a.Combat == ArenaNeuralPolicy.CombatFire;
        bool reload = a.Combat == ArenaNeuralPolicy.CombatReload && !isMelee;
        int aim = a.Aim is >= 0 and < ArenaNeuralPolicy.AimActions ? a.Aim : ArenaNeuralPolicy.AimHold;
        return new MilitiaIntent(move, dx, dy, aim, fire, reload);
    }

    /// <summary>Aim angle after one tick of aim action <paramref name="aim"/>: the arena bots' own actuator.</summary>
    public static float NextAim(int aim, in MilitiaSense s, float moveX, float moveY, float dt) =>
        ArenaBotBrain.NeuralAimOutcome(
            aim, s.AimAngle,
            s.HasPrimary, s.Primary.X, s.Primary.Y,
            s.LastSeenTimer, s.LastSeenX, s.LastSeenY,
            moveX, moveY, s.Cx, s.Cy,
            usesConeVision: false, TurnSpeed, dt);

    /// <summary>Longest shot the unit may take: inside sight and 98% of the weapon's range (arena rule).</summary>
    public static float MaxShootDistance(Weapon? weapon, float sightRange) =>
        weapon is null ? sightRange : MathF.Min(sightRange, weapon.Range * 0.98f);

    /// <summary>The trigger is only pulled at a target in sight and in range (no blind wall-shooting).</summary>
    public static bool TargetInFireRange(in MilitiaSense s)
    {
        if (!s.HasPrimary)
            return false;
        bool safeRpg = s.Weapon is null || !s.Weapon.IsExplosive || s.PrimaryDist >= 62f;
        return safeRpg && s.PrimaryDist <= MaxShootDistance(s.Weapon, s.SightRange);
    }

    /// <summary>
    /// Arena sight rule: line of sight (checked by the caller) within sight range, and either close by, inside the
    /// awareness arc around the aim, or the one who just shot us.
    /// </summary>
    public static bool InSenseArc(float dx, float dy, float aimAngle, float sightRange, bool justHitMe)
    {
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist > sightRange)
            return false;
        return dist <= CloseSenseRange || justHitMe ||
               MathF.Abs(ArenaFlashlight.WrapAngle(MathF.Atan2(dy, dx) - aimAngle)) <= AwarenessHalfArc;
    }

    /// <summary>
    /// Where the threat is for cover, flank and retreat. Layout 1: the target in sight, else the unit's last-known
    /// position. Layout 2: the target in sight, else the freshest tracked enemy no older than
    /// <see cref="ThreatMemorySeconds"/>.
    /// </summary>
    public static bool TryGetThreat(int layout, in MilitiaSense s, ArenaEnemyTracker tracker, out float x, out float y)
    {
        if (s.HasPrimary)
        {
            x = s.Primary.X;
            y = s.Primary.Y;
            return true;
        }
        if (layout == 1)
        {
            x = s.LastSeenX;
            y = s.LastSeenY;
            return s.LastSeenTimer > 0f;
        }
        x = y = 0f;
        float best = ThreatMemorySeconds;
        bool found = false;
        foreach (var t in tracker.Tracks)
        {
            if (t.Known && t.SinceSeen <= best)
            {
                best = t.SinceSeen;
                x = t.X;
                y = t.Y;
                found = true;
            }
        }
        return found;
    }

    /// <summary>Seconds until the next shot after firing: the weapon interval scaled and jittered like an arena Neural bot.</summary>
    public static float NextFireCooldown(float fireInterval, double roll01) =>
        MathF.Max(0.10f, fireInterval * FireCadenceScale * (0.85f + (float)roll01 * 0.35f));

    /// <summary>Angle of the shot actually fired: the aim plus a random error of up to <see cref="AimErrorDegrees"/>.</summary>
    public static float FireAngle(float aimAngle, double roll01) =>
        aimAngle + Weapon.DegToRad(((float)roll01 * 2f - 1f) * AimErrorDegrees);
}
