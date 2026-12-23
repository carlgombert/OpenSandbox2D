using System.Text.Json;
using OpenSandbox2D.Combat.Encounters;
using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Dialogue;
using OpenSandbox2D.Minigames;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.Tests;

/// <summary>
/// Cross-file checks for the story content: every id a file names (sprite, sound, weapon, item, npc, dialogue node,
/// minigame, prop) exists, so a typo fails here instead of silently doing nothing in a playtest.
/// </summary>
public sealed class EndgameContentTests
{
    private static readonly string Content = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");

    private static HashSet<string> Items()
    {
        var items = Ids("items.json");
        items.UnionWith(Ids("furniture.json", "items"));
        return items;
    }

    private static HashSet<string> Ids(string file, string? arrayKey = null)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Content, "data", file)));
        var arr = arrayKey is null ? doc.RootElement : doc.RootElement.GetProperty(arrayKey);
        return arr.EnumerateArray().Select(e => e.GetProperty("id").GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static bool Character(string id) => File.Exists(Path.Combine(Content, "sprites", $"{id}.character.json"));
    private static bool Prop(string id) => File.Exists(Path.Combine(Content, "props", $"{id}.prop.json"));
    private static bool Icon(string item) => File.Exists(Path.Combine(Content, "icons", $"icon_{item}.sprite.json"));

    [Fact]
    public void Content_DialoguesResolve()
    {
        var items = Items();
        var problems = new List<string>();
        foreach (var path in Directory.GetFiles(Path.Combine(Content, "dialogue"), "*.json"))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            DialogueGraph g;
            try
            {
                g = DialogueLoader.LoadFromFile(path);
            }
            catch (Exception ex)
            {
                problems.Add($"{name}: {ex.Message}");
                continue;
            }

            if (!g.Nodes.ContainsKey(g.Start))
                problems.Add($"{name}: start node {g.Start}");
            foreach (var s in g.Starts.Where(s => !g.Nodes.ContainsKey(s.Node)))
                problems.Add($"{name}: conditional start {s.Node}");
            foreach (var (key, node) in g.Nodes)
            {
                foreach (var c in node.Choices)
                {
                    if (c.Next is { } next && !g.Nodes.ContainsKey(next))
                        problems.Add($"{name}.{key}: next {next}");
                    foreach (var it in new[] { c.Requires?.Item, c.Requires?.NotItem }.Concat(c.Effects.SelectMany(e => new[] { e.GiveItem, e.TakeItem })))
                    {
                        if (it is not null && !items.Contains(it))
                            problems.Add($"{name}.{key}: item {it}");
                    }
                }
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void Content_CutsceneSoundsAndPropsResolve()
    {
        var sfx = Ids("sfx.json");
        var cutscenes = CutsceneCatalog.LoadFromDirectory(Path.Combine(Content, "cutscenes"));
        var problems = new List<string>();
        foreach (var (id, script) in cutscenes.All)
        {
            foreach (var step in Flatten(script.Steps))
            {
                switch (step)
                {
                    case PlaySfxStep s when !sfx.Contains(s.SfxId):
                        problems.Add($"{id}: sfx {s.SfxId}");
                        break;
                    case SpawnPropStep p when !Prop(p.SpriteId) && !File.Exists(Path.Combine(Content, "sprites", $"{p.SpriteId}.sprite.json")):
                        problems.Add($"{id}: prop {p.SpriteId}");
                        break;
                }
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void Content_EncountersCasingPresenceResolve()
    {
        var weapons = Ids("weapons.json");
        var npcs = Ids("npcs.json");
        var problems = new List<string>();
        var encounters = EncounterCatalog.LoadFromFile(Path.Combine(Content, "data", "encounters.json"));
        foreach (var e in encounters.All)
        {
            if (!File.Exists(Path.Combine(Content, "maps", $"{e.Map}.json")))
                problems.Add($"encounter {e.Id}: map {e.Map}");
            foreach (var m in e.Groups.SelectMany(g => g.Members))
            {
                if (!Character(m.Sprite)) problems.Add($"encounter {e.Id}: sprite {m.Sprite}");
                if (!weapons.Contains(m.Weapon)) problems.Add($"encounter {e.Id}: weapon {m.Weapon}");
                // health is granular now (a pistol round does 28): single-digit hp is the old scale, a one-hit kill
                if (m.Hp < 30) problems.Add($"encounter {e.Id}: {m.NameEn} hp {m.Hp} is on the old health scale");
            }

            foreach (var a in e.Allies)
            {
                if (!Character(a.Sprite)) problems.Add($"encounter {e.Id}: ally sprite {a.Sprite}");
                if (!weapons.Contains(a.Weapon)) problems.Add($"encounter {e.Id}: ally weapon {a.Weapon}");
            }
        }

        foreach (var c in CasingCatalog.LoadFromFile(Path.Combine(Content, "data", "casing.json")).All)
        {
            foreach (var s in c.Sentries.Where(s => s.Npc is not null && !npcs.Contains(s.Npc)))
                problems.Add($"casing {c.Id}: npc {s.Npc}");
        }

        using var presence = JsonDocument.Parse(File.ReadAllText(Path.Combine(Content, "story", "presence.json")));
        foreach (var p in presence.RootElement.GetProperty("presence").EnumerateArray())
        {
            var npc = p.GetProperty("npc").GetString()!;
            if (!npcs.Contains(npc))
                problems.Add($"presence: npc {npc}");
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void Content_StoryEffectsResolve_MinigamesItemsIcons()
    {
        var items = Items();
        var minigames = MinigameCatalog.Merge(
            MinigameCatalog.LoadFromFile(Path.Combine(Content, "data", "minigames.json")),
            MinigameCatalog.LoadFromFile(Path.Combine(Content, "data", "business", "minigames.json")));
        var safes = SafeCatalog.LoadFromFile(Path.Combine(Content, "data", "safes.json"));
        var storyDir = Path.Combine(Content, "story");
        var story = StoryLoader.LoadFromDirectory(storyDir);
        var world = StoryWorld.LoadFromDirectory(storyDir);
        var encounters = EncounterCatalog.LoadFromFile(Path.Combine(Content, "data", "encounters.json"));
        var casing = CasingCatalog.LoadFromFile(Path.Combine(Content, "data", "casing.json"));
        var cutscenes = CutsceneCatalog.LoadFromDirectory(Path.Combine(Content, "cutscenes"));
        var known = new[] { "keypad", "queue" }.Concat(KnownKinds).ToHashSet();

        var all = new List<(string Ctx, StoryEffect Effect)>();
        all.AddRange(world.Spots.SelectMany(s => s.Effects.Select(e => ($"spot {s.Id}", e))));
        all.AddRange(story.Beats.SelectMany(b => b.Effects.Select(e => ($"beat {b.Id}", e))));
        all.AddRange(story.Missions.SelectMany(m => m.OnComplete.Select(e => ($"mission {m.Id}", e))));
        all.AddRange(minigames.All.SelectMany(m => m.OnWin.Concat(m.OnLose).Concat(m.OnQuit).Select(e => ($"minigame {m.Id}", e))));
        all.AddRange(encounters.All.SelectMany(x => x.OnClear.Concat(x.Drill?.OnDone ?? Array.Empty<StoryEffect>()).Select(e => ($"encounter {x.Id}", e))));
        all.AddRange(casing.All.SelectMany(x => x.OnCaught.Concat(x.OnDone).Select(e => ($"casing {x.Id}", e))));

        var problems = new List<string>();
        foreach (var m in minigames.All.Where(m => !known.Contains(m.Kind)))
            problems.Add($"minigame {m.Id}: kind {m.Kind}");
        foreach (var (ctx, e) in all)
        {
            switch (e)
            {
                case MinigameEffect g when g.GameId.StartsWith("safe:", StringComparison.OrdinalIgnoreCase):
                    if (!safes.TryGet(g.GameId[5..], out _)) problems.Add($"{ctx}: safe {g.GameId}");
                    break;
                case MinigameEffect g when !minigames.TryGet(g.GameId, out _):
                    problems.Add($"{ctx}: minigame {g.GameId}");
                    break;
                case GiveItemEffect g when !items.Contains(g.ItemId) || !Icon(g.ItemId):
                    problems.Add($"{ctx}: item/icon {g.ItemId}");
                    break;
                case CashInEffect c when !items.Contains(c.ItemId):
                    problems.Add($"{ctx}: cash-in item {c.ItemId}");
                    break;
                case CutsceneEffect c when !cutscenes.TryGet(c.CutsceneId, out _):
                    problems.Add($"{ctx}: cutscene {c.CutsceneId}");
                    break;
                case OpenDialogueEffect d when !File.Exists(Path.Combine(Content, "dialogue", $"{d.DialogueId}.json")):
                    problems.Add($"{ctx}: dialogue {d.DialogueId}");
                    break;
            }
        }

        foreach (var (id, script) in cutscenes.All)
        {
            foreach (var g in Flatten(script.Steps).OfType<GiveItemStep>().Where(g => !Icon(g.ItemId)))
                problems.Add($"cutscene {id}: icon for {g.ItemId}");
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void Content_PropRulesMatchTheirMaps()
    {
        var rules = StoryProps.LoadFromFile(Path.Combine(Content, "story", "props.json")).Rules;
        var problems = new List<string>();
        foreach (var r in rules)
        {
            foreach (var id in new[] { r.Prop, r.Swap, r.Add }.Where(i => i is not null))
            {
                if (!Prop(id!))
                    problems.Add($"{r.Map} ({r.X},{r.Y}): prop {id}");
            }

            if (r.Prop is null)
                continue;
            using var map = JsonDocument.Parse(File.ReadAllText(Path.Combine(Content, "maps", $"{r.Map}.json")));
            var hit = map.RootElement.GetProperty("objects").EnumerateArray().Any(o =>
                string.Equals(o.GetProperty("prop").GetString(), r.Prop, StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(o.GetProperty("x").GetSingle() - r.PixelX) <= 8.5f &&
                Math.Abs(o.GetProperty("y").GetSingle() - r.PixelY) <= 8.5f);
            if (!hit)
                problems.Add($"{r.Map} ({r.X},{r.Y}): no {r.Prop} there");
        }

        Assert.Empty(problems);
    }

    /// <summary>Minigame kinds the game can open besides keypad and queue (Game1.Minigames.CreateMinigame).</summary>
    private static readonly string[] KnownKinds = { "squat", "darts", "counter" };

    private static IEnumerable<CutsceneStep> Flatten(IEnumerable<CutsceneStep> steps)
    {
        foreach (var s in steps)
        {
            if (s is SequenceStep seq)
            {
                foreach (var x in Flatten(seq.Steps))
                    yield return x;
            }
            else if (s is ParallelStep par)
            {
                foreach (var x in Flatten(par.Branches))
                    yield return x;
            }
            else if (s is IfFlagStep cond)
            {
                foreach (var x in Flatten(cond.Steps.Concat(cond.Else)))
                    yield return x;
            }
            else
            {
                yield return s;
            }
        }
    }
}
