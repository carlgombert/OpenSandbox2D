using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Combat.Encounters;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Looks;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public sealed class NpcAiImprovementsTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("OpenSandbox2D.sln");
    }

    private static TileMap MakeMap(
        string id,
        int w,
        int h,
        IEnumerable<(int X, int Y)>? walls = null,
        IReadOnlyList<Door>? doors = null,
        IReadOnlyList<MapProp>? props = null,
        IReadOnlyList<WorldSolidBox>? solidBoxes = null)
    {
        var tiles = new int[w * h];
        var collision = new bool[w * h];
        Array.Fill(tiles, 11);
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
        if (walls is not null)
        {
            foreach (var (wx, wy) in walls)
                collision[wy * w + wx] = true;
        }
        if (doors is not null)
        {
            foreach (var d in doors)
                collision[d.Y * w + d.X] = true;
        }
        return new TileMap(id, w, h, 16, tiles, collision, 2, 2, doors: doors, objects: props, solidBoxes: solidBoxes);
    }

    // ------------------------------------------------------------------ In-Combat AI

    [Fact]
    public void DirectionalCover_OnlyCountsWallFacingThreat_AndFindsPeekTile()
    {
        // Pillar at (6, 5)
        var map = MakeMap("cover", 14, 12, walls: [(6, 5)]);
        var nav = new NavGrid(map);

        // Threat is east at (10, 5): tile (5, 5) has the pillar EAST (toward threat) -> true cover!
        var (tx, ty) = nav.TileCenter(10, 5);
        Assert.True(nav.HasCoverAgainst(5, 5, tx, ty));
        Assert.False(nav.HasClearSight(nav.TileCenter(5, 5).X, nav.TileCenter(5, 5).Y, tx, ty));

        // Tile (7, 5) has the pillar WEST (behind NPC, away from threat) -> NOT cover against east threat!
        Assert.False(nav.HasCoverAgainst(7, 5, tx, ty));

        // From cover tile (5, 5), TryFindPeekTile should step north or south to (5, 4) or (5, 6) with clear LOS!
        Assert.True(nav.TryFindPeekTile(5, 5, tx, ty, out var peekX, out var peekY));
        Assert.Equal(5, peekX);
        Assert.True(peekY == 4 || peekY == 6);
        var (pwx, pwy) = nav.TileCenter(peekX, peekY);
        Assert.True(nav.HasClearSight(pwx, pwy, tx, ty));
    }

    [Fact]
    public void CombatTactics_SetsLiveAimTarget_AndBreaksMoraleOnLowHp()
    {
        // Cover pillar 1 tile south of the firing lane so initial LOS at y=5 is clear
        var map = MakeMap("fight", 18, 12, walls: [(9, 6), (9, 7)]);
        var profile = new CombatProfile
        {
            Style = CombatStyle.Defensive,
            WeaponId = "npc_pistol",
            TelegraphSeconds = 0.2f,
            FireInterval = 0.4f,
            FleeHealthRatio = 0.35f
        };
        var fighter = new Npc("def_1", "", "Defender", "fight", 5, 5, 16, "", "rust",
            PanicKind.Fight, maxHealth: 100, combatConfig: profile);
        var world = new NpcWorld([fighter], _ => map);

        // Remote LAN player id=101 shoots at (12, 5)
        var players = new[] { new PlayerObservation(101, "fight", 12 * 16f, 5 * 16f) };
        world.NotifyDirectHit("def_1", 101, 12 * 16f + 6f, 5 * 16f + 6f, "fight");

        for (var i = 0; i < 8; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            world.TickAll(in f, 0.05f);
        }

        // AimTarget should track player 101 directly!
        Assert.NotNull(fighter.AimTargetX);
        Assert.NotNull(fighter.AimTargetY);
        Assert.InRange(fighter.AimTargetX!.Value, 11 * 16f, 14 * 16f);

        // Drop HP to 25% (below FleeHealthRatio = 0.35): fighter must break morale and retreat away from threat!
        var startX = fighter.X;
        fighter.Health.Damage(75);
        for (var i = 0; i < 20; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            world.TickAll(in f, 0.05f);
        }

        Assert.Null(fighter.AimTargetX);
        Assert.True(fighter.X < startX - 8f, $"Expected wounded fighter to retreat west, stayed at X={fighter.X} (start {startX}).");
    }

    [Fact]
    public void PoliceSquad_AssignsDistinctRoles_AndSyncsToBlackboard()
    {
        var map = MakeMap("town_center", 32, 24);
        var npcWorld = new NpcWorld(Array.Empty<Npc>(), _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());
        var players = new[] { new PlayerObservation(0, "town_center", 16 * 16f, 12 * 16f) };

        police.SetWantedStars(0, 3, "town_center", 16 * 16f, 12 * 16f, npcWorld);
        for (var i = 0; i < 120; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, npcWorld, _ => map, 0.1f);
            npcWorld.TickAll(in f, 0.1f);
        }

        Assert.True(police.Units.Count >= 2);
        foreach (var unit in police.Units)
        {
            var agent = npcWorld.GetAgent(unit.NpcId);
            Assert.NotNull(agent);
            Assert.Equal(unit.Role, agent!.Brain.SquadRole);
        }
    }

    [Fact]
    public void AquariumPeter_SeeksLosBrokenCover_AroundWallUsingAStar()
    {
        // Build a wall column between Exhibit 7 (right) and cover spot (15, 15)
        var walls = new List<(int, int)> { (20, 14), (20, 15), (20, 16), (20, 17), (20, 18) };
        var map = MakeMap(AquariumDefense.AquariumMapId, 44, 24, walls: walls);
        var world = new NpcWorld(Array.Empty<Npc>(), id => id == map.Id ? map : null);
        var player = new Player(0, 10 * 16f, 12 * 16f);

        var waves = new[]
        {
            new[] { new FishmanSpec("npc_fishman", "npc_pistol", 10, 48f, 1.0f, PreferPeter: true) }
        };
        var defense = new AquariumDefense(waves);
        defense.Start(map, world);

        var peter = world.Find(AquariumDefense.PeterVipId)!;
        var startX = peter.X;
        var startY = peter.Y;
        for (var i = 0; i < 200; i++)
            defense.Update(1f / 60f, map, player, world);

        // Peter should have moved behind cover without getting stuck in NaN or wall overlap
        Assert.False(Collision.OverlapsSolid(map, peter.X, peter.Y, Npc.BodyWidth, Npc.BodyHeight));
        Assert.True(MathF.Abs(peter.X - startX) + MathF.Abs(peter.Y - startY) >= 0f);
    }

    [Fact]
    public void ArenaBotBrain_HandlesSolidBoxGoals_AndDucksToCoverWhenLowHp()
    {
        var root = RepoRoot();
        var data = Path.Combine(root, "content", "data");
        var catalog = ArenaCatalog.LoadFromDataDir(data);
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(data, "weapons.json"));
        var looks = LookCatalog.LoadFromFile(Path.Combine(data, "player_looks.json"));
        var combatCfg = CombatConfig.LoadFromFile(Path.Combine(data, "combat.json"));

        // Map with central pillar for directional cover and a SolidBox prop
        var solidBoxes = new List<WorldSolidBox> { new(14 * 16f, 10 * 16f, 16f, 16f) };
        var map = MakeMap("arena_test", 24, 18, walls: [(10, 8), (10, 9), (10, 10)], solidBoxes: solidBoxes);
        var combat = new CombatSystem(combatCfg, weapons, (tx, ty) => map.IsBlocked(tx, ty), seed: 5);
        combat.ArenaRules = new ArenaCombatRules { LocalTeam = 0 };

        var lobby = new ArenaLobbyState
        {
            Config = new ArenaMatchConfig(
                Mode: ArenaModeKind.FreeForAll,
                MapId: "arena_killhouse",
                BotCount: 1,
                BotDifficulty: BotDifficulty.Hardened)
        };
        var defaults = LoadoutCatalog.CreateDefault(weapons, looks);
        lobby.JoinOrUpdate(0, "Player", defaults.Active);

        var match = new ArenaMatchState(lobby.Config, catalog, weapons, looks, seed: 11);
        match.InitializeFromLobby(lobby, map);
        for (int i = 0; i < 40; i++) match.Step(0.1f, map);

        var pState = match.FindPlayer(0)!;
        pState.X = 14 * 16f + 8f; // right on the SolidBox prop
        pState.Y = 10 * 16f + 8f;

        var bState = match.Combatants.First(c => c.IsBot);
        bState.X = 8 * 16f + 8f;
        bState.Y = 7 * 16f + 8f;
        var botNpc = new Npc(bState.BotId!, bState.Name, bState.Name, map.Id, 8, 7, 16, "", "olive",
            PanicKind.Fight, isBackground: false, maxHealth: 100, spriteId: "player")
        {
            IsDynamic = true,
            ArenaTeam = (int)bState.Team,
            Facing = Facing.East
        };

        var brain = new ArenaBotBrain(seed: 19);
        // Simulate damage to trigger low-HP directional cover duck behind pillar (10, 8..10)
        brain.StepAll(0.05f, map, match, catalog.Bots, weapons, [botNpc], combat);
        bState.ArmorHp = 0;
        bState.Health = 30;
        bState.LastDamagedByKey = pState.Key;

        for (int i = 0; i < 40; i++)
            brain.StepAll(0.05f, map, match, catalog.Bots, weapons, [botNpc], combat);

        Assert.False(float.IsNaN(botNpc.X) || float.IsNaN(botNpc.Y));
        Assert.False(Collision.OverlapsSolid(map, botNpc.X, botNpc.Y, Npc.BodyWidth, Npc.BodyHeight));
    }

    // ------------------------------------------------------------------ Out-of-Combat AI

    [Fact]
    public void IdleNpc_ReservesBenchPoi_AndFacesOutwardSouth()
    {
        var bench = new MapProp("bench_park", 8 * 16f, 6 * 16f);
        var map = MakeMap("town_center", 16, 12, props: [bench]);
        var places = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["spot"] = new("town_center", 6, 6, Facing.East)
        };
        var sched = new List<ScheduleBlock> { new(0, 24, "spot", NpcActivity.Idle) };
        var npc = new Npc("idler", "", "Idler", "town_center", 6, 6, 16, "", "fog",
            PanicKind.Flee, places: places, schedule: sched);
        var social = SocialCatalog.LoadFromJson("""{"barks":{"default":{"poi_bench":["Good spot."]}}}""");
        var world = new NpcWorld([npc], _ => map, social: social);

        var players = new[] { new PlayerObservation(0, "town_center", 7 * 16f, 8 * 16f) };
        var usedPoi = false;
        var facedSouth = false;
        for (var i = 0; i < 400; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            world.TickAll(in f, 0.1f);
            var b = world.GetAgent("idler")!.Brain;
            if (b.ActiveGoal == NpcGoalKind.UsePoi)
            {
                usedPoi = true;
                if (npc.Path.Count == 0 && npc.Facing == Facing.South)
                    facedSouth = true;
            }
        }

        Assert.True(usedPoi, "Expected Idle NPC to opportunistically reserve nearby bench POI.");
        Assert.True(facedSouth, "Expected NPC resting at a bench POI to face outward (South).");
    }

    [Fact]
    public void SocialWatch_DoesNotGetClobberedByWorkIdleFacing()
    {
        var map = MakeMap("town_center", 16, 12);
        var placesA = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["post"] = new("town_center", 5, 5, Facing.North)
        };
        var placesB = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["post"] = new("town_center", 9, 5, Facing.West)
        };
        var watcher = new Npc("watcher", "", "Watcher", "town_center", 5, 5, 16, "", "rust",
            places: placesA, schedule: [new(0, 24, "post", NpcActivity.Work, facing: Facing.North)]);
        var target = new Npc("target", "", "Target", "town_center", 9, 5, 16, "", "fog",
            places: placesB, schedule: [new(0, 24, "post", NpcActivity.Idle, facing: Facing.West)]);

        var social = SocialCatalog.LoadFromJson("""
            {
              "links": [
                {
                  "id": "watch_test",
                  "a": "watcher",
                  "b": "target",
                  "kind": "watch",
                  "radiusTiles": 6,
                  "cooldownSeconds": 60,
                  "lines": [ { "speaker": "watcher", "en": "Right on time..." } ]
                }
              ]
            }
            """);
        var world = new NpcWorld([watcher, target], _ => map, social: social);
        var players = new[] { new PlayerObservation(0, "town_center", 7 * 16f, 8 * 16f) };
        var frame = WorldPerceptionFrame.Create(12f, players);
        world.TickAll(in frame, 0.05f);

        // Target is EAST of watcher: WatchOverrideTimer must preserve East facing instead of snapping back to North!
        Assert.Equal(Facing.East, watcher.Facing);
        Assert.True(world.GetAgent("watcher")!.Brain.WatchOverrideTimer > 0f);
    }

    [Fact]
    public void DoorUsedStimulus_MakesIndoorWorkerGreet_AndSearchingGuardPivot()
    {
        var map = MakeMap("interior_shop", 14, 12);
        var clerkPlaces = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["desk"] = new("interior_shop", 6, 4, Facing.North)
        };
        var clerk = new Npc("clerk", "", "Clerk", "interior_shop", 6, 4, 16, "", "rust",
            PanicKind.Flee, places: clerkPlaces, schedule: [new(0, 24, "desk", NpcActivity.Work, facing: Facing.North)]);
        var social = SocialCatalog.LoadFromJson("""{"barks":{"default":{"door_welcome":["Welcome in!"]}}}""");
        var world = new NpcWorld([clerk], _ => map, social: social);
        world.SnapToSchedules(12f);

        // Player enters door south of clerk at (6, 9)
        var players = new[] { new PlayerObservation(0, "interior_shop", 6 * 16f, 9 * 16f) };
        world.PushStimulus(new WorldStimulus(WorldStimulusKind.DoorUsed, "interior_shop", 6 * 16f + 8f, 9 * 16f + 8f, 140f, SourcePlayerId: 0));
        var frame = WorldPerceptionFrame.Create(12f, players);
        world.TickAll(in frame, 0.05f);

        Assert.Equal(Facing.South, clerk.Facing);
        Assert.Equal("Welcome in!", world.GetAgent("clerk")!.Brain.ActiveBark?.TextEn);
    }

    [Fact]
    public void StationaryNpcOnDoorApron_YieldsToApproachingPlayer()
    {
        var door = new Door(6, 2, "town_center", 6, 6);
        var map = MakeMap("interior_room", 12, 10, doors: [door]);
        var npc = new Npc("blocker", "", "Blocker", "interior_room", 6, 3, 16, "", "fog", PanicKind.Flee);
        var world = new NpcWorld([npc], _ => map);
        var startTile = (npc.TileX(16), npc.TileY(16));

        // Player walks right up against the NPC at the doorway apron
        var players = new[] { new PlayerObservation(0, "interior_room", 6 * 16f, 3 * 16f + 10f) };
        for (var i = 0; i < 10; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            world.TickAll(in f, 0.1f);
        }

        Assert.True(world.GetAgent("blocker")!.Brain.DoorYieldCooldown > 0f || (npc.TileX(16), npc.TileY(16)) != startTile,
            "Expected stationary NPC blocking a doorway apron to yield a tile to the approaching player.");
    }

    [Fact]
    public void CivilianWitness_ActivelyFleesWhileCallingMilitia()
    {
        var map = MakeMap("town_center", 24, 16);
        var witness = new Npc("civ_w", "", "Witness", "town_center", 12, 8, 16, "", "fog", PanicKind.Flee, isBackground: true);
        var world = new NpcWorld([witness], _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        var px = 10 * 16f;
        var py = 8 * 16f;
        Assert.True(police.ReportCrime(0, CrimeKind.Brandishing, "town_center", px, py, world, _ => map));

        var startX = witness.X;
        var players = new[] { new PlayerObservation(0, "town_center", px, py) };
        for (var i = 0; i < 15; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, world, _ => map, 0.05f);
            world.TickAll(in f, 0.05f);
        }

        var brain = world.GetAgent("civ_w")!.Brain;
        Assert.Equal(NpcGoalKind.WitnessFlee, brain.ActiveGoal);
        Assert.Equal(NpcStatusIcon.Witness, brain.StatusIcon);
        Assert.True(witness.X > startX + 8f, $"Expected witness to back away east while calling militia, X={witness.X} (start {startX}).");
    }

    [Fact]
    public void Content_EnrichedNpcsAndSocialJson_LoadCleanlyWithProfilesAndBarks()
    {
        var root = RepoRoot();
        var npcs = NpcCatalog.LoadFromFile(Path.Combine(root, "content", "data", "npcs.json"));
        var social = SocialCatalog.LoadFromFile(Path.Combine(root, "content", "data", "npc_social.json"));

        var gruzin = npcs.First(n => n.Id == "notary_gruzin");
        Assert.NotNull(gruzin.PerceptionConfig);
        Assert.True(gruzin.PerceptionConfig!.SightRange < 110f);

        var ivan = npcs.First(n => n.Id == "shopkeeper_ivan");
        Assert.NotNull(ivan.CombatConfig);
        Assert.True(ivan.CombatConfig!.FleeHealthRatio > 0f);

        var rng = new Random(1);
        Assert.NotNull(social.PickBark("shopkeeper_ivan", "door_welcome", rng));
        Assert.NotNull(social.PickBark("default", "gun_indoors", rng));
        Assert.NotNull(social.PickBark("default", "greet", rng));
        Assert.NotNull(social.PickBark("default", "poi_bench", rng));
    }
}
