namespace OpenSandbox2D.Business;

/// <summary>Partnerships: owning both ends of a supply link (links.json) or a business and its rival.</summary>
public sealed partial class BusinessEngine
{
    public double GetCapExDiscount(int playerId) =>
        GetActiveSynergiesForPlayer(playerId).Select(s => s.CapExDiscount).DefaultIfEmpty(0.0).Max();

    public IReadOnlyList<ActiveSynergyInfo> GetActiveSynergiesForPlayer(int playerId)
    {
        var owned = OwnedBy(playerId);
        if (owned.Count < 2)
            return Array.Empty<ActiveSynergyInfo>();

        var ownedSet = new HashSet<string>(owned.Select(o => o.Ticker), StringComparer.OrdinalIgnoreCase);
        var bySector = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var o in owned)
        {
            if (_market.Config.Stock(o.Ticker)?.SectorId is not { } sec)
                continue;
            if (!bySector.TryGetValue(sec, out var list))
                bySector[sec] = list = new List<string>();
            list.Add(o.Ticker);
        }

        var result = new List<ActiveSynergyInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var link in _market.Config.Links)
        {
            if (!bySector.TryGetValue(link.From, out var fromTickers) || !bySector.TryGetValue(link.To, out var toTickers))
                continue;
            var key = $"V:{link.From}->{link.To}";
            if (!seen.Add(key))
                continue;
            var (title, desc, discount) = DescribeLink(link.From, link.To);
            result.Add(new ActiveSynergyInfo(key, title, desc, fromTickers[0], toTickers[0],
                PartnershipProfitBonus, discount, IsHorizontal: false));
        }

        foreach (var o in owned)
        {
            if (_market.Config.Stock(o.Ticker) is not { } st)
                continue;
            foreach (var comp in st.CompetitorTickers.Where(ownedSet.Contains))
            {
                var a = string.CompareOrdinal(o.Ticker, comp) < 0 ? o.Ticker : comp;
                var b = a == o.Ticker ? comp : o.Ticker;
                var key = $"H:{a}-{b}";
                if (!seen.Add(key))
                    continue;
                var nameA = _market.Config.Stock(a)?.DisplayShortName ?? a;
                var nameB = _market.Config.Stock(b)?.DisplayShortName ?? b;
                result.Add(new ActiveSynergyInfo(key, $"{nameA} + {nameB}",
                    "Former rivals share suppliers and staff.", a, b, PartnershipProfitBonus, 0.0, IsHorizontal: true));
            }
        }

        return result;
    }

    public IReadOnlyList<ActiveSynergyInfo> GetActiveSynergiesForTicker(int playerId, string ticker)
    {
        if (_market.Config.Stock(ticker) is not { } stock)
            return Array.Empty<ActiveSynergyInfo>();
        return GetActiveSynergiesForPlayer(playerId)
            .Where(s => string.Equals(s.FromTicker, ticker, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(s.ToTicker, ticker, StringComparison.OrdinalIgnoreCase) ||
                        (!s.IsHorizontal && s.Id.EndsWith($"->{stock.SectorId}", StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    /// <summary>
    /// Companies that would become partners of <paramref name="ticker"/> if the player also ran them:
    /// the other end of a supply link, or a rival. Ones the player already runs are left out.
    /// </summary>
    public IReadOnlyList<(string Ticker, string TitleEn)> PotentialPartners(int playerId, string ticker, int max = 4)
    {
        if (_market.Config.Stock(ticker) is not { } stock)
            return Array.Empty<(string, string)>();
        var result = new List<(string Ticker, string TitleEn)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { stock.Ticker };

        void Add(string other, string title)
        {
            if (result.Count < max && seen.Add(other) && !_market.IsMajorityOwner(playerId, other))
                result.Add((other, title));
        }

        foreach (var comp in stock.CompetitorTickers)
            Add(comp, "Rivals become partners");
        foreach (var link in _market.Config.Links)
        {
            var otherSector = string.Equals(link.From, stock.SectorId, StringComparison.OrdinalIgnoreCase) ? link.To
                : string.Equals(link.To, stock.SectorId, StringComparison.OrdinalIgnoreCase) ? link.From
                : null;
            if (otherSector is null)
                continue;
            var title = DescribeLink(link.From, link.To).Title;
            foreach (var other in _market.Config.Stocks.Where(s => string.Equals(s.SectorId, otherSector, StringComparison.OrdinalIgnoreCase)))
                Add(other.Ticker, title);
        }
        return result;
    }

    private static (string Title, string Desc, double Discount) DescribeLink(string from, string to) =>
        (from.ToLowerInvariant(), to.ToLowerInvariant()) switch
        {
            ("energy", "steel") => ("Own power for the mills", "The power station feeds your mills directly."),
            ("energy", "textiles") => ("Power for the looms", "Your own power runs the looms and shops."),
            ("energy", "commerce") => ("Heating for the shops", "Your shops heat and light on your own power."),
            ("agriculture", "spirits") => ("Grain to the distillery", "Your fields supply your own bottles."),
            ("agriculture", "logistics") => ("Harvest by rail", "Your wagons carry your own harvest."),
            ("steel", "logistics") => ("Steel by rail", "Your mills keep your wagons full."),
            ("logistics", "steel") => ("Mill dispatch", "Your freight moves your steel first."),
            ("logistics", "spirits") => ("Bottles by rail", "Your freight carries your bottles."),
            ("logistics", "textiles") => ("Cloth by rail", "Your freight restocks your shops."),
            ("banking", "commerce") => ("House bank", "Your bank lends to your shops: projects cost 20% less."),
            ("banking", "steel") => ("Plant credit", "Your bank funds your plants: projects cost 20% less."),
            ("commerce", "banking") => ("Takings to the bank", "Your shops bank with your bank."),
            ("telecom", "banking") => ("Bank lines", "Your phone lines carry your bank's business."),
            _ => ("Supply link", "Two of your companies trade with each other.")
        } switch
        {
            var (t, d) => (t, d, from.Equals("banking", StringComparison.OrdinalIgnoreCase) ? 0.20 : 0.0)
        };
}
