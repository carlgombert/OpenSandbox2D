using System.Text.Json;
using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Looks;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Xunit;

namespace OpenSandbox2D.Tests;

public sealed class ArenaRecorderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "arena_rec_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "weapons.json")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("repo root");
    }

    private static ArenaMatchState NewMatch()
    {
        var data = Path.Combine(RepoRoot(), "content", "data");
        var catalog = ArenaCatalog.LoadFromDataDir(data);
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(data, "weapons.json"));
        var looks = LookCatalog.LoadFromFile(Path.Combine(data, "player_looks.json"));
        var lobby = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(Mode: ArenaModeKind.FreeForAll, MapId: "arena_pitch", ScoreLimit: 20,
                BotCount: 3, BotDifficulty: BotDifficulty.Hardened)
        };
        lobby.JoinOrUpdate(0, "Player", LoadoutCatalog.CreateDefault(weapons, looks).Active);
        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 3) { LocalViewerSimId = 0 };
        match.InitializeFromLobby(lobby);
        return match;
    }

    private static readonly ArenaLocalSample Local = new("pistol", 9, 12, false, true,
        new ArenaBodySample(0, 0, 0, 0, 30, 0, 0, false, 0.8f));

    private static ArenaInputSample Input(bool fire = false) =>
        new(1, 0, 100f, 50f, fire, false, 0, 0, false, false, false);

    private static List<JsonElement> Lines(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => JsonDocument.Parse(l).RootElement).ToList();

    [Fact]
    public void Recording_HasHeaderFramesAtTwentyHertzEventsShotsAndEnd()
    {
        var match = NewMatch();
        var sw = new StringWriter();
        var rec = new ArenaRecorder(sw);
        rec.Begin(match, "solo", "p:0", new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc));

        // 2 s at 60 fps; one fire tap on a frame between two samples
        for (int i = 0; i < 120; i++)
        {
            match.Step(1f / 60f, null);
            rec.Tick(1f / 60f, match, Input(fire: i == 31), Local, _ => new ArenaBodySample(5, 0, 0, 0, 0, 0, 0, true, 1f));
            rec.RecordEvents(match.Events);
            match.ClearEvents();
        }
        rec.RecordShot("p:0", 10f, 20f, "pistol");
        rec.End("left", match);

        var lines = Lines(sw.ToString());
        Assert.Equal("header", lines[0].GetProperty("type").GetString());
        Assert.Equal(ArenaRecorder.FormatVersion, lines[0].GetProperty("format").GetInt32());
        Assert.Equal("FreeForAll", lines[0].GetProperty("config").GetProperty("mode").GetString());
        Assert.Equal(match.Combatants.Count, lines[0].GetProperty("fighters").GetArrayLength());

        var frames = lines.Where(l => l.GetProperty("type").GetString() == "frame").ToList();
        Assert.InRange(frames.Count, 39, 41);
        Assert.Equal(frames.Count, rec.FramesWritten);
        Assert.Equal(1, frames.Count(f => f.GetProperty("in").GetProperty("fire").GetBoolean()));
        var first = frames[0];
        Assert.Equal(match.Combatants.Count, first.GetProperty("f").GetArrayLength());
        Assert.Equal(30, first.GetProperty("me").GetProperty("body").GetProperty("leftLeg").GetInt32());
        var bot = first.GetProperty("f").EnumerateArray().First(f => f.GetProperty("k").GetString()!.StartsWith("b:"));
        Assert.True(bot.GetProperty("body").GetProperty("bleeding").GetBoolean());

        Assert.Contains(lines, l => l.GetProperty("type").GetString() == "shot");
        Assert.Equal("end", lines[^1].GetProperty("type").GetString());
        Assert.Equal("left", lines[^1].GetProperty("reason").GetString());
        Assert.True(rec.Ended);
    }

    [Fact]
    public void ForceQuit_LeavesEveryFlushedLineReadable()
    {
        var match = NewMatch();
        var store = new ArenaRecordingStore(_dir);
        var writer = store.TryCreate(match.Config, new DateTime(2026, 12, 17, 12, 0, 0), out string path);
        Assert.NotNull(writer);
        var rec = new ArenaRecorder(writer!);
        rec.Begin(match, "solo", "p:0", DateTime.UtcNow);
        for (int i = 0; i < 75; i++)   // 1.25 s: one periodic flush, then the process "dies" without End
            rec.Tick(1f / 60f, match, Input(), Local, _ => null);

        string onDisk;
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(fs))
            onDisk = reader.ReadToEnd();

        var lines = Lines(onDisk);
        Assert.Equal("header", lines[0].GetProperty("type").GetString());
        Assert.InRange(lines.Count(l => l.GetProperty("type").GetString() == "frame"), 19, 21);
        Assert.DoesNotContain(lines, l => l.GetProperty("type").GetString() == "end");
        rec.Dispose();
    }

    [Fact]
    public void Store_NamesFilesUniquelyAndStopsWhenFull()
    {
        var cfg = new ArenaMatchConfig(Mode: ArenaModeKind.Manhunt, MapId: "arena_yard");
        var when = new DateTime(2026, 12, 17, 9, 30, 0);
        var store = new ArenaRecordingStore(_dir, maxBytes: 64);

        using (var w = store.TryCreate(cfg, when, out string first)!)
        {
            Assert.EndsWith("20261217-093000_Manhunt_arena_yard.jsonl", first);
            w.Write(new string('x', 100));
        }
        Assert.Null(store.TryCreate(cfg, when, out string reason));
        Assert.Contains("full", reason);

        var roomy = new ArenaRecordingStore(_dir);
        using (roomy.TryCreate(cfg, when, out string second)!)
            Assert.EndsWith("_2.jsonl", second);
    }

    [Fact]
    public void FailingWriter_IsReportedAndNeverThrows()
    {
        var match = NewMatch();
        var rec = new ArenaRecorder(new BrokenWriter());
        rec.Begin(match, "solo", "p:0", DateTime.UtcNow);
        rec.Tick(0.1f, match, Input(), Local, _ => null);
        rec.End("quit", match);
        Assert.NotNull(rec.Fault);
    }

    [Fact]
    public void MapLine_HoldsWallsAndTheRealPropHitboxes()
    {
        var root = RepoRoot();
        var defs = Directory.EnumerateFiles(Path.Combine(root, "content", "props"), "*.prop.json", SearchOption.AllDirectories)
            .Select(PropDef.LoadFromFile).ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);
        var map = MapLoader.LoadFromFile(Path.Combine(root, "content", "maps", "arena_yard.json"), defs);
        var geometry = ArenaMapGeometry.Capture(map);

        var match = NewMatch();
        var sw = new StringWriter();
        var rec = new ArenaRecorder(sw);
        rec.Begin(match, "solo", "p:0", DateTime.UtcNow);
        rec.RecordMap(geometry);
        rec.End("left", match);

        var line = Lines(sw.ToString()).Single(l => l.GetProperty("type").GetString() == "map");
        Assert.Equal("arena_yard", line.GetProperty("id").GetString());
        var walls = line.GetProperty("walls").EnumerateArray().Select(r => r.GetString()!).ToList();
        Assert.Equal(map.Height, walls.Count);
        Assert.All(walls, r => Assert.Equal(map.Width, r.Length));
        for (int ty = 0; ty < map.Height; ty++)
            for (int tx = 0; tx < map.Width; tx++)
                Assert.Equal(map.IsBlocked(tx, ty), walls[ty][tx] != '.');
        Assert.Contains(walls, r => r.Contains('#'));

        var solids = line.GetProperty("solids").EnumerateArray().ToList();
        Assert.Equal(map.SolidBoxes.Count, solids.Count);
        for (int i = 0; i < solids.Count; i++)
        {
            Assert.Equal(map.SolidBoxes[i].X, solids[i][0].GetSingle());
            Assert.Equal(map.SolidBoxes[i].W, solids[i][2].GetSingle());
            Assert.Equal(map.SolidBoxes[i].H, solids[i][3].GetSingle());
        }
        // Real hitboxes, not the 16-px stubs a map gets when loaded without prop definitions
        Assert.True(solids.Sum(b => b[2].GetSingle() * b[3].GetSingle()) > 10 * solids.Count * 16f);
        Assert.Equal(map.Objects.Count, line.GetProperty("props").GetArrayLength());
    }

    private sealed class BrokenWriter : StringWriter
    {
        public override void Write(string? value) => throw new IOException("disk gone");
    }
}
