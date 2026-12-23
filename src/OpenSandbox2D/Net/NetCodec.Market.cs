namespace OpenSandbox2D.Net;

/// <summary>Stock market LAN messages (tags 34–37).</summary>
public static partial class NetCodec
{
    private static bool TryWriteMarket(BinaryWriter w, NetMessage message)
    {
        switch (message)
        {
            case MarketSnapshotMessage m:
                w.Write((byte)Tag.MarketSnapshot);
                w.Write(m.TotalHours);
                w.Write(m.MarketMood);
                w.Write(m.Factors.Count);
                foreach (var f in m.Factors)
                {
                    w.Write(f.Id);
                    w.Write(f.Value);
                }
                w.Write(m.Stocks.Count);
                foreach (var s in m.Stocks)
                {
                    w.Write(s.Ticker);
                    w.Write(s.Price);
                    w.Write(s.PrevClose);
                    w.Write(s.DayOpen);
                    w.Write(s.DayHigh);
                    w.Write(s.DayLow);
                    w.Write(s.DayVolume);
                    w.Write(s.VarianceMult);
                    w.Write(s.TotalPlayerShares);
                    w.Write(s.ControllingOwnerId);
                }
                w.Write(m.News.Count);
                foreach (var n in m.News)
                {
                    w.Write(n.Id);
                    w.Write(n.Day);
                    w.Write(n.Hour);
                    w.Write(n.HeadlineEn);
                    w.Write(n.Category);
                    w.Write(n.Ticker);
                    w.Write(n.SectorId);
                    w.Write(n.IsGameEvent);
                }
                w.Write(m.Holdings.Count);
                foreach (var h in m.Holdings)
                {
                    w.Write(h.Ticker);
                    w.Write(h.Shares);
                    w.Write(h.AvgCost);
                }
                w.Write(m.RealisedPnL);
                w.Write(m.DividendsReceived);
                return true;

            case MarketTradeRequestMessage m:
                w.Write((byte)Tag.MarketTradeRequest);
                w.Write(m.NetId);
                w.Write(m.Ticker);
                w.Write(m.IsBuy);
                w.Write(m.Shares);
                w.Write(m.WalletBalance);
                return true;

            case MarketTradeResultMessage m:
                w.Write((byte)Tag.MarketTradeResult);
                w.Write(m.Ok);
                w.Write(m.MessageEn);
                w.Write(m.Ticker);
                w.Write(m.IsBuy);
                w.Write(m.Shares);
                w.Write(m.FillPrice);
                w.Write(m.Fee);
                w.Write(m.CashDelta);
                w.Write(m.RealisedPnL);
                return true;

            case MarketDividendMessage m:
                w.Write((byte)Tag.MarketDividend);
                w.Write(m.Ticker);
                w.Write(m.Shares);
                w.Write(m.TotalCash);
                return true;
        }
        return false;
    }

    private static NetMessage? TryReadMarket(Tag tag, BinaryReader r)
    {
        switch (tag)
        {
            case Tag.MarketSnapshot:
            {
                var totalHours = r.ReadDouble();
                var mood = r.ReadDouble();
                var fCount = ReadCount(r);
                var factors = new List<MarketFactorNet>(fCount);
                for (var i = 0; i < fCount; i++)
                    factors.Add(new MarketFactorNet(r.ReadString(), r.ReadDouble()));

                var sCount = ReadCount(r);
                var stocks = new List<MarketStockNet>(sCount);
                for (var i = 0; i < sCount; i++)
                    stocks.Add(new MarketStockNet(
                        r.ReadString(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(),
                        r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(),
                        r.ReadInt32(), r.ReadInt32()));

                var nCount = ReadCount(r);
                var news = new List<MarketNewsNet>(nCount);
                for (var i = 0; i < nCount; i++)
                    news.Add(new MarketNewsNet(
                        r.ReadInt32(), r.ReadInt32(), r.ReadSingle(), r.ReadString(),
                        r.ReadString(), r.ReadString(), r.ReadString(), r.ReadBoolean()));

                var hCount = ReadCount(r);
                var holdings = new List<MarketHoldingNet>(hCount);
                for (var i = 0; i < hCount; i++)
                    holdings.Add(new MarketHoldingNet(r.ReadString(), r.ReadInt32(), r.ReadDouble()));

                var realised = r.ReadDouble();
                var divs = r.ReadDouble();
                return new MarketSnapshotMessage(totalHours, mood, factors, stocks, news, holdings, realised, divs);
            }
            case Tag.MarketTradeRequest:
                return new MarketTradeRequestMessage(r.ReadInt32(), r.ReadString(), r.ReadBoolean(), r.ReadInt32(), r.ReadInt32());
            case Tag.MarketTradeResult:
                return new MarketTradeResultMessage(
                    r.ReadBoolean(), r.ReadString(), r.ReadString(), r.ReadBoolean(),
                    r.ReadInt32(), r.ReadDouble(), r.ReadInt32(), r.ReadInt32(), r.ReadDouble());
            case Tag.MarketDividend:
                return new MarketDividendMessage(r.ReadString(), r.ReadInt32(), r.ReadInt32());
        }
        return null;
    }
}
