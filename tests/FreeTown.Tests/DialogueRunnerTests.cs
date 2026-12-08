using FreeTown.Dialogue;
using FreeTown.Economy;

namespace FreeTown.Tests;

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
}
