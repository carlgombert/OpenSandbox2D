using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Casino;

/// <summary>
/// Three-reel, five-line slot machine. The bet is coin × lines; each active line pays
/// coin × multiplier. Pure C#: the screen only animates the stops decided here.
/// </summary>
public sealed class SlotMachine
{
    private readonly Random _rng;
    private readonly int[] _stops = new int[SlotReels.Count];
    private readonly List<SlotLineWin> _wins = new();

    public int MinBet { get; }
    public int MaxBet { get; }
    public SlotPhase Phase { get; private set; } = SlotPhase.Betting;

    /// <summary>Increments on every accepted spin (the screen uses it to start the reels).</summary>
    public int Round { get; private set; }

    public int Coin { get; private set; }
    public int Lines { get; private set; }
    public int Bet => Coin * Lines;
    public int LastPayout { get; private set; }
    public IReadOnlyList<int> Stops => _stops;
    public IReadOnlyList<SlotLineWin> Wins => _wins;

    public SlotMachine(int minBet, int maxBet, Random? rng = null)
    {
        if (minBet < 1)
            throw new ArgumentOutOfRangeException(nameof(minBet));
        if (maxBet < minBet)
            throw new ArgumentOutOfRangeException(nameof(maxBet));
        MinBet = minBet;
        MaxBet = maxBet;
        _rng = rng ?? new Random();
        for (var r = 0; r < SlotReels.Count; r++)
            _stops[r] = _rng.Next(SlotReels.StripLength(r));
    }

    public SlotSymbol SymbolAt(int reel, int row) => SlotReels.SymbolAt(reel, _stops[reel], row);

    /// <summary>Why a spin would be refused, or null when it would be accepted.</summary>
    public SlotSpinError? Validate(Wallet wallet, int coin, int lines)
    {
        if (coin < 1 || !SlotReels.LineChoices.Contains(lines))
            return SlotSpinError.InvalidBet;
        var bet = coin * lines;
        if (bet < MinBet)
            return SlotSpinError.BelowMin;
        if (bet > MaxBet)
            return SlotSpinError.AboveMax;
        if (wallet.Balance < bet)
            return SlotSpinError.NoMoney;
        return null;
    }

    public bool TrySpin(Wallet wallet, int coin, int lines)
    {
        if (Validate(wallet, coin, lines) is not null || !wallet.TrySpend(coin * lines))
            return false;

        for (var r = 0; r < SlotReels.Count; r++)
            _stops[r] = _rng.Next(SlotReels.StripLength(r));
        Settle(wallet, coin, lines);
        return true;
    }

    /// <summary>Test helper: spin onto fixed stops without RNG.</summary>
    public void ForceStops(Wallet wallet, int coin, int lines, int stop0, int stop1, int stop2)
    {
        if (Validate(wallet, coin, lines) is { } error)
            throw new InvalidOperationException($"Forced spin refused: {error}.");
        wallet.TrySpend(coin * lines);
        _stops[0] = stop0;
        _stops[1] = stop1;
        _stops[2] = stop2;
        Settle(wallet, coin, lines);
    }

    private void Settle(Wallet wallet, int coin, int lines)
    {
        Coin = coin;
        Lines = lines;
        _wins.Clear();
        LastPayout = 0;
        for (var line = 0; line < lines; line++)
        {
            var (mult, count) = SlotPaytable.Evaluate(
                SymbolAt(0, SlotReels.RowOf(line, 0)),
                SymbolAt(1, SlotReels.RowOf(line, 1)),
                SymbolAt(2, SlotReels.RowOf(line, 2)));
            if (mult <= 0)
                continue;
            var pay = coin * mult;
            _wins.Add(new SlotLineWin(line, SymbolAt(0, SlotReels.RowOf(line, 0)), count, mult, pay));
            LastPayout += pay;
        }

        if (LastPayout > 0)
            wallet.Add(LastPayout);
        Round++;
        Phase = SlotPhase.Settled;
    }
}

public enum SlotSpinError
{
    InvalidBet,
    BelowMin,
    AboveMax,
    NoMoney
}
