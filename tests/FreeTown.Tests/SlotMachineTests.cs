using FreeTown.Casino;
using FreeTown.Economy;

namespace FreeTown.Tests;

public class SlotMachineTests
{
    [Fact]
    public void ThreeSevens_PaysFiftyX()
    {
        var machine = new SlotMachine(5, 50);
        var wallet = new Wallet(100);
        machine.ForceResult(wallet, 10, SlotSymbol.Seven, SlotSymbol.Seven, SlotSymbol.Seven);
        Assert.Equal(50, machine.LastMultiplier);
        Assert.Equal(500, machine.LastPayout);
        Assert.Equal(590, wallet.Balance); // 100-10+500
    }

    [Fact]
    public void ThreeCherries_PaysThreeX()
    {
        var machine = new SlotMachine(5, 50);
        var wallet = new Wallet(50);
        machine.ForceResult(wallet, 10, SlotSymbol.Cherry, SlotSymbol.Cherry, SlotSymbol.Cherry);
        Assert.Equal(3, machine.LastMultiplier);
        Assert.Equal(70, wallet.Balance); // 50-10+30
    }

    [Fact]
    public void TwoCherriesLeft_PaysOneX()
    {
        var machine = new SlotMachine(5, 50);
        var wallet = new Wallet(50);
        machine.ForceResult(wallet, 10, SlotSymbol.Cherry, SlotSymbol.Cherry, SlotSymbol.Lemon);
        Assert.Equal(1, machine.LastMultiplier);
        Assert.Equal(50, wallet.Balance); // stake returned
    }

    [Fact]
    public void NoMatch_PaysZero()
    {
        var machine = new SlotMachine(5, 50);
        var wallet = new Wallet(50);
        machine.ForceResult(wallet, 10, SlotSymbol.Bell, SlotSymbol.Bar, SlotSymbol.Lemon);
        Assert.Equal(0, machine.LastPayout);
        Assert.Equal(40, wallet.Balance);
    }

    [Fact]
    public void TrySpin_RejectsWhenBroke()
    {
        var machine = new SlotMachine(5, 50, new Random(1));
        var wallet = new Wallet(3);
        Assert.False(machine.TrySpin(wallet, 5));
        Assert.Equal(SlotPhase.Betting, machine.Phase);
    }

    [Fact]
    public void LoadFromFile_OffersSlotsOnBar()
    {
        var repo = FindRepoRoot();
        var cfg = CasinoConfig.LoadFromFile(Path.Combine(repo, "content", "data", "casino.json"));
        Assert.True(cfg.OffersSlots("interior_bar"));
        Assert.Equal(5, cfg.SlotsMinBet);
        Assert.Contains(10, cfg.SlotsBetSteps);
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
}
