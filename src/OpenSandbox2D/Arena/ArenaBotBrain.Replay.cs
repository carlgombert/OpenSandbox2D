using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Puts a neural bot "in the shoes" of a recorded fighter, usually a human player: the same sensing, enemy memory,
/// cover and wall features and legal-action mask a layout-2 policy would have had at that spot, and the policy
/// action that best reproduces what the fighter actually did. Used to turn arena recordings into imitation data.
/// </summary>
public sealed partial class ArenaBotBrain
{
    /// <summary>Policy actions that best reproduce one recorded decision, plus how far the aim label is off.</summary>
    public readonly record struct RecordedAction(int Move, int Aim, int Combat, float AimErrorRadians);

    private NeuralSense _replaySense;

    /// <summary>A recorded aim within this of the visible target (about 5 degrees) is labelled as locking on.</summary>
    private const float LockLabelTolerance = 0.09f;

    /// <summary>
    /// Advances the memory of the stand-in bot <paramref name="body"/> by <paramref name="dt"/> and writes the layout-2
    /// observation for <paramref name="fighter"/>. Call every recorded frame, in order; <paramref name="lifeStart"/>
    /// on the first frame of each life. The fighter's own gun state comes from the recording.
    /// </summary>
    public void ObserveRecorded(
        TileMap map, ArenaMatchState match, ArenaBotCatalog botCatalog, IReadOnlyDictionary<string, Weapon> weapons,
        Npc body, ArenaCombatant fighter, float dt, float aimAngle, int magShotsLeft, bool reloading, bool lifeStart,
        Span<float> dest)
    {
        EnsureNav(map);
        var mem = GetOrCreateMemory(body.Id);
        if (lifeStart)
            mem.Initialized = false;
        float cx = body.X + Npc.BodyWidth * 0.5f, cy = body.Y + Npc.BodyHeight;
        body.AimTargetX = cx + MathF.Cos(aimAngle) * 64f;
        body.AimTargetY = cy + MathF.Sin(aimAngle) * 64f;
        mem.AimAngle = aimAngle;

        var profile = botCatalog.Profile(BotDifficulty.Neural);
        _replaySense = SenseNeural(dt, map, match, profile, weapons, body, fighter, mem, layout: 2);

        mem.AimAngle = aimAngle;
        mem.MagShotsLeft = magShotsLeft;
        mem.ReloadTimer = reloading ? MathF.Max(mem.ReloadTimer, dt) : 0f;
        mem.FireCooldown = 0f;
        BuildNeuralObs(dest, map, match, weapons, body, fighter, mem, _replaySense, layout: 2);
    }

    /// <summary>
    /// The policy action closest to what the fighter did over the next <paramref name="dt"/> seconds, from the state
    /// of the last <see cref="ObserveRecorded"/>. Move: the 8-way direction held, or stop. Aim: whichever aim action's
    /// outcome lands nearest the fighter's next aim angle. Combat: killstreak, swap, reload, fire, else hold.
    /// </summary>
    public RecordedAction LabelRecorded(
        Npc body, int moveX, int moveY, float nextAimAngle, bool fire, bool reload, bool swapped, bool streak, float dt)
    {
        var mem = GetOrCreateMemory(body.Id);
        var s = _replaySense;

        int move = ArenaNeuralPolicy.MoveStop;
        float vx = 0f, vy = 0f;
        if (moveX != 0 || moveY != 0)
        {
            float a = MathF.Atan2(moveY, moveX);
            move = ((int)MathF.Round(a / (MathF.Tau / 8f)) % 8 + 8) % 8;
            (vx, vy) = ArenaNeuralObs.MoveActionVector(move);
        }

        float turnSpeed = TurnSpeedFor(BotDifficulty.Neural);
        bool visible = s.Target is not null && s.HasLos;
        int aim = ArenaNeuralPolicy.AimHold;
        float best = float.MaxValue;
        float lockErr = float.MaxValue;
        for (int k = 0; k < ArenaNeuralPolicy.AimActions; k++)
        {
            float outcome = k == ArenaNeuralPolicy.AimHold
                ? mem.AimAngle
                : NeuralAimOutcome(k, mem.AimAngle, visible, s.Target?.X ?? 0f, s.Target?.Y ?? 0f,
                    mem.LastSeenTimer, mem.LastSeenX, mem.LastSeenY, vx, vy, s.Cx, s.Cy, s.UsesCone, turnSpeed, dt);
            float err = MathF.Abs(ArenaFlashlight.WrapAngle(outcome - nextAimAngle));
            if (k == ArenaNeuralPolicy.AimLockTarget) lockErr = err;
            // Prefer holding still on near-ties, so small hand jitter is not read as a deliberate turn.
            if (k == ArenaNeuralPolicy.AimHold) err -= 0.01f;
            if (err < best)
            {
                best = err;
                aim = k;
            }
        }
        // Keeping the crosshair on a visible enemy is tracking it, even when holding would land as close:
        // a hand-held cursor sits within a few degrees of the target, the policy's lock sits exactly on it.
        if (visible && lockErr <= LockLabelTolerance)
        {
            aim = ArenaNeuralPolicy.AimLockTarget;
            best = lockErr;
        }

        int combat = streak ? ArenaNeuralPolicy.CombatKillstreak
            : swapped ? ArenaNeuralPolicy.CombatSwap
            : reload ? ArenaNeuralPolicy.CombatReload
            : fire ? ArenaNeuralPolicy.CombatFire
            : ArenaNeuralPolicy.CombatHoldFire;
        return new RecordedAction(move, aim, combat, MathF.Max(0f, best));
    }
}
