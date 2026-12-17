using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Expert labelling for imitation learning (behavioural cloning and DAgger). A brain used as an expert runs
/// its scripted <see cref="StepOne"/> logic in a side-effect-free probe mode on a shadow copy of another bot's
/// body, then projects what it decided onto the neural action space.
/// </summary>
public sealed partial class ArenaBotBrain
{
    /// <summary>What the scripted brain decided during one probe tick.</summary>
    private sealed class ExpertIntent
    {
        public float Vx, Vy;
        public bool UsedPathing;
        public bool WantsFire;
        public bool Swap;
        public bool Streak;

        public void Clear()
        {
            Vx = Vy = 0f;
            UsedPathing = WantsFire = Swap = Streak = false;
        }
    }

    /// <summary>Non-null only while a probe tick runs; <see cref="StepOne"/> records instead of acting.</summary>
    private ExpertIntent? _probe;
    private readonly ExpertIntent _probeIntent = new();
    private readonly Dictionary<string, Npc> _shadowNpcs = new(StringComparer.OrdinalIgnoreCase);
    private NeuralSense _predictSense;

    private static readonly int[] AimTieOrder =
    {
        ArenaNeuralPolicy.AimLockTarget,
        ArenaNeuralPolicy.AimLookLkpOrMove,
        ArenaNeuralPolicy.AimHold,
        ArenaNeuralPolicy.AimTurnLeftSlow,
        ArenaNeuralPolicy.AimTurnRightSlow,
        ArenaNeuralPolicy.AimTurnLeftFast,
        ArenaNeuralPolicy.AimTurnRightFast
    };

    /// <summary>
    /// DAgger expert query. Treats this brain as a scripted bot of <paramref name="expertDifficulty"/> standing in
    /// the body of <paramref name="npc"/> (which <paramref name="learnerBrain"/> controls) and returns the action it
    /// would take this decision tick, projected onto the neural action space.
    /// <para>Call it right after <c>learnerBrain.BuildCurrentObs</c> for the same bot, so the label describes the
    /// same instant as the observation. The probe changes nothing in the match: it moves a shadow body, keeps its
    /// own tactical memory (cover plans, reaction timers, search state) across calls, copies the learner's physical
    /// state (aim, magazine, reload, fire cooldown) every call, and records firing, swaps, killstreaks and movement
    /// instead of performing them.</para>
    /// </summary>
    public bool TryLabelExpertAction(
        float decisionDt,
        TileMap map,
        ArenaMatchState match,
        ArenaBotCatalog botCatalog,
        IReadOnlyDictionary<string, Weapon> weapons,
        Npc npc,
        ArenaCombatant bot,
        IReadOnlyList<Npc> botNpcs,
        ArenaBotBrain learnerBrain,
        BotDifficulty expertDifficulty,
        out ArenaNeuralAction action)
    {
        action = new ArenaNeuralAction(ArenaNeuralPolicy.MoveNavPursuit, ArenaNeuralPolicy.AimLookLkpOrMove, ArenaNeuralPolicy.CombatHoldFire);
        var mem = GetOrCreateMemory(npc.Id);
        if (match.Phase != ArenaMatchPhase.Playing || !bot.Alive || npc.IsDead)
        {
            mem.Initialized = false;
            return false;
        }
        if (!string.Equals(learnerBrain._predictBotId, npc.Id, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Call BuildCurrentObs on the learner brain for this bot before labelling it.");

        EnsureNav(map);
        var learnerMem = learnerBrain._predictMem;
        var learnerSense = learnerBrain._predictSense;
        float cx = npc.X + Npc.BodyWidth * 0.5f;
        float cy = npc.Y + Npc.BodyHeight;
        string weaponId = match.ActiveWeaponIdFor(bot);
        weapons.TryGetValue(weaponId, out var weapon);

        var shadow = GetShadowNpc(npc, bot, map);
        shadow.X = npc.X;
        shadow.Y = npc.Y;
        shadow.VelX = npc.VelX;
        shadow.VelY = npc.VelY;
        shadow.Facing = npc.Facing;

        if (NeedsLifeReset(mem, cx, cy))
        {
            shadow.Path.Clear();
            shadow.PathIndex = 0;
            ResetScriptedMemoryForLife(mem, shadow, bot, cx, cy, weaponId, weapon);
        }

        // The body's physical state belongs to the learner.
        mem.AimAngle = learnerMem.AimAngle;
        mem.MagShotsLeft = learnerMem.MagShotsLeft;
        mem.ReloadTimer = learnerMem.ReloadTimer;
        mem.FireCooldown = learnerMem.FireCooldown;
        mem.LastWeaponId = learnerMem.LastWeaponId;
        mem.StashWeaponId = learnerMem.StashWeaponId;
        mem.StashMag = learnerMem.StashMag;

        // If the learner left the expert's planned route, the expert re-plans from where the body is now.
        if (shadow.PathIndex < shadow.Path.Count)
        {
            var (ptx, pty) = shadow.Path[shadow.PathIndex];
            float wx = (ptx + 0.5f) * map.TileSize;
            float wy = (pty + 0.5f) * map.TileSize;
            if (!_nav!.HasClearWalkSegment(cx, cy - Npc.BodyHeight * 0.5f, wx, wy - Npc.BodyHeight * 0.5f))
            {
                shadow.Path.Clear();
                shadow.PathIndex = 0;
                mem.RepathTimer = 0f;
            }
        }

        float aimBefore = mem.AimAngle;
        var intent = _probeIntent;
        intent.Clear();
        _probe = intent;
        try
        {
            StepOne(decisionDt, map, match, botCatalog.Profile(expertDifficulty), weapons, shadow, bot, mem, botNpcs, combat: null);
        }
        finally
        {
            _probe = null;
        }

        // --- Move: macro actions where the expert was executing a plan, else its steering direction ---
        bool isMelee = weapon is { IsMelee: true };
        float v2 = intent.Vx * intent.Vx + intent.Vy * intent.Vy;
        int move;
        if (!isMelee && mem.Phase is CombatTacticPhase.MovingToCover or CombatTacticPhase.InCover)
            move = ArenaNeuralPolicy.MoveNavCover;
        else if (intent.UsedPathing && v2 > 1e-4f)
            move = ArenaNeuralPolicy.MoveNavPursuit;
        else
            move = ArenaNeuralObs.QuantizeMoveDir(intent.Vx, intent.Vy);

        // --- Aim: the learner aim action whose outcome lands closest to where the expert ended up aiming ---
        float mvx = 0f, mvy = 0f;
        if (move < 8)
        {
            (mvx, mvy) = ArenaNeuralObs.MoveActionVector(move);
        }
        else if (move != ArenaNeuralPolicy.MoveStop && v2 > 1e-4f)
        {
            float vl = MathF.Sqrt(v2);
            mvx = intent.Vx / vl;
            mvy = intent.Vy / vl;
        }

        float learnerTurn = TurnSpeedFor(learnerBrain.ProfileFor(npc.Id, match, botCatalog).Difficulty);
        bool learnerSeesTarget = learnerSense.Target is not null && learnerSense.HasLos;
        float expertAim = mem.AimAngle;
        int aim = ArenaNeuralPolicy.AimHold;
        float bestErr = float.MaxValue;
        foreach (int a in AimTieOrder)
        {
            float outcome = NeuralAimOutcome(
                a, aimBefore,
                learnerSeesTarget, learnerSense.Target?.X ?? 0f, learnerSense.Target?.Y ?? 0f,
                learnerMem.LastSeenTimer, learnerMem.LastSeenX, learnerMem.LastSeenY,
                mvx, mvy, cx, cy, learnerSense.UsesCone, learnerTurn, decisionDt);
            float err = MathF.Abs(ArenaFlashlight.WrapAngle(outcome - expertAim));
            if (err < bestErr - 1e-4f)
            {
                bestErr = err;
                aim = a;
            }
        }

        // --- Combat: one action per tick, most consequential first ---
        int combatAct = ArenaNeuralPolicy.CombatHoldFire;
        if (intent.Streak)
            combatAct = ArenaNeuralPolicy.CombatKillstreak;
        else if (intent.Swap)
            combatAct = ArenaNeuralPolicy.CombatSwap;
        else if (intent.WantsFire)
            combatAct = ArenaNeuralPolicy.CombatFire;

        action = new ArenaNeuralAction(move, aim, combatAct);
        return true;
    }

    private Npc GetShadowNpc(Npc real, ArenaCombatant bot, TileMap map)
    {
        if (!_shadowNpcs.TryGetValue(real.Id, out var shadow))
        {
            int tx = Math.Clamp((int)((real.X + Npc.BodyWidth * 0.5f) / map.TileSize), 0, map.Width - 1);
            int ty = Math.Clamp((int)((real.Y + Npc.BodyHeight) / map.TileSize), 0, map.Height - 1);
            shadow = new Npc(real.Id, real.Id, real.Id, map.Id, tx, ty, map.TileSize,
                dialogueId: "", colorKey: "sky", panic: PanicKind.Fight, isBackground: false,
                maxHealth: bot.MaxHealth, spriteId: real.Id)
            {
                IsDynamic = true,
                ArenaTeam = real.ArenaTeam
            };
            _shadowNpcs[real.Id] = shadow;
        }
        return shadow;
    }
}
