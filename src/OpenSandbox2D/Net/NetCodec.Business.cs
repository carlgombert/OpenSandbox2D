namespace OpenSandbox2D.Net;

/// <summary>Business ownership LAN messages (tags 41–43).</summary>
public static partial class NetCodec
{
    private static bool TryWriteBusiness(BinaryWriter w, NetMessage message)
    {
        switch (message)
        {
            case BusinessSnapshotMessage m:
                w.Write((byte)Tag.BusinessSnapshot);
                w.Write(m.Companies.Count);
                foreach (var c in m.Companies)
                {
                    w.Write(c.Ticker);
                    w.Write(c.OwnerPlayerId);
                    w.Write(c.ControlSinceDay);
                    w.Write(c.Buzz);
                    w.Write(c.QuarterBuzz);
                    w.Write(c.Treasury);
                    w.Write(c.LastProfit);
                    w.Write(c.OfficePrestige);
                    WriteStrings(w, c.BoughtUpgrades);
                    w.Write(c.ActiveMemoId);
                    w.Write(c.ActiveJobId);
                    w.Write(c.JobsDay);
                    WriteStrings(w, c.JobsDone);
                    w.Write(c.MomentsDay);
                    w.Write(c.MomentsClaimed);
                    w.Write(c.AllowCoopVisitors);
                    w.Write(c.ConsecutiveBeats);
                    w.Write(c.LastQuarterVerdict);
                }
                return true;

            case BusinessActionRequestMessage m:
                w.Write((byte)Tag.BusinessActionRequest);
                w.Write(m.NetId);
                w.Write(m.Ticker);
                w.Write(m.ActionKind);
                w.Write(m.Arg);
                w.Write(m.IntArg);
                w.Write(m.WalletBalance);
                return true;

            case BusinessActionResultMessage m:
                w.Write((byte)Tag.BusinessActionResult);
                w.Write(m.Ok);
                w.Write(m.MessageEn);
                w.Write(m.CashDelta);
                return true;
        }
        return false;
    }

    private static NetMessage? TryReadBusiness(Tag tag, BinaryReader r)
    {
        switch (tag)
        {
            case Tag.BusinessSnapshot:
            {
                var count = ReadCount(r);
                var list = new List<BusinessCompanyNet>(count);
                for (var i = 0; i < count; i++)
                {
                    list.Add(new BusinessCompanyNet(
                        Ticker: r.ReadString(),
                        OwnerPlayerId: r.ReadInt32(),
                        ControlSinceDay: r.ReadInt32(),
                        Buzz: r.ReadInt32(),
                        QuarterBuzz: r.ReadInt32(),
                        Treasury: r.ReadInt32(),
                        LastProfit: r.ReadInt32(),
                        OfficePrestige: r.ReadInt32(),
                        BoughtUpgrades: ReadStrings(r),
                        ActiveMemoId: r.ReadString(),
                        ActiveJobId: r.ReadString(),
                        JobsDay: r.ReadInt32(),
                        JobsDone: ReadStrings(r),
                        MomentsDay: r.ReadInt32(),
                        MomentsClaimed: r.ReadInt32(),
                        AllowCoopVisitors: r.ReadBoolean(),
                        ConsecutiveBeats: r.ReadInt32(),
                        LastQuarterVerdict: r.ReadString()));
                }
                return new BusinessSnapshotMessage(list);
            }
            case Tag.BusinessActionRequest:
                return new BusinessActionRequestMessage(
                    r.ReadInt32(), r.ReadString(), r.ReadByte(), r.ReadString(), r.ReadInt32(), r.ReadInt32());
            case Tag.BusinessActionResult:
                return new BusinessActionResultMessage(r.ReadBoolean(), r.ReadString(), r.ReadInt32());
        }
        return null;
    }

    private static void WriteStrings(BinaryWriter w, IReadOnlyList<string> list)
    {
        w.Write(list.Count);
        foreach (var x in list)
            w.Write(x);
    }

    private static List<string> ReadStrings(BinaryReader r)
    {
        var n = ReadCount(r);
        var list = new List<string>(n);
        for (var i = 0; i < n; i++)
            list.Add(r.ReadString());
        return list;
    }
}
