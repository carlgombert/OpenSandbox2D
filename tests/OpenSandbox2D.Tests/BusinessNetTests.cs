using OpenSandbox2D.Net;

namespace OpenSandbox2D.Tests;

public class BusinessNetTests
{
    [Fact]
    public void BusinessSnapshotRoundTripsEveryField()
    {
        var c = new BusinessCompanyNet("CHPT", 2, 14, 470, 35, 294, 42, 18,
            new[] { "chpt_poultry" }, "memo_chpt_oatmilk", "chpt_lunch_rush", 21, new[] { "chpt_hens" },
            21, 3, false, 2, "Beat forecast (+4.0%)");
        var back = Assert.IsType<BusinessSnapshotMessage>(NetCodec.Decode(NetCodec.Encode(new BusinessSnapshotMessage(new[] { c }))));
        var r = Assert.Single(back.Companies);
        Assert.Equal(c with { BoughtUpgrades = r.BoughtUpgrades, JobsDone = r.JobsDone }, r);
        Assert.Equal(c.BoughtUpgrades, r.BoughtUpgrades);
        Assert.Equal(c.JobsDone, r.JobsDone);
    }
}
