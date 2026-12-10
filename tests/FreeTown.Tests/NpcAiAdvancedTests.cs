using System.Diagnostics;
using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.NpcAi;
using FreeTown.Rendering;
using FreeTown.Story;
using FreeTown.World;

namespace FreeTown.Tests;

public class NpcAiAdvancedTests
{
    [Fact]
    public void CrossMapCommute_WalksThroughDoors_ToDestinationMap()
    {
        var maps = MakeTwoRoomTown();
        TileMap? Lookup(string id) => maps.TryGetValue(id, out var m) ? m : null;

        var places = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["home"] = new("interior_a", 3, 3, Facing.South),
            ["work"] = new("interior_b", 3, 3, Facing.North)
        };
        var schedule = new List<ScheduleBlock>
        {
            new(0, 8, "home", NpcActivity.Sleep),
            new(8, 24, "work", NpcActivity.Work)
        };
        var npc = new Npc("commuter", "", "Commuter", "interior_a", 3, 3, 16, "", "fog",
            PanicKind.Flee, places: places, schedule: schedule);

        var world = new NpcWorld([npc], Lookup);
        var sawTown = false;
        var doorTransitions = 0;

        // Player watches from town_center so full on-map walking runs when the NPC crosses town
        var players = new[] { new PlayerObservation(0, "town_center", 8 * 16f, 8 * 16f) };
        for (var i = 0; i < 600; i++)
        {
            var frame = WorldPerceptionFrame.Create(hour: 9f, players: players);
            world.TickAll(in frame, 0.05f);
            doorTransitions += world.DrainDoorEvents().Count;
            if (string.Equals(npc.MapId, "town_center", StringComparison.OrdinalIgnoreCase))
                sawTown = true;
            if (string.Equals(npc.MapId, "interior_b", StringComparison.OrdinalIgnoreCase) &&
                npc.TileX(16) == 3 && npc.TileY(16) == 3)
                break;
        }

        Assert.True(sawTown, "Expected commuter to actually cross town_center instead of teleporting.");
        Assert.True(doorTransitions >= 2, $"Expected at least 2 door transitions, got {doorTransitions}.");
        Assert.Equal("interior_b", npc.MapId);
        Assert.Equal(3, npc.TileX(16));
        Assert.Equal(3, npc.TileY(16));
        Assert.Equal(Facing.North, npc.Facing);
    }

    [Fact]
    public void DialogueLock_PausesNpc_FacesSpeaker_AndBlocksOtherPlayers()
    {
        var map = MakeOpenMap("m", 12, 12);
        var places = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["far"] = new("m", 10, 5)
        };
        var schedule = new List<ScheduleBlock> { new(0, 24, "far", NpcActivity.Idle) };
        var npc = new Npc("talker", "", "Talker", "m", 2, 5, 16, "d", "fog", places: places, schedule: schedule);
        var world = new NpcWorld([npc], _ => map);

        // Player stands west of NPC and talks to them
        var startX = npc.X;
        var startY = npc.Y;
        var talkingPlayers = new[]
        {
            new PlayerObservation(PlayerId: 0, MapId: "m", X: 1 * 16f, Y: 5 * 16f, TalkingToNpcId: "talker")
        };

        for (var i = 0; i < 20; i++)
        {
            var frame = WorldPerceptionFrame.Create(10f, talkingPlayers);
            world.TickAll(in frame, 0.05f);
        }

        Assert.Equal(startX, npc.X, precision: 2);
        Assert.Equal(startY, npc.Y, precision: 2);
        Assert.Equal(Facing.West, npc.Facing);
        Assert.False(world.IsBusyWithOtherPlayer("talker", 0));
        Assert.True(world.IsBusyWithOtherPlayer("talker", 1));
        Assert.Equal(NpcGoalKind.DialogueLock, world.GetAgent("talker")!.Brain.ActiveGoal);
    }

    [Fact]
    public void WeaponAim_ReactsOnlyWhenActuallyAimedAtNpc()
    {
        var map = MakeOpenMap("m", 14, 14);
        var npc = new Npc("local", "", "Local", "m", 7, 5, 16, "", "fog", PanicKind.Flee);
        npc.Facing = Facing.West;
        var social = SocialCatalog.LoadFromJson("""{"barks":{"default":{"aimedAt":["Put that down!"]}}}""");
        var world = new NpcWorld([npc], _ => map, social: social);

        // 1. Gun drawn, but aimed NORTH (away from NPC standing EAST of player): must stay Unaware!
        var px = 4 * 16f;
        var py = 5 * 16f;
        var aimedAway = new[]
        {
            new PlayerObservation(0, "m", px, py, GunDrawn: true, AimX: px, AimY: py - 80f)
        };
        for (var i = 0; i < 30; i++)
        {
            var frame = WorldPerceptionFrame.Create(12f, aimedAway);
            world.TickAll(in frame, 0.05f);
        }
        Assert.Equal(AlertState.Unaware, world.GetAgent("local")!.Brain.Alert);

        // 2. Now aim directly at the NPC for 0.4s: must become Suspicious + emit WarnAim bark!
        var aimedAt = new[]
        {
            new PlayerObservation(0, "m", px, py, GunDrawn: true, AimX: npc.X + 6f, AimY: npc.Y + 8f)
        };
        for (var i = 0; i < 12; i++)
        {
            var frame = WorldPerceptionFrame.Create(12f, aimedAt);
            world.TickAll(in frame, 0.05f);
        }

        var brain = world.GetAgent("local")!.Brain;
        Assert.Equal(AlertState.Suspicious, brain.Alert);
        Assert.Equal(NpcGoalKind.WarnAim, brain.ActiveGoal);
        Assert.NotNull(brain.ActiveBark);
    }

    [Fact]
    public void PanickedCivilian_FleesThroughNearbyDoor_ThenCalmsDownQuickly()
    {
        var maps = MakeTwoRoomTown();
        TileMap? Lookup(string id) => maps.TryGetValue(id, out var m) ? m : null;

        // Place civilian on town_center near interior_a door (3, 3), shooter to the south-east at (9, 8)
        var npc = new Npc("civ", "", "Civ", "town_center", 4, 5, 16, "", "fog", PanicKind.Flee);
        var world = new NpcWorld([npc], Lookup);

        var players = new[] { new PlayerObservation(0, "town_center", 9 * 16f, 8 * 16f) };
        world.PushStimulus(new WorldStimulus(WorldStimulusKind.Gunshot, "town_center", 9 * 16f, 8 * 16f, 180f, SourcePlayerId: 0));

        var escapedThroughDoor = false;
        for (var i = 0; i < 200; i++)
        {
            var frame = WorldPerceptionFrame.Create(12f, players);
            world.TickAll(in frame, 0.05f);
            if (npc.MapId.StartsWith("interior", StringComparison.OrdinalIgnoreCase))
            {
                escapedThroughDoor = true;
                break;
            }
        }

        Assert.True(escapedThroughDoor, $"Expected civilian to flee through nearby door into interior, stayed on {npc.MapId}.");
        Assert.True(world.GetAgent("civ")!.Brain.EscapedIndoors);

        // After 5s indoors, civilian should still be sheltering in panic (not calming prematurely)
        for (var i = 0; i < 100; i++)
        {
            var frame = WorldPerceptionFrame.Create(12f, players);
            world.TickAll(in frame, 0.05f);
        }
        Assert.Equal(AlertState.Alerted, world.GetAgent("civ")!.Brain.Alert);

        // Keep ticking (~15s more): panic dies out cleanly to Unaware
        for (var i = 0; i < 300; i++)
        {
            var frame = WorldPerceptionFrame.Create(12f, players);
            world.TickAll(in frame, 0.05f);
        }

        var brain = world.GetAgent("civ")!.Brain;
        Assert.False(npc.Alerted);
        Assert.Equal(AlertState.Unaware, brain.Alert);
    }

    [Fact]
    public void Fighter_TelegraphsShot_ChecksFriendlyFire_SearchesLkp_AndLetsPursuitDieOut()
    {
        var map = MakeOpenMap("arena", 16, 12);
        // Solid dividing wall at x=8 so stepping to the right half cleanly breaks LOS
        for (var y = 0; y < 12; y++)
            map.Collision[y * 16 + 8] = true;

        var fighter = new Npc("guard", "", "Guard", "arena", 3, 5, 16, "", "rust", PanicKind.Fight);
        var bystander = new Npc("ally", "", "Ally", "arena", 5, 5, 16, "", "fog", PanicKind.Ignore);
        var world = new NpcWorld([fighter, bystander], _ => map);

        // Player at (7, 5) with bystander standing directly between guard (3,5) and player (7,5)
        var players = new[] { new PlayerObservation(0, "arena", 7 * 16f, 5 * 16f) };
        world.NotifyDirectHit("guard", 0, 7 * 16f, 5 * 16f, "arena");

        // First tiny tick (0.05s < TelegraphSeconds): must NOT fire instantaneously
        var f0 = WorldPerceptionFrame.Create(12f, players);
        world.TickAll(in f0, 0.05f);
        Assert.Empty(world.DrainPendingShots());

        // Tick for 1.5s: fighter should sidestep around bystander and eventually fire with clear line!
        var fired = false;
        for (var i = 0; i < 40; i++)
        {
            var frame = WorldPerceptionFrame.Create(12f, players);
            world.TickAll(in frame, 0.05f);
            if (world.DrainPendingShots().Count > 0)
            {
                fired = true;
                break;
            }
        }
        Assert.True(fired, "Fighter should sidestep ally, finish telegraph, and fire.");

        // Player ducks behind the wall at (12, 5): fighter loses LOS → Searching → Cautious → Unaware!
        var hiddenPlayers = new[] { new PlayerObservation(0, "arena", 12 * 16f, 5 * 16f) };
        var sawSearching = false;
        for (var i = 0; i < 320; i++)
        {
            var frame = WorldPerceptionFrame.Create(12f, hiddenPlayers);
            world.TickAll(in frame, 0.05f);
            if (world.GetAgent("guard")!.Brain.Alert == AlertState.Searching)
                sawSearching = true;
        }

        Assert.True(sawSearching, "Fighter should search LKP after losing line of sight.");
        Assert.Equal(AlertState.Unaware, world.GetAgent("guard")!.Brain.Alert);
        Assert.False(fighter.Alerted);
    }

    [Fact]
    public void MultiPlayer_ThreatMemory_IsolatesAttackerFromPeacefulPlayer()
    {
        var map = MakeOpenMap("coop", 16, 12);
        var guard = new Npc("guard", "", "Guard", "coop", 8, 6, 16, "", "rust", PanicKind.Fight);
        var world = new NpcWorld([guard], _ => map);

        // Player 0 is west (3, 6) and shoots; Player 1 is east (11, 6) and peaceful.
        var players = new[]
        {
            new PlayerObservation(0, "coop", 3 * 16f, 6 * 16f),
            new PlayerObservation(1, "coop", 11 * 16f, 6 * 16f)
        };
        world.PushStimulus(new WorldStimulus(WorldStimulusKind.Gunshot, "coop", 3 * 16f, 6 * 16f, 180f, SourcePlayerId: 0));

        var frame = WorldPerceptionFrame.Create(12f, players);
        world.TickAll(in frame, 0.05f);

        var brain = world.GetAgent("guard")!.Brain;
        Assert.Equal(0, brain.PrimaryThreatPlayerId);
        Assert.True(brain.Threats.ContainsKey(0));
        Assert.False(brain.Threats.ContainsKey(1));
    }

    [Fact]
    public void ConditionalSchedule_PicksFlagGatedBlockOverDefault()
    {
        var cond = StoryCondition.Parse(System.Text.Json.JsonDocument.Parse("""{"flag":"train_fixed"}""").RootElement, "test");
        var blocks = new[]
        {
            new ScheduleBlock(8, 18, "desk", NpcActivity.Work),
            new ScheduleBlock(8, 18, "platform", NpcActivity.Observe, when: cond)
        };

        var storyOff = new FakeStoryState();
        Assert.True(ScheduleResolver.TryResolve(blocks, 12f, out var defBlock, storyOff));
        Assert.Equal("desk", defBlock.PlaceId);

        var storyOn = new FakeStoryState("train_fixed");
        Assert.True(ScheduleResolver.TryResolve(blocks, 12f, out var condBlock, storyOn));
        Assert.Equal("platform", condBlock.PlaceId);
    }

    [Fact]
    public void Content_NpcSocialJson_LoadsCleanly_AndTriggersBarExchange()
    {
        var root = FindRepoRoot();
        var npcs = NpcCatalog.LoadFromFile(Path.Combine(root, "content", "data", "npcs.json"));
        var social = SocialCatalog.LoadFromFile(Path.Combine(root, "content", "data", "npc_social.json"));
        Assert.NotEmpty(social.Links);

        // Verify every actor referenced by a social link exists in npcs.json
        var npcIds = new HashSet<string>(npcs.Select(n => n.Id), StringComparer.OrdinalIgnoreCase);
        foreach (var link in social.Links)
        {
            Assert.Contains(link.ActorA, npcIds);
            Assert.Contains(link.ActorB, npcIds);
            foreach (var line in link.Lines)
            {
                Assert.Contains(line.SpeakerId, npcIds);
                Assert.False(string.IsNullOrWhiteSpace(line.TextEn));
            }
        }

        // Put Olga & Boris inside interior_bar at 18:00 and verify ambient chat bark fires
        var barMap = MapLoader.LoadFromFile(Path.Combine(root, "content", "maps", "interior_bar.json"));
        var world = new NpcWorld(npcs, id => string.Equals(id, "interior_bar", StringComparison.OrdinalIgnoreCase) ? barMap : null, social: social);
        world.SnapToSchedules(18f);

        var players = new[] { new PlayerObservation(0, "interior_bar", 8 * 16f, 8 * 16f) };
        var sawChatBark = false;
        for (var i = 0; i < 40; i++)
        {
            var frame = WorldPerceptionFrame.Create(18f, players);
            world.TickAll(in frame, 0.1f);
            if (world.GetAgent("bartender_olga")!.Brain.ActiveBark?.Kind == BarkKind.Social ||
                world.GetAgent("clerk_boris")!.Brain.ActiveBark?.Kind == BarkKind.Social)
            {
                sawChatBark = true;
                break;
            }
        }

        Assert.True(sawChatBark, "Expected Olga and Boris to trigger their social bar exchange.");
    }

    [Fact]
    public void StressSoak_SixtyNpcsOnTownCenter_FastAndStable()
    {
        var root = FindRepoRoot();
        var town = MapLoader.LoadFromFile(Path.Combine(root, "content", "maps", "town_center.json"));
        var baseNpcs = NpcCatalog.LoadFromFile(Path.Combine(root, "content", "data", "npcs.json"));
        var crowd = NpcCatalog.SpawnStressCrowd(town, baseNpcs, targetCount: 60);
        var social = SocialCatalog.LoadFromFile(Path.Combine(root, "content", "data", "npc_social.json"));

        var maps = new Dictionary<string, TileMap>(StringComparer.OrdinalIgnoreCase) { ["town_center"] = town };
        foreach (var file in Directory.GetFiles(Path.Combine(root, "content", "maps"), "interior_*.json"))
        {
            var m = MapLoader.LoadFromFile(file);
            maps[m.Id] = m;
        }

        var world = new NpcWorld(crowd, id => maps.TryGetValue(id, out var m) ? m : null, social: social);
        world.SnapToSchedules(13f);

        var players = new[] { new PlayerObservation(0, "town_center", 30 * 16f, 34 * 16f, GunDrawn: true, AimX: 27 * 16f, AimY: 34 * 16f) };
        // Fire a gunshot into the courtyard
        world.PushStimulus(new WorldStimulus(WorldStimulusKind.Gunshot, "town_center", 30 * 16f, 34 * 16f, 200f, SourcePlayerId: 0));

        var sw = Stopwatch.StartNew();
        for (var i = 0; i < 180; i++)
        {
            var frame = WorldPerceptionFrame.Create(13f, players);
            world.TickAll(in frame, 1f / 30f);
            _ = world.DrainPendingShots();
            _ = world.DrainDoorEvents();
        }
        sw.Stop();

        var avgMs = sw.Elapsed.TotalMilliseconds / 180.0;
        Assert.True(avgMs < 8.0, $"60-NPC chaotic combat soak averaged {avgMs:0.00}ms/tick (budget < 8ms).");
        foreach (var npc in crowd)
        {
            Assert.False(float.IsNaN(npc.X) || float.IsNaN(npc.Y));
        }
    }

    private static TileMap MakeOpenMap(string id, int w, int h, IReadOnlyList<Door>? doors = null)
    {
        var tiles = new int[w * h];
        var collision = new bool[w * h];
        Array.Fill(tiles, 11); // sidewalk
        for (var x = 0; x < w; x++)
        {
            collision[x] = true;
            collision[(h - 1) * w + x] = true;
        }
        for (var y = 0; y < h; y++)
        {
            collision[y * w] = true;
            collision[y * w + (w - 1)] = true;
        }
        if (doors is not null)
        {
            foreach (var d in doors)
                collision[d.Y * w + d.X] = true;
        }
        return new TileMap(id, w, h, 16, tiles, collision, 2, 2, doors: doors);
    }

    private static Dictionary<string, TileMap> MakeTwoRoomTown()
    {
        var intA = MakeOpenMap("interior_a", 8, 8, [new Door(3, 7, "town_center", 3, 4)]);
        var intB = MakeOpenMap("interior_b", 8, 8, [new Door(3, 7, "town_center", 12, 4)]);
        var town = MakeOpenMap("town_center", 16, 12, [
            new Door(3, 3, "interior_a", 3, 6),
            new Door(12, 3, "interior_b", 3, 6)
        ]);
        return new Dictionary<string, TileMap>(StringComparer.OrdinalIgnoreCase)
        {
            ["interior_a"] = intA,
            ["interior_b"] = intB,
            ["town_center"] = town
        };
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "FreeTown.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("repo root");
    }

    private sealed class FakeStoryState : IStoryState
    {
        private readonly HashSet<string> _flags;
        public FakeStoryState(params string[] flags) => _flags = new HashSet<string>(flags, StringComparer.OrdinalIgnoreCase);
        public bool HasFlag(string flag) => _flags.Contains(flag);
        public void SetFlag(string flag) => _flags.Add(flag);
        public void ClearFlag(string flag) => _flags.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => false;
        public string MapId => "town_center";
        public int Day => 1;
        public float Hour => 12f;
        public bool IsNpcDead(string npcId) => false;
    }
}
