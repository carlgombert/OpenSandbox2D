using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.Throwing;
using Xunit;

namespace OpenSandbox2D.Tests;

/// <summary>LAN grab-and-throw: wire format, the host's ledger, its limits on guest hits, and carried bodies.</summary>
public sealed class ThrowLanTests
{
    private static T RoundTrip<T>(T msg) where T : NetMessage =>
        Assert.IsType<T>(NetCodec.Decode(NetCodec.Encode(msg)));

    [Fact]
    public void Codec_RoundTrips_EveryThrowMessage()
    {
        var hold = new ThrowHoldMessage(2, "town_center", "2:7", "prop:chair@312,208", (byte)ThrowSource.Prop,
            "chair", "chair", "flip", 1, 312f, 208f);
        Assert.Equal(hold, RoundTrip(hold));
        var npcHold = hold with { SenderNetId = 0, HolderNpcId = "bar_drunk" };
        Assert.Equal(npcHold, RoundTrip(npcHold));

        var launch = new ThrowLaunchMessage(2, "town_center", "2:7", 300f, 210f, 14f, -120f, 8f, 60f, -6f);
        Assert.Equal(launch, RoundTrip(launch));

        var settle = new ThrowSettleMessage(2, "town_center", "2:7", ThrowSettleKind.Broke, (byte)ThrowSource.Prop,
            "chair", "chair", "", 240f, 211f);
        Assert.Equal(settle, RoundTrip(settle));

        var denied = new ThrowDeniedMessage("town_center", "3:1");
        Assert.Equal(denied, RoundTrip(denied));

        var hit = new ThrowHitMessage(2, "town_center", "bar_drunk", 14, 120f, 1.4f, -1f, 0f);
        Assert.Equal(hit, RoundTrip(hit));
    }

    [Fact]
    public void Codec_RejectsAnUnknownSettleKind()
    {
        var bytes = NetCodec.Encode(new ThrowSettleMessage(1, "m", "1:1", ThrowSettleKind.Rest, 0, "chair", "chair", "", 0f, 0f));
        // Tag, sender (4), map ("m": 2), object ("1:1": 4), then the kind byte.
        bytes[1 + 4 + 2 + 4] = 9;
        Assert.Throws<InvalidDataException>(() => NetCodec.Decode(bytes));
    }

    [Fact]
    public void Ledger_FirstGrabWins_TheSecondIsRefused()
    {
        var ledger = new ThrowLedger();
        Assert.True(ledger.TryClaim("town_center", "prop:chair@312,208", "1:4", holderNetId: 1));
        Assert.False(ledger.TryClaim("town_center", "prop:chair@312,208", "2:9", holderNetId: 2));
        Assert.Equal(1, ledger.HolderOf("town_center", "prop:chair@312,208"));
        // The same chair on another map is another chair.
        Assert.True(ledger.TryClaim("interior_bar", "prop:chair@312,208", "2:9", holderNetId: 2));
        // Asking again for what you hold is fine.
        Assert.True(ledger.TryClaim("town_center", "prop:chair@312,208", "1:4", holderNetId: 1));
    }

    [Fact]
    public void Ledger_ThrowAndRegrab_MovesTheClaimToTheObject()
    {
        var ledger = new ThrowLedger();
        Assert.True(ledger.TryClaim("m", "prop:chair@10,10", "1:4", 1));
        ledger.Release("1:4");                                   // thrown; it lies loose now
        Assert.Null(ledger.HolderOf("m", "prop:chair@10,10"));

        Assert.True(ledger.TryClaim("m", "obj:1:4", "1:4", 2));   // guest 2 picks the loose chair up
        Assert.False(ledger.TryClaim("m", "obj:1:4", "1:4", 0));  // the host reaches for it too late
        Assert.Equal(2, ledger.ForObject("1:4")?.HolderNetId);
        ledger.Release("1:4");
        Assert.Equal(0, ledger.Count);
    }

    [Fact]
    public void Ledger_BodyCanBeCarriedByOnePlayerOnly()
    {
        var ledger = new ThrowLedger();
        Assert.True(ledger.TryClaim("m", "body:militia_3", "0:12", 0));
        Assert.False(ledger.TryClaim("m", "body:militia_3", "1:2", 1));
        ledger.Release("0:12");
        Assert.True(ledger.TryClaim("m", "body:militia_3", "1:3", 1));
    }

    [Fact]
    public void Ledger_FreesWhatAPlayerHeld_WhenTheyLeaveTheMapOrTheGame()
    {
        var ledger = new ThrowLedger();
        ledger.TryClaim("town_center", "body:a", "1:1", 1);
        ledger.TryClaim("town_center", "prop:crate@5,5", "2:1", 2);
        ledger.TryClaim("town_center", "prop:chair@9,9", "0:1", 0);
        ledger.TryClaim("town_center", "prop:pot@3,3", "0:2", -1);   // a host NPC

        var maps = new Dictionary<int, string?> { [0] = "town_center", [-1] = "town_center", [1] = "interior_bar", [2] = null };
        var freed = ledger.ReleaseAbsent(id => maps[id]);

        Assert.Equal(new[] { "1:1", "2:1" }, freed.Select(c => c.ObjectId).OrderBy(x => x));
        Assert.Equal(2, ledger.Count);
        Assert.True(ledger.TryClaim("town_center", "body:a", "3:1", 3));

        // The host walks away: its own claims and its NPCs' go too.
        maps[0] = maps[-1] = "interior_bar";
        maps[3] = "town_center";
        Assert.Equal(2, ledger.ReleaseAbsent(id => maps[id]).Count);
        Assert.Equal(1, ledger.Count);
    }

    [Fact]
    public void ClampHit_CapsWhatAGuestCanClaim()
    {
        var wild = new ThrowHitMessage(1, "m", "n", 9999, 1e6f, 60f, 3f, 4f);
        var safe = ThrowNetRules.ClampHit(wild);
        Assert.Equal(ThrowNetRules.MaxDamage, safe.Damage);
        Assert.Equal(ThrowNetRules.MaxKnockback, safe.Knockback);
        Assert.Equal(ThrowNetRules.MaxKnockdownSeconds, safe.Knockdown);
        Assert.Equal(0.6f, safe.DirX, 0.001f);
        Assert.Equal(0.8f, safe.DirY, 0.001f);

        var broken = ThrowNetRules.ClampHit(new ThrowHitMessage(1, "m", "n", -5, float.NaN, float.PositiveInfinity, float.NaN, 0f));
        Assert.Equal(0, broken.Damage);
        Assert.Equal(0f, broken.Knockback);
        Assert.Equal(0f, broken.Knockdown);
        Assert.Equal((0f, 1f), (broken.DirX, broken.DirY));
    }

    [Fact]
    public void Shipped_ThrowablesStayUnderTheHitCap()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OpenSandbox2D.sln")))
            root = root.Parent;
        var catalog = ThrowableCatalog.LoadFromFile(Path.Combine(root!.FullName, "content", "data", "throwables.json"));
        var t = catalog.Tuning;
        foreach (var def in catalog.All)
        {
            // Damage and shove top out at 1.25x the listed values, however hard the throw.
            var hardest = ThrowRules.Damage(def, 1e6f, t);
            Assert.True(hardest <= ThrowNetRules.MaxDamage, $"{def.Id} hits for {hardest}");
            Assert.True(ThrowRules.Knockback(def, 1e6f, t) <= ThrowNetRules.MaxKnockback, def.Id);
            Assert.True(ThrowRules.KnockdownSeconds(def, 1e6f, t) <= ThrowNetRules.MaxKnockdownSeconds, def.Id);
        }
    }

    [Fact]
    public void NpcSync_LeavesACarriedBodyWithItsCarrier()
    {
        var body = new Npc("a", "A", "A", "town_center", 5, 5, 16, "", "fog", maxHealth: 3) { BeingCarried = true };
        body.X = 200f;
        body.Y = 100f;
        var sync = new NpcSync();
        var roster = new FakeRoster(body);

        sync.Apply(new NpcSnapshotMessage(new[] { new NpcState("a", "town_center", 20f, 30f, 0, 0, false, false, 0) }), roster);
        for (var i = 0; i < 30; i++)
            sync.Update(new[] { body }, 1 / 60f);
        Assert.Equal((200f, 100f), (body.X, body.Y));   // neither snapped nor glided away from the carrier

        body.BeingCarried = false;                        // set down: the host's word counts again
        sync.Apply(new NpcSnapshotMessage(new[] { new NpcState("a", "town_center", 20f, 30f, 0, 0, false, false, 0) }), roster);
        Assert.Equal((20f, 30f), (body.X, body.Y));
    }

    private sealed class FakeRoster : INpcRoster
    {
        private readonly List<Npc> _npcs;
        public FakeRoster(params Npc[] npcs) => _npcs = npcs.ToList();
        public Npc? Find(string id) => _npcs.FirstOrDefault(n => n.Id == id);
        public IEnumerable<Npc> Dynamic => _npcs.Where(n => n.IsDynamic).ToList();
        public void AddDynamic(Npc npc) => _npcs.Add(npc);
        public void RemoveDynamic(string id) => _npcs.RemoveAll(n => n.Id == id);
    }
}
