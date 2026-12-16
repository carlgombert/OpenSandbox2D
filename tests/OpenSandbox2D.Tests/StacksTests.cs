using OpenSandbox2D.Story;
using OpenSandbox2D.World.Stacks;

namespace OpenSandbox2D.Tests;

/// <summary>
/// The rolling stacks: carriages rest either side of one open aisle, a request rolls the ones in between across, an
/// aisle closing on you is a squeeze; the grad student at the panel buzzes before he rolls anything.
/// </summary>
public sealed class StacksTests
{
    private static readonly string Content = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");

    private static StacksDef Bank(int carriages = 4, int gap = 4, float speed = 2f, StacksOperatorDef? op = null) =>
        new("t", "m", X: 10, Y: 5, Carriages: carriages, Width: 2, Depth: 6, StartGap: gap, Speed: speed,
            SpritePrefix: "stacks_carriage_", SqueezeDamage: 18, NoiseRadius: 9, Operator: op);

    private static StacksOperatorDef Op(float every = 5f, float warn = 2f) =>
        new("grad", every, every, warn, StoryCondition.Always);

    private static void Settle(ShelfBank bank)
    {
        for (var i = 0; i < 1000 && bank.Moving; i++)
            bank.Update(0.05f);
        Assert.False(bank.Moving);
    }

    [Fact]
    public void Bank_RestsEitherSideOfTheGap()
    {
        var bank = new ShelfBank(Bank(gap: 2));
        Assert.Equal(new[] { 10f, 12f, 16f, 18f }, Enumerable.Range(0, 4).Select(bank.CarriageX));
        Assert.Equal(5, Bank().Slots);
        Assert.Equal(20f, Bank().Right);
        Assert.Equal(11f, Bank().Bottom);

        // the aisle at slot 2 (x 14..16) is open floor; the carriages either side are solid
        Assert.False(bank.Solid(15f, 8f));
        Assert.True(bank.Solid(13.9f, 8f));
        Assert.True(bank.Solid(16f, 8f));
        Assert.False(bank.Solid(13f, 4.9f));            // north of the rails
        Assert.False(bank.Solid(13f, 11f));             // the cross-aisle south of them
        Assert.True(bank.Covers(15f, 8f));
        Assert.False(bank.Covers(20f, 8f));
    }

    [Fact]
    public void Bank_SlotAt_MapsTilesToAisles()
    {
        var bank = new ShelfBank(Bank());
        Assert.Equal(0, bank.SlotAt(10f));
        Assert.Equal(0, bank.SlotAt(11.9f));
        Assert.Equal(1, bank.SlotAt(12f));
        Assert.Equal(4, bank.SlotAt(19.5f));
        Assert.Equal(0, bank.SlotAt(2f));               // clamped to the bank
        Assert.Equal(4, bank.SlotAt(40f));
        Assert.Equal(15f, bank.SlotCenterX(2));
    }

    [Fact]
    public void Bank_Request_RollsOnlyTheCarriagesBetween_AndArrives()
    {
        var bank = new ShelfBank(Bank(gap: 4));
        Assert.False(bank.Request(4));                  // already open there
        Assert.False(bank.Moving);

        Assert.True(bank.Request(1));
        Assert.True(bank.Moving);
        Assert.Equal(1, bank.Gap);
        Assert.False(bank.Update(0.25f));               // half a tile at 2 tiles/s
        Assert.Equal(10f, bank.CarriageX(0));           // west of the new gap: stays
        Assert.Equal(12.5f, bank.CarriageX(1));         // the rest roll east
        Assert.Equal(16.5f, bank.CarriageX(3));

        var arrivals = 0;
        for (var i = 0; i < 100; i++)
            arrivals += bank.Update(0.1f) ? 1 : 0;
        Assert.Equal(1, arrivals);                      // true once, on the frame they all arrive
        Assert.False(bank.Moving);
        Assert.Equal(new[] { 10f, 14f, 16f, 18f }, Enumerable.Range(0, 4).Select(bank.CarriageX));
        Assert.False(bank.Solid(13f, 8f));              // the new aisle is open
        Assert.True(bank.Solid(19f, 8f));               // the old one is shut

        Assert.False(bank.Update(1f));                  // nothing to do
    }

    [Fact]
    public void Bank_Overlapping_FindsTheCarriageThatSqueezesYou()
    {
        var bank = new ShelfBank(Bank(gap: 2));
        Assert.Equal(-1, bank.Overlapping(14.5f, 7f, 15.5f, 8f));    // standing in the open aisle
        bank.Request(0);
        bank.Update(0.6f);                                            // carriage 1 rolls east into the old aisle
        Assert.Equal(1, bank.Overlapping(14.5f, 7f, 15.5f, 8f));
        Assert.Equal(-1, bank.Overlapping(14.5f, 11f, 15.5f, 12f));   // safe in the cross-aisle
        Assert.Equal(-1, bank.Overlapping(14.5f, 4f, 15.5f, 5f));     // ...and north of the rails
        Settle(bank);
        Assert.Equal(1, bank.Overlapping(14.5f, 7f, 15.5f, 8f));
    }

    [Fact]
    public void Bank_ClampsTheStartGap()
    {
        var bank = new ShelfBank(Bank(gap: 99));
        Assert.Equal(4, bank.Gap);
        Assert.False(bank.Request(77));                 // clamps to 4, which is open already
    }

    [Fact]
    public void Operator_Buzzes_ThenRolls_NeverTheOpenAisle()
    {
        var bank = new ShelfBank(Bank(gap: 4));
        var op = new StacksOperator(Op(every: 5f, warn: 2f), seed: 7);
        var goes = 0;
        for (var round = 0; round < 40; round++)
        {
            var before = bank.Gap;
            var ev = StacksOperatorEvent.None;
            var t = 0f;
            while (ev != StacksOperatorEvent.Warn)
            {
                ev = op.Update(0.1f, bank, working: true);
                t += 0.1f;
                Assert.True(t < 6f, "the operator waits its interval, then buzzes");
            }

            Assert.NotNull(op.Pending);
            Assert.NotEqual(before, op.Pending!.Value);
            Assert.InRange(op.Pending.Value, 0, bank.Def.Slots - 1);
            Assert.Equal(2f, op.WarnLeft, 0.001f);
            var pending = op.Pending.Value;
            Assert.False(bank.Moving);                  // the buzzer sounds first; nothing moves yet

            var warned = 0f;
            while (ev != StacksOperatorEvent.Go)
            {
                ev = op.Update(0.1f, bank, working: true);
                warned += 0.1f;
            }

            Assert.InRange(warned, 1.9f, 2.2f);
            Assert.Null(op.Pending);
            Assert.True(bank.Moving);
            Assert.Equal(pending, bank.Gap);
            Settle(bank);
            goes++;
        }

        Assert.Equal(40, goes);
    }

    [Fact]
    public void Operator_DoesNothingWhileTheShelvesMove()
    {
        var bank = new ShelfBank(Bank(speed: 0.1f));
        var op = new StacksOperator(Op(every: 1f, warn: 0.5f), seed: 1);
        bank.Request(0);
        for (var i = 0; i < 50; i++)
            Assert.Equal(StacksOperatorEvent.None, op.Update(0.1f, bank, working: true));
    }

    [Fact]
    public void Operator_WhenNotWorking_DropsTheBuzzer_AndWaitsAgain()
    {
        var bank = new ShelfBank(Bank());
        var op = new StacksOperator(Op(every: 4f, warn: 3f), seed: 3);
        while (op.Update(0.1f, bank, working: true) != StacksOperatorEvent.Warn) { }
        Assert.NotNull(op.Pending);

        Assert.Equal(StacksOperatorEvent.None, op.Update(0.1f, bank, working: false));
        Assert.Null(op.Pending);
        Assert.Equal(0f, op.WarnLeft);
        for (var i = 0; i < 100; i++)
            Assert.Equal(StacksOperatorEvent.None, op.Update(0.1f, bank, working: false));
        Assert.False(bank.Moving);

        // back at the panel: at least half an interval before he buzzes again
        for (var i = 0; i < 19; i++)
            Assert.Equal(StacksOperatorEvent.None, op.Update(0.1f, bank, working: true));
    }

    [Fact]
    public void Catalog_Parses_AndFindsByMap()
    {
        const string json = """
            { "stacks": [ { "id": "a", "map": "Lib", "x": 3, "y": 4, "carriages": 5, "width": 2, "depth": 7, "gap": 2,
              "speed": 3, "sprite": "c_", "squeezeDamage": 11, "noise": 6,
              "operator": { "npc": "grad", "every": [10, 20], "warn": 2.5, "when": { "flag": "go" } } },
              { "id": "b", "map": "other", "x": 0, "y": 0, "carriages": 1 } ] }
            """;
        var cat = StacksCatalog.Parse(json, "test");
        Assert.Equal(2, cat.All.Count);
        var a = cat.ForMap("lib")!;
        Assert.Equal(("a", 3, 4, 5, 2, 7, 2), (a.Id, a.X, a.Y, a.Carriages, a.Width, a.Depth, a.StartGap));
        Assert.Equal((3f, "c_", 11, 6f), (a.Speed, a.SpritePrefix, a.SqueezeDamage, a.NoiseRadius));
        Assert.Equal(("grad", 10f, 20f, 2.5f), (a.Operator!.Npc, a.Operator.EveryMin, a.Operator.EveryMax, a.Operator.Warn));
        Assert.Null(cat.ForMap("nowhere"));
        Assert.Null(cat.ForMap("other")!.Operator);
    }

    [Fact]
    public void Bank_ShutAisleTo_NamesTheAisleYouHaveToCrank()
    {
        var bank = new ShelfBank(Bank(gap: 2));                   // aisle 2 (x 14..16) is open
        Assert.Null(bank.ShutAisleTo(15f, 6f));                  // open already: walk straight in
        Assert.Equal(0, bank.ShutAisleTo(11f, 6f));
        Assert.Equal(4, bank.ShutAisleTo(19.5f, 5f));
        Assert.Null(bank.ShutAisleTo(13f, 11f));                 // the cross-aisle isn't behind the shelves
        Assert.Null(bank.ShutAisleTo(9f, 6f));                   // nor is anything west of the bank

        bank.Request(0);                                         // opening counts as open
        Assert.Null(bank.ShutAisleTo(11f, 6f));
        Assert.Equal(2, bank.ShutAisleTo(15f, 6f));
    }

    [Fact]
    public void Content_WalterStacks_MatchTheMapAndHaveTheirCarriages()
    {
        var stacks = StacksCatalog.LoadFromFile(Path.Combine(Content, "data", "stacks.json"));
        var walter = stacks.ForMap("interior_walter_3");
        Assert.NotNull(walter);
        Assert.True(File.Exists(Path.Combine(Content, "maps", $"{walter!.Map}.json")));
        for (var i = 0; i < walter.Carriages; i++)
            Assert.True(File.Exists(Path.Combine(Content, "props", $"{walter.SpritePrefix}{i}.prop.json")), $"carriage {i}");

        // the bank sits where tools/artgen/maps_walter.py leaves floor for it (BANK_X, BANK_Y, BANK_SLOTS, BANK_DEPTH)
        Assert.Equal((8, 10, 10, 8), (walter.X, walter.Y, walter.Slots, walter.Depth));
        // the three vents in Room 3's glass are at the north tips of slots 4, 6 and 8: Room 3 is listened to there
        var casing = CasingCatalog.LoadFromFile(Path.Combine(Content, "data", "casing.json")).All
            .Single(c => c.Id == "walter_listening");
        var bank = new ShelfBank(walter);
        Assert.Equal(new[] { 4, 6, 8 }, casing.Notes.Select(n => bank.SlotAt(n.X + 0.5f)).ToArray());
        Assert.All(casing.Notes, n => Assert.InRange(n.Y, walter.Y, walter.Y + 1f));

        var op = walter.Operator!;
        Assert.Contains($"\"{op.Npc}\"", File.ReadAllText(Path.Combine(Content, "data", "npcs.json")));
    }
}
