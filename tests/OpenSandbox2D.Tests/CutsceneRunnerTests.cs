using OpenSandbox2D.Cutscene;

namespace OpenSandbox2D.Tests;

public class CutsceneRunnerTests
{
    [Fact]
    public void SequenceAndParallel_RunTogetherAndFinishCleanly()
    {
        var script = new CutsceneScript("test_par", new CutsceneStep[]
        {
            new SpawnPropStep("box", "train_coach", 10f, 5f),
            new ParallelStep(new CutsceneStep[]
            {
                new MovePropStep("box", 20f, 5f, 1.0f, CutsceneEase.Linear),
                new SequenceStep(new CutsceneStep[]
                {
                    new WaitStep(0.5f),
                    new PlaySfxStep("train_horn")
                })
            }),
            new SetFlagStep("done_flag")
        });

        var runner = new CutsceneRunner();
        runner.Start(script);
        Assert.True(runner.Active);

        // At 0.4s: prop is ~40% across, horn hasn't fired yet.
        runner.AdvanceFixed(0.4f);
        Assert.Single(runner.Props);
        Assert.InRange(runner.Props[0].TileX, 13.5f, 14.5f);
        Assert.Empty(runner.DrainEvents());

        // At 0.6s: horn has fired, move still running.
        runner.AdvanceFixed(0.2f);
        var midEvents = runner.DrainEvents();
        Assert.Contains(midEvents, e => e is CutsceneSfxEvent { SfxId: "train_horn" });
        Assert.True(runner.Active);

        // Finish remaining 0.5s: flag emitted and runner cleaned up.
        runner.AdvanceFixed(0.5f);
        Assert.False(runner.Active);
        Assert.True(runner.Finished);
        Assert.Empty(runner.Props);
        Assert.Contains(runner.DrainEvents(), e => e is CutsceneFlagEvent { Flag: "done_flag", Value: true });
    }

    [Fact]
    public void SayStep_UsesFallbackWhenSpeakerIsDead()
    {
        var script = new CutsceneScript("dead_fallback", new CutsceneStep[]
        {
            new SayStep(
                "gruzin",
                "Notary Gruzin",
                "Your uncle left a spoon.",
                Portrait: "gruzin_neutral",
                FallbackSpeakerId: "boris",
                FallbackSpeakerName: "Clerk Boris",
                FallbackTextEn: "I am reading from a photocopy.")
        });

        var runner = new CutsceneRunner { IsNpcDead = id => id == "gruzin" };
        runner.Start(script);
        runner.Advance(0.016f);

        Assert.NotNull(runner.ActiveLine);
        Assert.Equal("boris", runner.ActiveLine!.SpeakerId);
        Assert.Equal("Clerk Boris", runner.ActiveLine.SpeakerName);
        Assert.Equal("I am reading from a photocopy.", runner.ActiveLine.TextEn);

        // Confirm advances past the line and finishes the cutscene.
        runner.Advance(0.016f, confirmPressed: true);
        Assert.Null(runner.ActiveLine);
        Assert.True(runner.Finished);
    }

    [Fact]
    public void Skip_AppliesFinalMapFlagsItemsAndPlayerDestination()
    {
        var script = new CutsceneScript("skippable", new CutsceneStep[]
        {
            new LoadMapStep("town_center", 10, 10, HidePlayer: true),
            new WaitStep(2.0f),
            new LoadMapStep("beach", 24, 9, HidePlayer: true),
            new SetFlagStep("arrived_beach"),
            new GiveItemStep("ticket_stub", 1),
            new HidePlayerStep(false),
            new MovePlayerStep(24f, 9f, 0.5f, "south", FromTileX: 24f, FromTileY: 7.25f)
        });

        var runner = new CutsceneRunner();
        runner.Start(script);
        runner.Advance(0.1f);
        runner.DrainEvents(); // discard initial town_center load

        runner.Advance(0.016f, skipPressed: true);
        Assert.True(runner.Finished);
        Assert.True(runner.Skipped);
        Assert.False(runner.PlayerHidden);
        Assert.Equal(0f, runner.FadeAlpha);

        var events = runner.DrainEvents();
        Assert.Contains(events, e => e is CutsceneMapEvent { MapId: "beach", SpawnX: 24, SpawnY: 9 });
        Assert.Contains(events, e => e is CutsceneFlagEvent { Flag: "arrived_beach", Value: true });
        Assert.Contains(events, e => e is CutsceneItemEvent { ItemId: "ticket_stub", Count: 1 });
        Assert.Contains(events, e => e is CutscenePlayerMoveEvent { TileX: 24f, TileY: 9f, Moving: false });
    }

    [Fact]
    public void CutsceneLoader_LoadsThePrologue()
    {
        var repo = FindRepoRoot();
        var catalog = CutsceneCatalog.LoadFromDirectory(Path.Combine(repo, "content", "cutscenes"));
        Assert.True(catalog.TryGet("prologue", out var script));
        Assert.Contains(script.Steps, s => s is LoadMapStep { MapId: "set_breakdown" });
        Assert.Contains(script.Steps, s => s is SetFlagStep { Flag: "prologue_done", Value: true });
        Assert.True(catalog.TryGet("the_reading", out var reading));
        Assert.Contains(reading.Steps, s => s is SayStep { SpeakerId: "notary_gruzin", FallbackTextEn: not null });
    }

    internal static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) &&
                Directory.Exists(Path.Combine(dir.FullName, "content", "cutscenes")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root with content/cutscenes not found.");
    }
}
