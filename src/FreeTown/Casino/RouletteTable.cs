using FreeTown.Economy;

namespace FreeTown.Casino;

/// <summary>Host-side European roulette. Pure C# — no MonoGame types.</summary>
public sealed class RouletteTable
{
    private readonly Random _rng;

    public int MinBet { get; }
    public int MaxBet { get; }
    public RoulettePhase Phase { get; private set; } = RoulettePhase.Betting;
    public int Bet { get; private set; }
    public RouletteBetKind BetKind { get; private set; } = RouletteBetKind.Red;
    public int LastNumber { get; private set; } = -1;
    public int LastPayout { get; private set; }
    public bool LastWon { get; private set; }

    public RouletteTable(int minBet, int maxBet, Random? rng = null)
    {
        if (minBet < 1)
            throw new ArgumentOutOfRangeException(nameof(minBet));
        if (maxBet < minBet)
            throw new ArgumentOutOfRangeException(nameof(maxBet));
        MinBet = minBet;
        MaxBet = maxBet;
        _rng = rng ?? new Random();
    }

    public bool TrySpin(Wallet wallet, int bet, RouletteBetKind kind)
    {
        if (Phase is not RoulettePhase.Betting and not RoulettePhase.Settled)
            return false;
        if (bet < MinBet || bet > MaxBet)
            return false;
        if (!wallet.TrySpend(bet))
            return false;

        Bet = bet;
        BetKind = kind;
        LastNumber = RouletteWheel.Spin(_rng);
        LastWon = RoulettePayout.Wins(kind, LastNumber);
        if (LastWon)
        {
            LastPayout = RoulettePayout.ReturnOnWin(bet, kind);
            wallet.Add(LastPayout);
        }
        else
        {
            LastPayout = 0;
        }

        Phase = RoulettePhase.Settled;
        return true;
    }

    public void Acknowledge()
    {
        if (Phase == RoulettePhase.Settled)
            Phase = RoulettePhase.Betting;
    }
}
