using OpenSandbox2D.Dialogue;
using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Tests;

public class DialogueRunnerTests
{
    private const string NinaJson = """
        {
          "id": "nina_intro",
          "character": "babushka_nina",
          "start": "greet",
          "nodes": {
            "greet": {
              "portrait": "neutral",
              "ru": "Ты опять без хлеба пришёл?",
              "en": "You came without bread again?",
              "choices": [
                {
                  "ru": "Вот, держи.",
                  "en": "Here you go.",
                  "requires": { "item": "bread" },
                  "effects": [{ "takeItem": "bread" }, { "setFlag": "fed_nina" }],
                  "next": "thanks"
                },
                {
                  "ru": "До свидания.",
                  "en": "Goodbye.",
                  "next": null
                }
              ]
            },
            "thanks": {
              "portrait": "happy",
              "ru": "Добрый мальчик.",
              "en": "Good boy.",
              "choices": [
                { "ru": "Пока.", "en": "Bye.", "next": null }
              ]
            }
          }
        }
        """;

    [Fact]
    public void NotFlag_AndNotItem_HideAChoice()
    {
        var graph = DialogueLoader.LoadFromJson("""
            { "id": "t", "start": "a", "nodes": { "a": { "en": "Hi.", "choices": [
              { "en": "Hand it in.", "requires": { "item": "valve", "notFlag": "valve_fitted" }, "effects": [{ "setFlag": "valve_fitted" }] },
              { "en": "Lend me a wrench.", "requires": { "notItem": "wrench" } },
              { "en": "Bye." } ] } } }
            """);
        var inv = new Inventory();
        var ctx = new PlayerDialogueContext(inv);
        var runner = new DialogueRunner();
        runner.Start(graph, ctx);
        Assert.Equal(new[] { "Lend me a wrench.", "Bye." }, runner.VisibleChoices.Select(c => c.En));

        inv.Give("valve");
        inv.Give("wrench");
        Assert.Equal(new[] { "Hand it in.", "Bye." }, runner.VisibleChoices.Select(c => c.En));

        ctx.SetFlag("valve_fitted");
        Assert.Equal(new[] { "Bye." }, runner.VisibleChoices.Select(c => c.En));
    }

    [Fact]
    public void GatedChoice_HiddenWithoutBread()
    {
        var graph = DialogueLoader.LoadFromJson(NinaJson);
        var inv = new Inventory();
        var ctx = new PlayerDialogueContext(inv);
        var runner = new DialogueRunner();
        runner.Start(graph, ctx);

        Assert.Single(runner.VisibleChoices);
        Assert.Equal("Goodbye.", runner.VisibleChoices[0].En);
    }

    [Fact]
    public void GatedChoice_VisibleWithBread_AndTakesItem()
    {
        var graph = DialogueLoader.LoadFromJson(NinaJson);
        var inv = new Inventory();
        inv.Give("bread");
        var ctx = new PlayerDialogueContext(inv);
        var runner = new DialogueRunner();
        runner.Start(graph, ctx);

        Assert.Equal(2, runner.VisibleChoices.Count);
        runner.Choose(0);

        Assert.Equal(0, inv.GetCount("bread"));
        Assert.True(ctx.HasFlag("fed_nina"));
        Assert.Equal("Добрый мальчик.", runner.CurrentNode!.Ru);
        Assert.StartsWith("Добрый", runner.CurrentNode.Ru);
    }

    [Fact]
    public void MissingTranslation_Throws()
    {
        var json = """
            {
              "id": "bad",
              "start": "a",
              "nodes": { "a": { "ru": "Привет", "en": "" } }
            }
            """;
        Assert.Throws<InvalidDataException>(() => DialogueLoader.LoadFromJson(json));
    }

    [Fact]
    public void ContentDialogue_AllFilesLoad_AndNextNodesExist()
    {
        var dir = Path.Combine(FindRepoRoot(), "content", "dialogue");
        var files = Directory.GetFiles(dir, "*.json");
        Assert.True(files.Length >= 6, $"Expected at least 6 dialogue files, found {files.Length}");

        foreach (var path in files)
        {
            var graph = DialogueLoader.LoadFromFile(path);
            Assert.False(string.IsNullOrWhiteSpace(graph.Id), path);
            Assert.Contains(graph.Start, graph.Nodes.Keys);

            foreach (var (nodeId, node) in graph.Nodes)
            {
                Assert.False(string.IsNullOrWhiteSpace(node.En), $"{path}:{nodeId}");
                foreach (var choice in node.Choices)
                {
                    Assert.False(string.IsNullOrWhiteSpace(choice.En), $"{path}:{nodeId}:choice");
                    if (string.IsNullOrEmpty(choice.Next))
                        continue;
                    Assert.True(
                        graph.Nodes.ContainsKey(choice.Next),
                        $"{path}:{nodeId} -> missing next '{choice.Next}'");
                }
            }
        }
    }

    [Fact]
    public void SergeiWrenchQuest_TakesItemAndSetsFlag()
    {
        var path = Path.Combine(FindRepoRoot(), "content", "dialogue", "mechanic_sergei.json");
        var graph = DialogueLoader.LoadFromFile(path);
        var inv = new Inventory();
        inv.Give("wrench");
        var ctx = new PlayerDialogueContext(inv);
        var runner = new DialogueRunner();
        runner.Start(graph, ctx);

        var deliver = runner.VisibleChoices.First(c => c.En.Contains("brought a wrench", StringComparison.OrdinalIgnoreCase));
        var index = runner.VisibleChoices.ToList().IndexOf(deliver);
        runner.Choose(index);

        Assert.Equal(0, inv.GetCount("wrench"));
        Assert.True(ctx.HasFlag("helped_sergei"));
        Assert.Contains("coin", runner.CurrentNode!.En, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HopsteinJob_CoinUpFront_ThenDeliverOrOpenOnce()
    {
        var path = Path.Combine(FindRepoRoot(), "content", "dialogue", "epstein_island.json");
        var graph = DialogueLoader.LoadFromFile(path);
        var inv = new Inventory();
        var ctx = new PlayerDialogueContext(inv);
        var runner = new DialogueRunner();
        runner.Start(graph, ctx);

        Assert.DoesNotContain(runner.VisibleChoices, c => c.En.Contains("left it", StringComparison.OrdinalIgnoreCase));

        Choose(runner, "What can you help with?");
        Choose(runner, "I'm interested.");
        Assert.True(ctx.HasFlag("epstein_pitch"));
        Choose(runner, "About that job.");
        Choose(runner, "How much?");
        Choose(runner, "I'll take the coin.");

        Assert.True(ctx.HasFlag("epstein_job_active"));
        Assert.Equal(1, inv.GetCount("coin"));
        Assert.Equal(1, inv.GetCount("sealed_parcel"));
        Assert.Contains("kiosk", runner.CurrentNode!.En, StringComparison.OrdinalIgnoreCase);

        runner.Stop();
        runner.Start(graph, ctx);
        Choose(runner, "I left it where you said.");
        Assert.Equal(0, inv.GetCount("sealed_parcel"));
        Assert.Equal(2, inv.GetCount("coin"));
        Assert.True(ctx.HasFlag("epstein_job_complete"));
        Assert.Contains("second coin", runner.CurrentNode!.En, StringComparison.OrdinalIgnoreCase);

        runner.Stop();
        runner.Start(graph, ctx);
        Assert.DoesNotContain(runner.VisibleChoices, c => c.En.Contains("opened it", StringComparison.OrdinalIgnoreCase));

        inv.Give("sealed_parcel");
        runner.Stop();
        runner.Start(graph, ctx);
        Choose(runner, "I opened it.");
        Assert.Equal(0, inv.GetCount("sealed_parcel"));
        Assert.Equal(2, inv.GetCount("coin"));
        Assert.True(ctx.HasFlag("epstein_job_failed"));
    }

    private static void Choose(DialogueRunner runner, string contains)
    {
        var choices = runner.VisibleChoices.ToList();
        var index = choices.FindIndex(c => c.En.Contains(contains, StringComparison.OrdinalIgnoreCase));
        Assert.True(index >= 0, $"Missing choice '{contains}'. Have: {string.Join(" | ", choices.Select(c => c.En))}");
        runner.Choose(index);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not find repo root from test base directory.");
    }
}
