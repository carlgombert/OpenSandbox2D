using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Casino;

/// <summary>Host-side European roulette. Pure C# — no MonoGame types.</summary>
public sealed class RouletteTable
{
    private const int HistoryLimit = 12;

    private readonly Random _rng;
    private readonly List<RouletteWager> _lastWagers = new();
    private readonly List<int> _history = new();

    public int MinBet { get; }
    /// <summary>Maximum total staked on one spin.</summary>
    public int MaxBet { get; }
    public RoulettePhase Phase { get; private set; } = RoulettePhase.Betting;
    /// <summary>Total stake of the last spin.</summary>
    public int Bet { get; private set; }
    public RouletteBetKind BetKind { get; private set; } = RouletteBetKind.Red;
    public int LastNumber { get; private set; } = -1;
    /// <summary>Total returned to the wallet by the last spin (stakes + winnings).</summary>
    public int LastPayout { get; private set; }
    public bool LastWon { get; private set; }
    /// <summary>Increments on every spin so views can restart their wheel animation.</summary>
    public int Round { get; private set; }
    public IReadOnlyList<RouletteWager> LastWagers => _lastWagers;
    /// <summary>Recent winning numbers, newest first.</summary>
    public IReadOnlyList<int> History => _history;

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
        if (kind == RouletteBetKind.Straight)
            return false;
        return TrySpin(wallet, new[] { RouletteWager.Outside(kind, bet) });
    }

    /// <summary>Takes all stakes, spins once, pays every winning wager.</summary>
    public bool TrySpin(Wallet wallet, IReadOnlyList<RouletteWager> wagers)
    {
        if (Phase is not RoulettePhase.Betting and not RoulettePhase.Settled)
            return false;
        if (wagers.Count == 0)
            return false;

        var total = 0;
        foreach (var w in wagers)
        {
            if (w.Amount <= 0)
                return false;
            if (w.Kind == RouletteBetKind.Straight && w.Number is < 0 or > 36)
                return false;
            total += w.Amount;
        }

        if (total < MinBet || total > MaxBet)
            return false;
        if (!wallet.TrySpend(total))
            return false;

        Round++;
        Bet = total;
        BetKind = wagers[0].Kind;
        _lastWagers.Clear();
        _lastWagers.AddRange(wagers);

        LastNumber = RouletteWheel.Spin(_rng);
        _history.Insert(0, LastNumber);
        if (_history.Count > HistoryLimit)
            _history.RemoveAt(_history.Count - 1);

        LastPayout = 0;
        foreach (var w in wagers)
        {
            if (RoulettePayout.Wins(w, LastNumber))
                LastPayout += RoulettePayout.ReturnOnWin(w.Amount, w.Kind);
        }

        LastWon = LastPayout > 0;
        if (LastWon)
            wallet.Add(LastPayout);

        Phase = RoulettePhase.Settled;
        return true;
    }

    public void Acknowledge()
    {
        if (Phase == RoulettePhase.Settled)
            Phase = RoulettePhase.Betting;
    }
}
