using FreeTown.Economy;

namespace FreeTown.Casino;

/// <summary>3-reel slots. Pure C# — no MonoGame types.</summary>
public sealed class SlotMachine
{
    /// <summary>Weighted reel strip (more cherries/lemons than sevens).</summary>
    private static readonly SlotSymbol[] ReelStrip =
    {
        SlotSymbol.Cherry, SlotSymbol.Cherry, SlotSymbol.Cherry, SlotSymbol.Cherry,
        SlotSymbol.Lemon, SlotSymbol.Lemon, SlotSymbol.Lemon,
        SlotSymbol.Bell, SlotSymbol.Bell,
        SlotSymbol.Bar,
        SlotSymbol.Seven
    };

    private readonly Random _rng;

    public int MinBet { get; }
    public int MaxBet { get; }
    public SlotPhase Phase { get; private set; } = SlotPhase.Betting;
    public int Bet { get; private set; }
    public SlotSymbol Reel0 { get; private set; }
    public SlotSymbol Reel1 { get; private set; }
    public SlotSymbol Reel2 { get; private set; }
    public int LastPayout { get; private set; }
    public int LastMultiplier { get; private set; }

    public SlotMachine(int minBet, int maxBet, Random? rng = null)
    {
        if (minBet < 1)
            throw new ArgumentOutOfRangeException(nameof(minBet));
        if (maxBet < minBet)
            throw new ArgumentOutOfRangeException(nameof(maxBet));
        MinBet = minBet;
        MaxBet = maxBet;
        _rng = rng ?? new Random();
    }

    public bool TrySpin(Wallet wallet, int bet)
    {
        if (Phase is not SlotPhase.Betting and not SlotPhase.Settled)
            return false;
        if (bet < MinBet || bet > MaxBet)
            return false;
        if (!wallet.TrySpend(bet))
            return false;

        Bet = bet;
        Reel0 = Draw();
        Reel1 = Draw();
        Reel2 = Draw();
        LastMultiplier = EvaluateMultiplier(Reel0, Reel1, Reel2);
        LastPayout = bet * LastMultiplier;
        if (LastPayout > 0)
            wallet.Add(LastPayout);

        Phase = SlotPhase.Settled;
        return true;
    }

    public void Acknowledge()
    {
        if (Phase == SlotPhase.Settled)
            Phase = SlotPhase.Betting;
    }

    public string FormatReels() =>
        $"{SlotLabels.Short(Reel0)}|{SlotLabels.Short(Reel1)}|{SlotLabels.Short(Reel2)}";

    public string FormatReelsEn() =>
        $"{SlotLabels.En(Reel0)} | {SlotLabels.En(Reel1)} | {SlotLabels.En(Reel2)}";

    /// <summary>Test helper: force a settled line without RNG.</summary>
    public void ForceResult(Wallet wallet, int bet, SlotSymbol a, SlotSymbol b, SlotSymbol c)
    {
        if (!wallet.TrySpend(bet))
            throw new InvalidOperationException("Cannot afford forced spin.");
        Bet = bet;
        Reel0 = a;
        Reel1 = b;
        Reel2 = c;
        LastMultiplier = EvaluateMultiplier(a, b, c);
        LastPayout = bet * LastMultiplier;
        if (LastPayout > 0)
            wallet.Add(LastPayout);
        Phase = SlotPhase.Settled;
    }

    public static int EvaluateMultiplier(SlotSymbol a, SlotSymbol b, SlotSymbol c)
    {
        if (a == b && b == c)
        {
            return a switch
            {
                SlotSymbol.Seven => 50,
                SlotSymbol.Bar => 20,
                SlotSymbol.Bell => 10,
                SlotSymbol.Lemon => 5,
                SlotSymbol.Cherry => 3,
                _ => 0
            };
        }

        // Two cherries on the left pays even money (stake returned as 1x).
        if (a == SlotSymbol.Cherry && b == SlotSymbol.Cherry)
            return 1;

        return 0;
    }

    private SlotSymbol Draw() => ReelStrip[_rng.Next(ReelStrip.Length)];
}
