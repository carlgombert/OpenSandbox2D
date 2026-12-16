namespace OpenSandbox2D.Factory;

/// <summary>End-of-shift accounts. Only a full shift earns a medal bonus.</summary>
public sealed record ShiftLedger(
    int Shift,
    ShiftEndReason Reason,
    int Correct,
    int Mistakes,
    int BestStreak,
    int PlanPercent,
    FactoryMedal? Medal,
    int Wages,
    int Fines,
    int Bonus,
    bool NewRecord)
{
    public int Total => Math.Max(0, Wages - Fines + Bonus);

    public static ShiftLedger From(FactoryShift shift, FactoryConfig config, bool newRecord)
    {
        var medal = shift.EndReason == ShiftEndReason.TimeUp ? config.MedalFor(shift.PlanPercent) : null;
        return new ShiftLedger(
            shift.Number,
            shift.EndReason,
            shift.Correct,
            shift.Mistakes,
            shift.BestStreak,
            shift.PlanPercent,
            medal,
            shift.Wages,
            shift.Fines,
            medal?.Bonus ?? 0,
            newRecord);
    }
}
