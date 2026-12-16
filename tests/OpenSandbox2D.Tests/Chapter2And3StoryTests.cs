using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Dialogue;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Factory;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Story;
using OpenSandbox2D.Travel;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class Chapter2And3StoryTests
{
    private sealed class FakeState : IStoryState
    {
        public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Items { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Dead { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string MapId { get; set; } = "town_center";
        public int Day { get; set; } = 1;
        public float Hour { get; set; } = 10f;

        public bool HasFlag(string flag) => Flags.Contains(flag);
        public void SetFlag(string flag) => Flags.Add(flag);
        public void ClearFlag(string flag) => Flags.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => Items.TryGetValue(itemId, out var n) && n >= minCount;
        public bool IsNpcDead(string npcId) => Dead.Contains(npcId);
    }

    [Fact]
    public void Dialogue_CashAndMapConditionsAndTakeCashWork()
    {
        var repo = CutsceneRunnerTests.FindRepoRoot();
        var items = ItemCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "items.json"));
        var inv = new Inventory(id => items.GetOrFallback(id).MaxStack);
        var wallet = new Wallet(0);
        var map = "pressworks";
        var ctx = new PlayerDialogueContext(inv, wallet, () => map);
        ctx.SetFlag("out_of_coal_seen");

        var tamara = DialogueLoader.LoadFromFile(Path.Combine(repo, "content", "dialogue", "foreman_tamara.json"));
        var runner = new DialogueRunner();
        runner.Start(tamara, ctx);

        // At 0 lei, Tamara offers the coal dialog and only the "don't have 40 lei" option is visible.
        var coalIdx = runner.VisibleChoices.ToList().FindIndex(c => c.En.Contains("coal", StringComparison.OrdinalIgnoreCase));
        Assert.True(coalIdx >= 0);
        runner.Choose(coalIdx);
        Assert.Contains(runner.VisibleChoices, c => c.En.Contains("don't have 40", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(runner.VisibleChoices, c => c.En.Contains("Here's 40 lei", StringComparison.OrdinalIgnoreCase));

        // Give 40 lei from first sorting shift -> now player can buy the coal sack and ends up broke (0 lei).
        wallet.Add(40);
        runner.Stop();
        runner.Start(tamara, ctx);
        runner.Choose(runner.VisibleChoices.ToList().FindIndex(c => c.En.Contains("coal", StringComparison.OrdinalIgnoreCase)));
        var buyIdx = runner.VisibleChoices.ToList().FindIndex(c => c.En.Contains("Here's 40 lei", StringComparison.OrdinalIgnoreCase));
        Assert.True(buyIdx >= 0);
        runner.Choose(buyIdx);

        Assert.Equal(0, wallet.Balance);
        Assert.True(ctx.HasItem("coal_sack"));
        Assert.True(ctx.HasFlag("coal_bought"));

        // Map condition check on Peter at beach
        ctx.SetFlag("aquarium_defense_done");
        var peter = DialogueLoader.LoadFromFile(Path.Combine(repo, "content", "dialogue", "receptionist_peter.json"));
        map = "town_center";
        runner.Start(peter, ctx);
        Assert.DoesNotContain(runner.VisibleChoices, c => c.En.Contains("Ready to fish", StringComparison.OrdinalIgnoreCase));

        map = "beach";
        runner.Start(peter, ctx);
        Assert.Contains(runner.VisibleChoices, c => c.En.Contains("Ready to fish", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void FactoryJob_StoryMinimumPayGuarantees40LeiForCoalShift()
    {
        var repo = CutsceneRunnerTests.FindRepoRoot();
        var config = FactoryConfig.LoadFromFile(Path.Combine(repo, "content", "data", "factory.json"));
        var job = new FactoryJob(config, new Random(1)) { StoryMinimumPay = () => 40 };
        var wallet = new Wallet(0);

        var shift = job.StartShift();
        // Even if the player does nothing and the clock runs out, the story intro shift pays 40 lei flat.
        for (var i = 0; i < 60 * 120 && shift.Phase != ShiftPhase.Over; i++)
            shift.Update(1f / 60f);

        var ledger = job.Settle(shift, wallet);
        Assert.NotNull(ledger);
        Assert.True(ledger!.Total >= 40, $"Expected at least 40 lei, got {ledger.Total}");
        Assert.Equal(ledger.Total, wallet.Balance);
    }

    [Fact]
    public void Content_Chapter2And3_PlayThroughEndToEndToMoscowExpress()
    {
        var repo = CutsceneRunnerTests.FindRepoRoot();
        var storyDir = Path.Combine(repo, "content", "story");
        var story = StoryLoader.LoadFromDirectory(storyDir);
        var cutscenes = CutsceneCatalog.LoadFromDirectory(Path.Combine(repo, "content", "cutscenes"));
        var stations = StationCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "stations.json"));
        var npcs = NpcCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "npcs.json"));

        var s = new FakeState { MapId = "town_center" };
        s.SetFlag("prologue_done");
        s.SetFlag("reading_done");
        s.SetFlag("apartment_14_seen");
        s.SetFlag("mission_fix_the_640_done");
        s.SetFlag("first_departure_done");

        // Helper: run a cutscene's skip-effects (flags + items + final map) just like the runtime does.
        void RunBeatCutscene(string expectedBeatId)
        {
            var beat = story.NextBeat(s, out _);
            Assert.NotNull(beat);
            Assert.Equal(expectedBeatId, beat!.Id);
            Assert.NotNull(beat.Cutscene);
            Assert.True(cutscenes.TryGet(beat.Cutscene!, out var script));
            var runner = new CutsceneRunner();
            runner.Start(script);
            runner.Skip();
            foreach (var ev in runner.DrainEvents())
            {
                switch (ev)
                {
                    case CutsceneFlagEvent f:
                        if (f.Value) s.SetFlag(f.Flag);
                        else s.ClearFlag(f.Flag);
                        break;
                    case CutsceneItemEvent it:
                        s.Items[it.ItemId] = s.Items.GetValueOrDefault(it.ItemId) + it.Count;
                        break;
                    case CutsceneMapEvent m:
                        s.MapId = m.MapId;
                        break;
                }
            }

            story.Update(s);
        }

        // 1. Out of Coal -> lands at pressworks, starts Money for Coal
        RunBeatCutscene("out_of_coal");
        Assert.Equal("pressworks", s.MapId);
        Assert.True(StoryDirector.IsActive(story.Find("money_for_coal")!, s));

        // Conditional schedules place Pavel on pressworks_platform and Tamara in pressworks yard at any hour
        var pavel = npcs.Single(n => n.Id == "conductor_pavel");
        Assert.True(ScheduleResolver.TryResolve(pavel.Schedule, 2f, out var pavelBlock, s));
        Assert.Equal("pressworks_platform", pavelBlock.PlaceId);

        // 2. Work sorting shift, buy coal, hand coal to Pavel -> coal_and_hinge
        s.SetFlag("first_shift_done");
        s.SetFlag("coal_bought");
        s.SetFlag("coal_handed_pavel");
        story.Update(s);
        RunBeatCutscene("coal_and_hinge");

        Assert.True(s.HasFlag("train_finalized"));
        Assert.True(s.HasFlag("peter_aquarium_invited"));
        Assert.True(StoryDirector.IsDone(story.Find("money_for_coal")!, s));
        Assert.True(StoryDirector.IsActive(story.Find("aquarium_date")!, s));

        // 3. Enter aquarium -> aquarium_glass_tap shatters Exhibit 7 and queues #PROTECTPETER
        s.MapId = "interior_aquarium";
        Assert.Equal("kiosk_open", story.NextBeat(s, out _)!.Id);
        RunBeatCutscene("aquarium_glass_tap");
        Assert.True(s.HasFlag("aquarium_glass_broken"));
        Assert.True(s.HasFlag("aquarium_battle_pending"));

        // 4. Defend Peter through waves -> aquarium_aftermath opens fish buyer + Fishing with Peter
        s.SetFlag("aquarium_waves_cleared");
        s.ClearFlag("aquarium_battle_pending");
        RunBeatCutscene("aquarium_aftermath");
        Assert.True(s.HasFlag("aquarium_defense_done"));
        Assert.True(s.HasFlag("aquarium_fish_buyer_open"));
        Assert.True(StoryDirector.IsDone(story.Find("aquarium_date")!, s));
        Assert.True(StoryDirector.IsActive(story.Find("fishing_with_peter")!, s));

        // Peter's conditional schedule puts him on the beach pier!
        var peter = npcs.Single(n => n.Id == "receptionist_peter");
        Assert.True(ScheduleResolver.TryResolve(peter.Schedule, 23f, out var peterBeachBlock, s));
        Assert.Equal("beach_shore", peterBeachBlock.PlaceId);

        // 5. Meet Peter on beach -> beach_fishing_intro -> catch 3 fish -> beach_three_fish
        s.MapId = "beach";
        s.SetFlag("beach_fishing_talked");
        RunBeatCutscene("beach_fishing_intro");
        Assert.True(s.HasFlag("beach_fishing_intro_done"));

        s.SetFlag("beach_fish_caught_3");
        RunBeatCutscene("beach_three_fish");
        Assert.True(s.HasFlag("beach_three_fish_seen"));

        // 6. Sell fish at aquarium desk -> fifty_dollars_short
        s.MapId = "interior_aquarium";
        s.SetFlag("fish_sold_aquarium");
        RunBeatCutscene("fifty_dollars_short");
        Assert.True(s.HasFlag("fifty_dollars_short_seen"));

        // Gruzin and Boris wait at Administration even late at night
        var gruzin = npcs.Single(n => n.Id == "notary_gruzin");
        Assert.True(ScheduleResolver.TryResolve(gruzin.Schedule, 22f, out var gruzinBlock, s));
        Assert.Equal("office", gruzinBlock.PlaceId);

        // 7. Ask Gruzin about the rest of Grisha's will -> the_cutoff_will unlocks Moscow Express!
        s.MapId = "interior_admin";
        s.SetFlag("asked_gruzin_will");
        RunBeatCutscene("the_cutoff_will");

        Assert.True(s.HasFlag("will_moscow_discovered"));
        Assert.True(s.HasItem("moscow_registry_slip"));
        Assert.True(StoryDirector.IsDone(story.Find("fishing_with_peter")!, s));

        // Moscow Express is now open from the Terminus!
        var moscowDests = stations.DestinationsFrom("terminus", line => line.Requires.Evaluate(s), st => st.Requires.Evaluate(s));
        Assert.Contains(moscowDests, d => d.Id == "moscow");
    }
}
