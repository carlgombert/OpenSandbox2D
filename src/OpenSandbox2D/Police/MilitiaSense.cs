using OpenSandbox2D.Combat;

namespace OpenSandbox2D.Police;

/// <summary>One wanted player as a neural militia unit sees them this tick (feet position, like arena combatants). Pure C#.</summary>
public struct MilitiaEnemyView
{
    public int PlayerId;
    public float X, Y;
    public float Health01;
    /// <summary><see cref="Arena.ArenaNeuralObs.WeaponClassIndex"/> of the weapon in hand, -1 for none.</summary>
    public int WeaponClass;
}

/// <summary>
/// Everything a neural militia unit senses at a decision, in the terms the arena policy was trained on.
/// Positions are feet positions in world pixels (the arena convention). Only things the unit could see, hear or be
/// told over the radio are here: <see cref="Primary"/> and <see cref="Secondary"/> are in line of sight, the
/// last-known position is its own memory, and the callout is the squad's shared last sighting (the open-world
/// stand-in for the arena radar ping). Pure C#.
/// </summary>
public struct MilitiaSense
{
    public float Cx, Cy;
    public float VelX, VelY;
    public float AimAngle;

    public float Health01;
    /// <summary>Body-armour mitigation 0..1 (the arena observation reads armour hit points / 100).</summary>
    public float Armor01;
    public float SpeedScale;
    public bool OneArmed, Disarmed, Bleeding;
    public float TookDamageRecent;
    public float SinceSpawn;

    public Weapon? Weapon;
    public float MagRatio;
    public bool Reloading;
    public bool FireReady;
    public float SightRange;

    public bool HasPrimary;
    public MilitiaEnemyView Primary;
    public float PrimaryDist;
    public bool HasSecondary;
    public MilitiaEnemyView Secondary;

    public float LastSeenX, LastSeenY, LastSeenTimer;

    public bool HasCallout;
    public float CalloutX, CalloutY;
    /// <summary>1 when the squad saw the target just now, falling to 0 as the call-out goes stale.</summary>
    public float CalloutFreshness;

    public float NavDirX, NavDirY;
    public bool HasNav;

    public bool HasAlly;
    public float AllyX, AllyY;
    public float AllyHealth01;

    /// <summary>The magazine is not full and no reload is running.</summary>
    public bool CanReload;
}
