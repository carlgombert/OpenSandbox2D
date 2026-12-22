using OpenSandbox2D.Combat.Melee;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Computed 3/4 visual pose for one body in melee: sheet column, facing, torso offset/lean, height,
/// lying rotation, and readable limb/telegraph/clinch/KO cues. Pure C# (no MonoGame types).
/// </summary>
public readonly record struct MeleeBodyPose(
    bool Active,
    Facing Facing,
    int? Column,
    float OffsetX,
    float OffsetY,
    float Z,
    float Rotation,
    bool Lying,
    bool ShowGuard,
    bool ShowTelegraph,
    bool ShowClinchArms,
    bool RearHold,
    MeleeMove ActiveLimbMove,
    float LimbProgress,
    float DirX,
    float DirY,
    float DazeFraction,
    float EscapeFraction,
    bool ShowKoStars,
    bool ShowGroggy,
    bool IsHeld)
{
    public static MeleeBodyPose None(Facing facing) => new(
        Active: false,
        Facing: facing,
        Column: null,
        OffsetX: 0f,
        OffsetY: 0f,
        Z: 0f,
        Rotation: 0f,
        Lying: false,
        ShowGuard: false,
        ShowTelegraph: false,
        ShowClinchArms: false,
        RearHold: false,
        ActiveLimbMove: MeleeMove.None,
        LimbProgress: 0f,
        DirX: 0f,
        DirY: 1f,
        DazeFraction: 0f,
        EscapeFraction: 0f,
        ShowKoStars: false,
        ShowGroggy: false,
        IsHeld: false);
}

/// <summary>Maps a fighter's melee state + consciousness to a clear 3/4 pose. Pure C#.</summary>
public static class MeleePose
{
    /// <summary>Reconstructs a 3/4 pose from a LAN <see cref="Net.NetMeleeState"/> snapshot. Pure C#.</summary>
    public static MeleeBodyPose FromNet(in OpenSandbox2D.Net.NetMeleeState net, Facing baseFacing, float clock)
    {
        var state = Enum.IsDefined(typeof(FighterState), net.FighterState) ? (FighterState)net.FighterState : FighterState.Idle;
        var move = Enum.IsDefined(typeof(MeleeMove), net.Move) ? (MeleeMove)net.Move : MeleeMove.None;
        var dazeFrac = net.DazeFraction;
        var groggy = net.IsGroggy;
        var unconscious = net.IsUnconscious;

        if (state == FighterState.Idle && !groggy && !unconscious && dazeFrac <= 0.01f)
            return MeleeBodyPose.None(baseFacing);

        var dirX = net.UnitDirX;
        var dirY = net.UnitDirY;
        if (dirX * dirX + dirY * dirY < 0.01f)
        {
            dirX = 0f;
            dirY = 1f;
        }

        var f = new MeleeFighter
        {
            State = unconscious && state != FighterState.Airborne ? FighterState.Unconscious : state,
            Move = move,
            DirX = dirX,
            DirY = dirY,
            Length = 1f,
            Timer = Math.Clamp(1f - net.Progress, 0f, 1f),
            Z = net.Z,
            Angle = net.Angle,
            LieDir = net.LieDir,
            RearHold = net.RearHold,
            Escape = net.EscapeFraction,
            HoldingId = state == FighterState.Clinch ? "__net" : null
        };
        var mind = new Consciousness();
        mind.Set(dazeFrac * 100f, unconscious ? 5f : 0f, groggy ? 3f : 0f);
        return Compute(f, mind, new DazeRules { Max = 100f }, baseFacing, clock);
    }

    public static MeleeBodyPose Compute(
        MeleeFighter f,
        Consciousness mind,
        DazeRules dazeRules,
        Facing baseFacing,
        float clock)
    {
        var dazeFrac = mind.DazeFraction(dazeRules);
        var groggy = mind.IsGroggy;
        var state = f.State;

        if (state == FighterState.Idle && !f.IsGettingUp && !groggy && dazeFrac <= 0.01f)
            return MeleeBodyPose.None(baseFacing);

        var dirX = f.DirX;
        var dirY = f.DirY;
        var facing = state is FighterState.Windup or FighterState.Active or FighterState.Recovery
            or FighterState.Guard or FighterState.Clinch
            ? WalkAnim.FromDelta(dirX, dirY, baseFacing)
            : baseFacing;

        var p = f.Progress;
        var ox = 0f;
        var oy = 0f;
        var z = f.Z;
        var rot = 0f;
        int? col = null;
        var lying = false;
        var showGuard = false;
        var showTelegraph = false;
        var showClinchArms = false;
        var limbMove = MeleeMove.None;
        var limbProg = 0f;

        // Horizontal sign for torso lean in 3/4 view (even when facing N/S, give subtle shoulder lean)
        var leanSign = MathF.Abs(dirX) > 0.15f ? MathF.Sign(dirX) : (f.ComboStep == 1 ? -1f : 1f);

        switch (state)
        {
            case FighterState.Windup:
            {
                var ease = MathF.Sin(p * MathF.PI * 0.5f);
                var heavy = IsHeavyMove(f.Move);
                var coil = heavy ? 2.8f : 1.7f;
                ox = -dirX * coil * ease;
                oy = -dirY * coil * 0.7f * ease;
                rot = -leanSign * (heavy ? 0.16f : 0.09f) * ease;
                col = f.Move is MeleeMove.Kick or MeleeMove.Tackle or MeleeMove.Suplex or MeleeMove.Takedown
                    ? BodyFrames.Breathe
                    : BodyFrames.Plant;
                showTelegraph = heavy && p >= 0.35f;
                if (f.HoldingId is not null)
                    showClinchArms = true;
                break;
            }

            case FighterState.Active:
            {
                var snap = 1f - (1f - p) * (1f - p);
                var ext = f.Move switch
                {
                    MeleeMove.Hook => 3.5f,
                    MeleeMove.Kick => 3.2f,
                    MeleeMove.Tackle => 4.2f,
                    MeleeMove.Shove => 3.0f,
                    MeleeMove.Suplex => 2.5f,
                    _ => 2.6f
                };
                ox = dirX * ext * (0.6f + 0.4f * snap);
                oy = dirY * ext * 0.7f * (0.6f + 0.4f * snap);
                rot = leanSign * (f.Move is MeleeMove.Hook or MeleeMove.Kick or MeleeMove.Tackle ? 0.22f : 0.13f);
                if (f.Move is MeleeMove.Kick or MeleeMove.Knee)
                    z = 1.5f * MathF.Sin(p * MathF.PI);
                if (f.Move == MeleeMove.Suplex)
                    rot = -leanSign * 0.32f; // arch back dramatically during suplex throw!

                col = f.Move switch
                {
                    MeleeMove.Kick or MeleeMove.Knee or MeleeMove.Tackle => BodyFrames.Run + 1,
                    MeleeMove.GroundPound => BodyFrames.Kneel,
                    _ => BodyFrames.Reach
                };
                limbMove = f.Move;
                limbProg = p;
                if (f.HoldingId is not null && f.Move == MeleeMove.Knee)
                    showClinchArms = true;
                break;
            }

            case FighterState.Recovery:
            {
                var fade = 1f - p;
                ox = dirX * 1.6f * fade;
                oy = dirY * 1.1f * fade;
                rot = leanSign * (f.Move == MeleeMove.Suplex ? -0.18f : 0.10f) * fade;
                col = f.Move == MeleeMove.GroundPound && p < 0.5f ? BodyFrames.Kneel : BodyFrames.Plant;
                if (f.HoldingId is not null)
                    showClinchArms = true;
                break;
            }

            case FighterState.Guard:
                col = BodyFrames.Breathe;
                oy = 0.6f;
                showGuard = true;
                break;

            case FighterState.Dodge:
                col = BodyFrames.Run;
                rot = leanSign * 0.20f;
                z = 1.8f * MathF.Sin(p * MathF.PI);
                break;

            case FighterState.Stagger:
            {
                var shake = MathF.Sin(clock * 46f) * (1f - p) * 1.2f;
                ox = -dirX * 2.2f * (1f - p) + shake;
                oy = -dirY * 1.4f * (1f - p);
                rot = -leanSign * 0.22f * (1f - p);
                col = BodyFrames.Flinch;
                break;
            }

            case FighterState.Clinch:
                col = BodyFrames.Reach;
                ox = dirX * 1.0f;
                oy = dirY * 0.7f;
                showClinchArms = true;
                break;

            case FighterState.Held:
            {
                var wiggle = f.Escape > 0.02f ? MathF.Sin(clock * 38f) * (0.6f + f.Escape * 1.1f) : 0f;
                ox = wiggle;
                col = BodyFrames.Flinch;
                rot = wiggle * 0.06f;
                break;
            }

            case FighterState.Airborne:
                col = BodyFrames.Flinch;
                rot = f.Angle;
                z = f.Z;
                break;

            case FighterState.Down:
                col = BodyFrames.Flinch;
                rot = f.LieDir * MathF.PI * 0.5f;
                lying = true;
                z = 0f;
                break;

            case FighterState.Unconscious:
                col = BodyFrames.Flinch;
                rot = f.LieDir * MathF.PI * 0.5f;
                lying = true;
                z = 0f;
                oy = MathF.Sin(clock * 2.4f) * 0.35f; // gentle breathing rise so KO reads as alive
                break;

            case FighterState.Idle:
                if (f.IsGettingUp)
                {
                    var frac = Math.Clamp(f.GetUpTimer / 0.5f, 0f, 1f);
                    col = frac > 0.35f ? BodyFrames.Kneel : BodyFrames.Breathe;
                    rot = f.LieDir * 0.4f * frac;
                    oy = 1.5f * frac;
                }
                else if (groggy)
                {
                    ox = MathF.Sin(clock * 4.2f) * 0.85f;
                    rot = MathF.Sin(clock * 4.2f) * 0.06f;
                }
                break;
        }

        return new MeleeBodyPose(
            Active: state != FighterState.Idle || f.IsGettingUp || groggy || dazeFrac > 0.01f,
            Facing: facing,
            Column: col,
            OffsetX: ox,
            OffsetY: oy,
            Z: z,
            Rotation: rot,
            Lying: lying,
            ShowGuard: showGuard,
            ShowTelegraph: showTelegraph,
            ShowClinchArms: showClinchArms,
            RearHold: f.RearHold,
            ActiveLimbMove: limbMove,
            LimbProgress: limbProg,
            DirX: dirX,
            DirY: dirY,
            DazeFraction: dazeFrac,
            EscapeFraction: state == FighterState.Held ? f.Escape : 0f,
            ShowKoStars: state == FighterState.Unconscious || mind.IsUnconscious,
            ShowGroggy: groggy,
            IsHeld: state == FighterState.Held);
    }

    private static bool IsHeavyMove(MeleeMove move) => move is
        MeleeMove.Hook or MeleeMove.Kick or MeleeMove.Tackle or
        MeleeMove.Throw or MeleeMove.Suplex or MeleeMove.Takedown or MeleeMove.GroundPound;
}
