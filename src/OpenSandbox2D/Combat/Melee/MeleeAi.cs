namespace OpenSandbox2D.Combat.Melee;

/// <summary>Fighting style for an unarmed NPC or militia officer in melee.</summary>
public enum MeleeAiRole : byte
{
    /// <summary>Bar fighter or civilian who fights back with punches, kicks and occasional grabs.</summary>
    Brawler = 0,
    /// <summary>Sparring partner: uses the full moveset (combos, guard, dodge, clinches) at readable tempo.</summary>
    Sparring = 1,
    /// <summary>Militia officer subduing an unarmed suspect: favors grabs, takedowns and measured strikes.</summary>
    PoliceSubdue = 2,
    /// <summary>Passive sparring dummy: guards periodically and recovers, rarely swings back.</summary>
    Passive = 3
}

/// <summary>Per-NPC melee AI memory (cooldowns, guard window, struggle cadence). Pure C#.</summary>
public sealed class MeleeAiBrain
{
    public float ActionCooldown { get; set; }
    public float GuardTimer { get; set; }
    public float StruggleCooldown { get; set; }
    public float ClinchActionTimer { get; set; }
    public int StrafeSign { get; set; } = 1;
    public float StrafeTimer { get; set; }
}

/// <summary>
/// Produces a <see cref="MeleeInput"/> for an NPC fighter given its actor, target and role.
/// Pure C#: unit tested and deterministic with a supplied <see cref="Random"/>.
/// </summary>
public static class MeleeAi
{
    public static MeleeInput Decide(
        MeleeActor self,
        MeleeActor target,
        MeleeAiBrain brain,
        MeleeAiRole role,
        MeleeConfig config,
        float dt,
        Random rng)
    {
        brain.ActionCooldown = MathF.Max(0f, brain.ActionCooldown - dt);
        brain.GuardTimer = MathF.Max(0f, brain.GuardTimer - dt);
        brain.StruggleCooldown = MathF.Max(0f, brain.StruggleCooldown - dt);
        brain.ClinchActionTimer = MathF.Max(0f, brain.ClinchActionTimer - dt);
        brain.StrafeTimer -= dt;
        if (brain.StrafeTimer <= 0f)
        {
            brain.StrafeTimer = 0.8f + (float)rng.NextDouble() * 1.1f;
            brain.StrafeSign = rng.Next(2) == 0 ? 1 : -1;
        }

        var sf = self.Fighter;
        var tf = target.Fighter;
        var dx = target.X - self.X;
        var dy = target.Y - self.Y;
        var dist = MathF.Sqrt(dx * dx + dy * dy);
        var (nx, ny) = dist > 0.001f ? (dx / dist, dy / dist) : (self.FaceX, self.FaceY);

        // 1. Held in a clinch: struggle to break free
        if (sf.State == FighterState.Held)
        {
            if (role == MeleeAiRole.Passive)
                return new MeleeInput(AimX: nx, AimY: ny, TargetId: target.Id);

            if (brain.StruggleCooldown <= 0f)
            {
                brain.StruggleCooldown = role == MeleeAiRole.PoliceSubdue ? 0.24f : 0.34f;
                return new MeleeInput(Attack: true, AimX: nx, AimY: ny, TargetId: target.Id);
            }

            return new MeleeInput(AimX: nx, AimY: ny, TargetId: target.Id);
        }

        // 2. Holding target in a clinch: knee once or twice, then takedown / throw / suplex
        if (sf.State == FighterState.Clinch)
        {
            if (brain.ClinchActionTimer > 0f)
                return new MeleeInput(AimX: nx, AimY: ny, TargetId: target.Id);

            if (role == MeleeAiRole.PoliceSubdue)
            {
                // Police prefer immediate takedown to subdue cleanly
                brain.ClinchActionTimer = 0.45f;
                return new MeleeInput(Grab: true, MoveX: nx, MoveY: ny, AimX: nx, AimY: ny, TargetId: target.Id);
            }

            var roll = rng.NextDouble();
            brain.ClinchActionTimer = 0.38f;
            if (sf.ClinchTime < 1.2f && roll < 0.55)
                return new MeleeInput(Attack: true, AimX: nx, AimY: ny, TargetId: target.Id); // Knee
            if (roll < 0.78)
                return new MeleeInput(Grab: true, MoveX: 0f, MoveY: 0f, AimX: nx, AimY: ny, TargetId: target.Id); // Suplex
            return new MeleeInput(Grab: true, MoveX: -nx, MoveY: -ny, AimX: nx, AimY: ny, TargetId: target.Id); // Throw
        }

        // 3. Passive dummy: occasionally raises guard so the player can practice guard-breaks / grabs
        if (role == MeleeAiRole.Passive)
        {
            if (tf.State == FighterState.Windup && dist <= 24f && brain.GuardTimer <= 0f && rng.NextDouble() < 0.45)
                brain.GuardTimer = 0.65f;
            return new MeleeInput(Guard: brain.GuardTimer > 0f, AimX: nx, AimY: ny, TargetId: target.Id);
        }

        // 4. Reactive defense when target winds up a strike in range
        if (tf.State == FighterState.Windup && MeleeMoves.IsStrike(tf.Move) && dist <= 24f &&
            sf.State is FighterState.Idle or FighterState.Guard)
        {
            if (brain.GuardTimer <= 0f && brain.ActionCooldown <= 0.15f)
            {
                var defChance = role switch
                {
                    MeleeAiRole.Sparring => 0.48,
                    MeleeAiRole.PoliceSubdue => 0.42,
                    _ => 0.28
                };
                if (rng.NextDouble() < defChance)
                {
                    if (sf.DodgeCooldown <= 0f && rng.NextDouble() < 0.3)
                    {
                        // Side/back dodge step
                        var px = -ny * brain.StrafeSign;
                        var py = nx * brain.StrafeSign;
                        brain.ActionCooldown = 0.32f;
                        return new MeleeInput(Guard: true, MoveX: px - nx * 0.5f, MoveY: py - ny * 0.5f,
                            AimX: nx, AimY: ny, TargetId: target.Id);
                    }

                    brain.GuardTimer = 0.48f;
                }
            }
        }

        if (brain.GuardTimer > 0f)
            return new MeleeInput(Guard: true, AimX: nx, AimY: ny, TargetId: target.Id);

        // 5. Don't pile onto an already-unconscious body (police stop and arrest; brawlers back off)
        if (target.Mind.IsUnconscious)
            return new MeleeInput(AimX: nx, AimY: ny, TargetId: target.Id);

        // 6. Target knocked down (still conscious): aggressive fighters may ground-pound once
        if (tf.State == FighterState.Down && dist <= config.Move(MeleeMove.GroundPound).Reach)
        {
            if (role != MeleeAiRole.PoliceSubdue && brain.ActionCooldown <= 0f && rng.NextDouble() < 0.45)
            {
                brain.ActionCooldown = 0.7f;
                return new MeleeInput(Attack: true, AimX: nx, AimY: ny, TargetId: target.Id);
            }

            return new MeleeInput(AimX: nx, AimY: ny, TargetId: target.Id);
        }

        // 7. Offense in striking / grappling range
        var strikeReach = config.Move(MeleeMove.Jab).Reach;
        var kickReach = config.Move(MeleeMove.Kick).Reach;
        if (dist <= kickReach + 4f && brain.ActionCooldown <= 0f)
        {
            // Target guarding -> grab or shove!
            if (tf.State == FighterState.Guard && dist <= strikeReach + 2f)
            {
                brain.ActionCooldown = 0.55f;
                if (rng.NextDouble() < 0.65)
                    return new MeleeInput(Grab: true, AimX: nx, AimY: ny, TargetId: target.Id);
                return new MeleeInput(Attack: true, MoveX: -nx, MoveY: -ny, AimX: nx, AimY: ny, TargetId: target.Id); // Shove
            }

            if (role == MeleeAiRole.PoliceSubdue)
            {
                // Police favor grabs/takedowns and tackles alongside strikes to knock out resisting suspects
                if (dist <= strikeReach + 1f && rng.NextDouble() < 0.42)
                {
                    brain.ActionCooldown = 0.48f;
                    brain.ClinchActionTimer = 0.25f;
                    return new MeleeInput(Grab: true, AimX: nx, AimY: ny, TargetId: target.Id);
                }

                if (dist > strikeReach && dist <= config.TackleRange && rng.NextDouble() < 0.45)
                {
                    brain.ActionCooldown = 0.72f;
                    return new MeleeInput(Grab: true, MoveX: nx, MoveY: ny, AimX: nx, AimY: ny, Sprint: true, TargetId: target.Id);
                }
            }

            if (dist <= strikeReach)
            {
                var roll = rng.NextDouble();
                if (roll < 0.22 && role != MeleeAiRole.Brawler)
                {
                    brain.ActionCooldown = 0.6f;
                    brain.ClinchActionTimer = 0.3f;
                    return new MeleeInput(Grab: true, AimX: nx, AimY: ny, TargetId: target.Id);
                }

                // Combo rhythm: quick follow-up for cross/hook, pause after finisher
                brain.ActionCooldown = sf.ComboStep >= 2
                    ? 0.58f + (float)rng.NextDouble() * 0.25f
                    : 0.14f + (float)rng.NextDouble() * 0.12f;
                return new MeleeInput(Attack: true, AimX: nx, AimY: ny, TargetId: target.Id);
            }

            if (dist <= kickReach + 4f && sf.ComboStep == 0 && rng.NextDouble() < 0.5)
            {
                brain.ActionCooldown = 0.62f;
                return new MeleeInput(Attack: true, MoveX: nx, MoveY: ny, AimX: nx, AimY: ny, TargetId: target.Id); // Kick
            }
        }

        // 8. Close distance or circle slightly while waiting for cooldown
        var strafeX = -ny * brain.StrafeSign * 0.4f;
        var strafeY = nx * brain.StrafeSign * 0.4f;
        var approach = dist > strikeReach * 0.9f ? 1f : -0.15f;
        return new MeleeInput(
            MoveX: nx * approach + strafeX,
            MoveY: ny * approach + strafeY,
            AimX: nx,
            AimY: ny,
            Sprint: dist > 48f,
            TargetId: target.Id);
    }
}
