using OpenSandbox2D.Combat;

namespace OpenSandbox2D.NpcAi;

public readonly record struct GoalDecision(NpcGoalKind Goal, float Score, string Reason);

/// <summary>
/// Priority-banded utility arbiter with hysteresis/inertia so NPCs switch goals decisively
/// without flickering between actions. Pure C#.
/// </summary>
public static class GoalSelector
{
    private const float InertiaBonus = 12f;

    public static GoalDecision Select(
        NpcAgent agent,
        bool hasSchedule,
        bool atScheduledPlace,
        NpcActivity scheduledActivity)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;

        // --- Band 0: Hard Overrides ---
        if (npc.IsDead)
            return new GoalDecision(NpcGoalKind.Dead, 10000f, "dead");
        if (npc.IsUnconscious)
            return new GoalDecision(NpcGoalKind.Unconscious, 9500f, "unconscious");

        if (brain.BusyWithPlayerId is not null && brain.Alert != AlertState.Alerted)
            return new GoalDecision(NpcGoalKind.DialogueLock, 9000f, $"talking:p{brain.BusyWithPlayerId}");

        // --- Band 1: Threat & Safety ---
        if (brain.PoliceStandingDown && npc.IsDynamic)
            return new GoalDecision(NpcGoalKind.PoliceLeave, 620f, "police_stand_down");

        if (brain.Alert == AlertState.Alerted && (npc.Panic != PanicKind.Ignore || npc.FightingUnarmed))
        {
            if (brain.PoliceArrestOnly && npc.Panic == PanicKind.Fight)
                return new GoalDecision(NpcGoalKind.PoliceArrest, 710f, "police_arrest");
            if (npc.Panic == PanicKind.Fight || npc.FightingUnarmed)
                return new GoalDecision(NpcGoalKind.Combat, 700f, npc.FightingUnarmed ? "melee" : $"combat:{brain.CombatPhase}");
            if (brain.WitnessReportTimer > 0f)
                return new GoalDecision(NpcGoalKind.WitnessFlee, 695f, "witness_calling");
            if (brain.CombatPhase == CombatTacticPhase.Cowering)
                return new GoalDecision(NpcGoalKind.Cower, 680f, "cornered");
            return new GoalDecision(NpcGoalKind.Flee, 690f, brain.FleeingToDoor ? "flee_door" : "flee");
        }

        // Civilian witness actively calling the militia backs away / ducks indoors even if not yet Alerted
        if (brain.WitnessReportTimer > 0f && npc.Panic == PanicKind.Flee)
            return new GoalDecision(NpcGoalKind.WitnessFlee, 685f, "witness_calling");

        if (brain.Alert == AlertState.Searching && npc.Panic == PanicKind.Fight)
            return new GoalDecision(NpcGoalKind.SearchLkp, 560f, $"search:{brain.SearchTimer:0.0}s");

        if (npc.Panic == PanicKind.Ignore && brain.StoicFlinchTimer > 0f)
            return new GoalDecision(NpcGoalKind.StoicReact, 510f, "stoic_glance");

        // --- Band 2: Reactive Awareness ---
        if (brain.Alert == AlertState.Suspicious)
        {
            if (brain.AimExposureSeconds >= PerceptionSystem.AimTriggerSeconds)
                return new GoalDecision(NpcGoalKind.WarnAim, 340f, "aimed_at");
            if (brain.ReactingCorpseId is not null)
                return new GoalDecision(NpcGoalKind.ReactToCorpse, 310f, $"corpse:{brain.ReactingCorpseId}");
            if (brain.HasInvestigateTarget)
                return new GoalDecision(NpcGoalKind.Investigate, 280f, "investigate");
        }

        // --- Band 3: Daily Life & Social (utility scored with inertia) ---
        var best = new GoalDecision(NpcGoalKind.Idle, 10f, "default_idle");

        void Consider(NpcGoalKind kind, float score, string reason)
        {
            if (brain.ActiveGoal == kind)
                score += InertiaBonus;
            if (score > best.Score)
                best = new GoalDecision(kind, score, reason);
        }

        if (brain.SocialPartnerId is not null)
            Consider(NpcGoalKind.SocialChat, 88f, $"chat:{brain.SocialPartnerId}");

        if (hasSchedule)
        {
            if (!atScheduledPlace)
            {
                var commuteScore = scheduledActivity is NpcActivity.Work or NpcActivity.Sleep ? 82f : 72f;
                Consider(NpcGoalKind.Commute, commuteScore, $"commute:{npc.SchedulePlaceId}");
            }
            else
            {
                switch (scheduledActivity)
                {
                    case NpcActivity.Sleep:
                        Consider(NpcGoalKind.Sleep, 95f, "sleep");
                        break;
                    case NpcActivity.Work:
                        Consider(NpcGoalKind.Work, 85f, "work");
                        break;
                    case NpcActivity.Patrol:
                        Consider(NpcGoalKind.Patrol, 70f, "patrol");
                        break;
                    case NpcActivity.Observe:
                        Consider(NpcGoalKind.Observe, 68f, "observe");
                        break;
                    case NpcActivity.Socialize:
                        if (brain.ActivePoiId is not null)
                            Consider(NpcGoalKind.UsePoi, 72f, $"poi:{brain.ActivePoiId}");
                        Consider(NpcGoalKind.Wander, 55f, "social_wander");
                        break;
                    case NpcActivity.Wander:
                        if (brain.ActivePoiId is not null)
                            Consider(NpcGoalKind.UsePoi, 72f, $"poi:{brain.ActivePoiId}");
                        Consider(NpcGoalKind.Wander, 56f, "wander");
                        break;
                    default:
                        if (brain.ActivePoiId is not null)
                            Consider(NpcGoalKind.UsePoi, 66f, $"poi:{brain.ActivePoiId}");
                        Consider(NpcGoalKind.Idle, 50f, "idle");
                        break;
                }
            }
        }

        return best;
    }
}
