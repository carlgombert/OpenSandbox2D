using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Factory;

/// <summary>
/// The sorting-line job for one player this session: hands out shifts with fresh memos, pays
/// wages into the wallet once per shift, and remembers the best plan figure.
/// </summary>
public sealed class FactoryJob
{
    /// <summary>Memo numbers start mid-bureaucracy.</summary>
    public const int FirstMemoNumber = 1147;

    private readonly Random _rng;
    private FactoryShift? _settled;
    private ShiftLedger? _settledLedger;

    public FactoryJob(FactoryConfig config, Random? rng = null)
    {
        Config = config;
        _rng = rng ?? new Random();
    }

    public FactoryConfig Config { get; }
    public int ShiftsWorked { get; private set; }
    /// <summary>Best plan % on a completed shift, or -1 before the first one.</summary>
    public int BestPlan { get; private set; } = -1;
    /// <summary>Optional story floor: guarantees at least this payout on a finished (non-walked-off) intro shift.</summary>
    public Func<int>? StoryMinimumPay { get; set; }

    public FactoryShift StartShift()
    {
        var number = ShiftsWorked + 1;
        var memo = MemoBuilder.Build(Config, Config.OpeningRules, FirstMemoNumber + number, _rng);
        return new FactoryShift(Config, memo, number, _rng);
    }

    /// <summary>Close the books on a finished shift and pay the wallet. Returns null if it is still running.</summary>
    public ShiftLedger? Settle(FactoryShift shift, Wallet wallet)
    {
        if (shift.Phase != ShiftPhase.Over)
            return null;
        if (ReferenceEquals(shift, _settled))
            return _settledLedger;

        ShiftsWorked = Math.Max(ShiftsWorked, shift.Number);
        var newRecord = shift.EndReason == ShiftEndReason.TimeUp && shift.PlanPercent > BestPlan;
        if (newRecord)
            BestPlan = shift.PlanPercent;

        var ledger = ShiftLedger.From(shift, Config, newRecord && shift.Number > 1);
        var minPay = shift.EndReason != ShiftEndReason.WalkedOff ? Math.Max(0, StoryMinimumPay?.Invoke() ?? 0) : 0;
        var rawNet = ledger.Wages - ledger.Fines + ledger.Bonus;
        if (minPay > rawNet)
            ledger = ledger with { Bonus = ledger.Bonus + (minPay - rawNet) };
        wallet.Add(ledger.Total);
        _settled = shift;
        _settledLedger = ledger;
        return ledger;
    }
}
