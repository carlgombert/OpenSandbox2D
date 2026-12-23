namespace OpenSandbox2D.Combat;

/// <summary>Outcome of resolving one bullet impact against a target's health, armor and anatomy. Pure C#.</summary>
public readonly record struct DamageResult(
    int Damage,
    HitZone Zone,
    bool Critical,
    byte WoundSeverity,
    DismemberedParts NewlySevered,
    bool HeadPopped,
    float BleedRate,
    float BleedDuration,
    bool LimbBurst = false);

/// <summary>
/// Pure damage, falloff, armor penetration, bleeding, and dismemberment rules.
/// No MonoGame dependencies; deterministic for unit testing.
/// </summary>
public static class DamageModel
{
    public const float NpcHeadMultiplier = 2.2f;
    public const float PlayerHeadMultiplier = 1.35f;
    public const float LimbMultiplier = 0.75f;

    public static float ZoneMultiplier(HitZone zone, bool isPlayerTarget) => zone switch
    {
        HitZone.Head => isPlayerTarget ? PlayerHeadMultiplier : NpcHeadMultiplier,
        HitZone.LeftArm or HitZone.RightArm or HitZone.LeftLeg or HitZone.RightLeg => LimbMultiplier,
        _ => 1f
    };

    /// <summary>Distance falloff multiplier in [MinDamageScale, 1].</summary>
    public static float RangeFalloff(float traveled, Weapon? weapon)
    {
        if (weapon is null || weapon.FalloffStart <= 0f || weapon.MinDamageScale >= 0.999f)
            return 1f;
        if (traveled <= weapon.FalloffStart)
            return 1f;
        var span = MathF.Max(1f, weapon.Range - weapon.FalloffStart);
        var t = Math.Clamp((traveled - weapon.FalloffStart) / span, 0f, 1f);
        return 1f + (weapon.MinDamageScale - 1f) * t;
    }

    /// <summary>Torso body-armor mitigation, reduced by weapon armor penetration.</summary>
    public static float ArmorFactor(HitZone zone, float targetArmor, float armorPenetration)
    {
        if (zone != HitZone.Torso || targetArmor <= 0f)
            return 1f;
        var effectiveArmor = Math.Clamp(targetArmor, 0f, 0.75f) * (1f - Math.Clamp(armorPenetration, 0f, 1f));
        return Math.Clamp(1f - effectiveArmor, 0.25f, 1f);
    }

    public static int ComputeDamage(
        int baseDamage,
        HitZone zone,
        float traveled,
        Weapon? weapon,
        float targetArmor,
        bool isPlayerTarget)
    {
        if (baseDamage <= 0)
            return 0;

        var raw = baseDamage
                  * ZoneMultiplier(zone, isPlayerTarget)
                  * RangeFalloff(traveled, weapon)
                  * ArmorFactor(zone, targetArmor, weapon?.ArmorPenetration ?? 0f);
        return Math.Max(1, (int)MathF.Round(raw));
    }

    /// <summary>
    /// Full resolution of one hit: final damage, wound severity, bleeding, and whether a limb/head is severed.
    /// Protected Story cast NPCs (<paramref name="canKill"/> == false) never dismember; the player does.
    /// </summary>
    public static DamageResult Evaluate(
        int baseDamage,
        HitZone zone,
        float traveled,
        Weapon? weapon,
        int targetCurrentHp,
        int targetMaxHp,
        float targetArmor,
        BodyDamageState body,
        bool isPlayerTarget,
        bool canKill,
        bool postMortem,
        Random rng)
    {
        var damage = ComputeDamage(baseDamage, zone, traveled, weapon, targetArmor, isPlayerTarget);
        return Wound(damage, zone, traveled, weapon, targetCurrentHp, targetMaxHp, body, isPlayerTarget, canKill, postMortem, rng);
    }

    /// <summary>
    /// The wound a hit of <paramref name="damage"/> (already resolved) leaves: severity, bleeding, and whether a
    /// limb or the head comes off. Used where the damage was decided elsewhere (a LAN hit the host confirmed).
    /// A severed limb's shock bonus is added to the returned damage; callers that don't own health ignore it.
    /// </summary>
    public static DamageResult Wound(
        int damage,
        HitZone zone,
        float traveled,
        Weapon? weapon,
        int targetCurrentHp,
        int targetMaxHp,
        BodyDamageState body,
        bool isPlayerTarget,
        bool canKill,
        bool postMortem,
        Random rng)
    {
        var gorePower = weapon?.GorePower ?? 1f;
        var falloff = RangeFalloff(traveled, weapon);
        var effectiveGore = gorePower * (0.45f + 0.55f * falloff);
        var critical = zone == HitZone.Head && !isPlayerTarget;

        // Visible wound severity (1 = bullet hole, 2 = deep tear, 3 = heavy gore/cavity).
        byte severity = (damage >= 42 || effectiveGore >= 1.75f) ? (byte)3
            : (damage >= 20 || effectiveGore >= 1.05f || critical) ? (byte)2
            : (byte)1;

        var lethal = !postMortem && canKill && targetCurrentHp > 0 && damage >= targetCurrentHp;
        var projectedZoneDmg = body.ZoneDamage(zone) + damage;

        var newlySevered = DismemberedParts.None;
        var headPopped = false;
        var limbBurst = false;

        // Dismemberment: the player loses limbs like anyone else; protected Story cast NPCs never do.
        if (canKill)
        {
            switch (zone)
            {
                case HitZone.Head when !body.IsDecapitated:
                {
                    var headThreshold = Math.Max(22, (int)(targetMaxHp * 0.55f));
                    var strongHeadKill = lethal && (effectiveGore >= 0.9f || damage >= targetCurrentHp + 10 || projectedZoneDmg >= headThreshold);
                    var postMortemHead = postMortem && (projectedZoneDmg >= headThreshold || effectiveGore >= 1.35f);
                    if (strongHeadKill || postMortemHead)
                    {
                        newlySevered = DismemberedParts.Head;
                        // Heavy calibers & close-range shotgun blasts obliterate the head into gore chunks;
                        // pistols/rifles/medium shots launch the severed head cleanly spinning through the air!
                        headPopped = effectiveGore >= 1.75f && (damage >= 55 || weapon is { PelletCount: > 1 } || postMortem);
                        severity = 3;
                    }

                    break;
                }

                case HitZone.LeftArm:
                case HitZone.RightArm:
                case HitZone.LeftLeg:
                case HitZone.RightLeg:
                {
                    var part = BodyDamageState.PartForZone(zone);
                    if ((body.Severed & part) == 0)
                    {
                        // Limb severance threshold scales down with weapon gore power:
                        // shotguns/snipers/revolvers tear limbs off in one direct blast; pistols/rifles in 2-3 hits or lethal limb shot.
                        var baseThresh = Math.Max(18f, targetMaxHp * 0.34f);
                        var threshold = Math.Max(14, (int)MathF.Round(baseThresh / MathF.Max(0.55f, effectiveGore)));
                        if (projectedZoneDmg >= threshold || (lethal && effectiveGore >= 1.1f) || (postMortem && projectedZoneDmg >= threshold * 0.75f))
                        {
                            newlySevered = part;
                            severity = 3;
                            // a heavy round or a close shotgun blast doesn't take the limb off whole: it bursts it
                            limbBurst = effectiveGore >= 1.75f && (damage >= 45 || weapon is { PelletCount: > 1 } || postMortem);
                            // Tearing off a leg or arm deals shock bonus damage on living targets.
                            if (!postMortem && !lethal)
                                damage += Math.Max(6, (int)(targetMaxHp * 0.14f));
                        }
                    }

                    break;
                }

                case HitZone.Torso when !body.IsTorsoShredded:
                {
                    var torsoThreshold = Math.Max(45, (int)(targetMaxHp * 0.85f));
                    if ((lethal || postMortem) && (effectiveGore >= 1.65f || projectedZoneDmg >= torsoThreshold * 1.15f))
                    {
                        newlySevered = DismemberedParts.TorsoShredded;
                        severity = 3;
                    }

                    break;
                }
            }
        }

        // Bleeding: only applies on realistic HP pools (>= 20 HP) so tiny synthetic unit tests remain crisp.
        var bleedRate = 0f;
        var bleedDuration = 0f;
        if (!postMortem && targetMaxHp >= 20 && damage >= 8)
        {
            if (newlySevered is DismemberedParts.LeftArm or DismemberedParts.RightArm or DismemberedParts.LeftLeg or DismemberedParts.RightLeg)
            {
                // Arterial bleed from a severed limb!
                bleedRate = isPlayerTarget ? 4.5f : 11f;
                bleedDuration = 12f;
            }
            else
            {
                var chance = (weapon?.BleedChance ?? 0.25f) * (critical ? 1.5f : 1f);
                if (isPlayerTarget)
                    chance *= 0.65f;
                if (rng.NextDouble() < chance)
                {
                    bleedRate = (weapon?.BleedRate ?? 3.5f) * (isPlayerTarget ? 0.55f : 1f);
                    bleedDuration = isPlayerTarget ? 7f : 9f;
                }
            }
        }

        return new DamageResult(
            damage,
            zone,
            critical,
            severity,
            newlySevered,
            headPopped,
            bleedRate,
            bleedDuration,
            limbBurst);
    }
}
