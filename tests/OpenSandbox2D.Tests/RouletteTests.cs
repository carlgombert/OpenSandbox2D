using OpenSandbox2D.Casino;
using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Tests;

public class RouletteTests
{
    [Fact]
    public void ColorOf_ZeroIsGreen()
    {
        Assert.Equal(RouletteColor.Green, RouletteWheel.ColorOf(0));
    }

    [Theory]
    [InlineData(1, RouletteColor.Red)]
    [InlineData(2, RouletteColor.Black)]
    [InlineData(36, RouletteColor.Red)]
    public void ColorOf_MatchesEuropeanLayout(int n, RouletteColor expected) =>
        Assert.Equal(expected, RouletteWheel.ColorOf(n));

    [Fact]
    public void RedBet_OnRed_PaysEvenMoney()
    {
        // Force number 1 (red) via seeded shoe-like rng: Next(0,37) first call
        var rng = new ScriptedRandom(1);
        var table = new RouletteTable(10, 100, rng);
        var wallet = new Wallet(50);
        Assert.True(table.TrySpin(wallet, 10, RouletteBetKind.Red));
        Assert.True(table.LastWon);
        Assert.Equal(1, table.LastNumber);
        Assert.Equal(20, table.LastPayout);
        Assert.Equal(60, wallet.Balance);
    }

    [Fact]
    public void RedBet_OnZero_Loses()
    {
        var table = new RouletteTable(10, 100, new ScriptedRandom(0));
        var wallet = new Wallet(50);
        Assert.True(table.TrySpin(wallet, 10, RouletteBetKind.Red));
        Assert.False(table.LastWon);
        Assert.Equal(0, table.LastNumber);
        Assert.Equal(40, wallet.Balance);
    }

    [Fact]
    public void DozenBet_PaysTwoToOne()
    {
        var table = new RouletteTable(10, 100, new ScriptedRandom(15));
        var wallet = new Wallet(50);
        Assert.True(table.TrySpin(wallet, 10, RouletteBetKind.Dozen2));
        Assert.True(table.LastWon);
        Assert.Equal(30, table.LastPayout); // 10 + 20
        Assert.Equal(70, wallet.Balance);
    }

    [Fact]
    public void OddBet_OnEven_Loses()
    {
        var table = new RouletteTable(10, 100, new ScriptedRandom(8));
        var wallet = new Wallet(30);
        Assert.True(table.TrySpin(wallet, 10, RouletteBetKind.Odd));
        Assert.False(table.LastWon);
        Assert.Equal(20, wallet.Balance);
    }

    [Fact]
    public void TrySpin_RejectsWhenBroke()
    {
        var table = new RouletteTable(10, 100, new Random(1));
        var wallet = new Wallet(5);
        Assert.False(table.TrySpin(wallet, 10, RouletteBetKind.Black));
        Assert.Equal(RoulettePhase.Betting, table.Phase);
    }

    [Fact]
    public void LoadFromFile_OffersRouletteOnBar()
    {
        var repo = FindRepoRoot();
        var cfg = CasinoConfig.LoadFromFile(Path.Combine(repo, "content", "data", "casino.json"));
        Assert.True(cfg.OffersRoulette("interior_bar"));
        Assert.Equal(5, cfg.RouletteMinBet);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "casino.json")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root with casino.json not found.");
    }

    /// <summary>Returns a fixed sequence for Random.Next(maxExclusive) / Next(min,max).</summary>
    private sealed class ScriptedRandom : Random
    {
        private readonly Queue<int> _values;

        public ScriptedRandom(params int[] values) => _values = new Queue<int>(values);

        public override int Next(int maxValue) =>
            _values.Count > 0 ? _values.Dequeue() : base.Next(maxValue);

        public override int Next(int minValue, int maxValue) =>
            _values.Count > 0 ? _values.Dequeue() : base.Next(minValue, maxValue);
    }
}
