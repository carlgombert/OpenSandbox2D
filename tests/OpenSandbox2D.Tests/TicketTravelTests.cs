using OpenSandbox2D.Economy;
using OpenSandbox2D.Travel;

namespace OpenSandbox2D.Tests;

public class TicketTravelTests
{
    private static StationCatalog Catalog() => new(
        new[]
        {
            new StationDef("a", "А", "A", "town_center", 10, 10, 10, 11),
            new StationDef("b", "Б", "B", "town_center", 20, 10, 20, 11),
            new StationDef("c", "В", "C", "town_center", 30, 10, 30, 11)
        },
        ticketPrice: 15,
        rideSeconds: 2f);

    [Fact]
    public void TryBuy_SpendsAndResolvesDestination()
    {
        var catalog = Catalog();
        var wallet = new Wallet(40);
        Assert.True(TicketPurchase.TryBuy(catalog, wallet, "a", "c", out var dest));
        Assert.Equal("c", dest.Id);
        Assert.Equal(25, wallet.Balance);
    }

    [Fact]
    public void TryBuy_RejectsSameStation()
    {
        var wallet = new Wallet(40);
        Assert.False(TicketPurchase.TryBuy(Catalog(), wallet, "a", "a", out _));
        Assert.Equal(40, wallet.Balance);
    }

    [Fact]
    public void TryBuy_RejectsWhenBroke()
    {
        var wallet = new Wallet(5);
        Assert.False(TicketPurchase.TryBuy(Catalog(), wallet, "a", "b", out _));
    }

    [Fact]
    public void FindAdjacent_MatchesNeighborTile()
    {
        var catalog = Catalog();
        var hit = catalog.FindAdjacent("town_center", 11, 10);
        Assert.NotNull(hit);
        Assert.Equal("a", hit!.Id);
    }

    [Fact]
    public void DestinationsFrom_ExcludesSelf()
    {
        var dests = Catalog().DestinationsFrom("b");
        Assert.Equal(2, dests.Count);
        Assert.DoesNotContain(dests, d => d.Id == "b");
    }

    [Fact]
    public void LoadFromFile_HasThreeStations()
    {
        var repo = FindRepoRoot();
        var catalog = StationCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "stations.json"));
        Assert.True(catalog.Stations.Count >= 3);
        Assert.True(catalog.TicketPrice > 0);
        Assert.True(catalog.TryGet("central", out _));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "stations.json")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root with stations.json not found.");
    }
}
