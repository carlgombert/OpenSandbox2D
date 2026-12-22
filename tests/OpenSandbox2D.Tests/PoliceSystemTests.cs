using System.Text.Json;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class PoliceSystemTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("OpenSandbox2D.sln");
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
        return new TileMap(id, w, h, 16, tiles, collision, w / 2, h / 2, doors: doors);
    }

    [Fact]
    public void PoliceConfig_LoadsContentJson_AndValidatesWeaponsSpritesAndIcons()
    {
        var root = RepoRoot();
        using var palDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "content", "data", "palette.json")));
        var paletteNames = new HashSet<string>(
            palDoc.RootElement.EnumerateArray().Select(e => e.GetProperty("name").GetString() ?? ""),
            StringComparer.OrdinalIgnoreCase);

        var cfg = PoliceConfig.LoadFromFile(Path.Combine(root, "content", "data", "police.json"));
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(root, "content", "data", "weapons.json"));

        Assert.Equal(5, cfg.Tiers.Count);
        for (var i = 0; i < cfg.Tiers.Count; i++)
        {
            Assert.Equal(i + 1, cfg.Tiers[i].Star);
            if (i > 0)
                Assert.True(cfg.Tiers[i].HeatThreshold > cfg.Tiers[i - 1].HeatThreshold);
        }

        Assert.False(cfg.TierFor(1)!.LethalByDefault);
        Assert.True(cfg.TierFor(2)!.LethalByDefault);
        Assert.Equal("moscow", cfg.ReleaseSpotFor("interior_moscow_bank").MapId);
        Assert.Equal("town_center", cfg.ReleaseSpotFor("town_center").MapId);

        foreach (var arch in cfg.Archetypes.Values)
        {
            Assert.True(weapons.ContainsKey(arch.WeaponId), $"Missing police weapon '{arch.WeaponId}'");
            var spritePath = Path.Combine(root, "content", "sprites", $"{arch.SpriteId}.character.json");
            Assert.True(File.Exists(spritePath), $"Missing police sprite '{spritePath}'");
            AssertValidCharacterJson(spritePath, paletteNames);
        }

        foreach (var iconId in new[] { "ui_star_full", "ui_star_empty", "ui_star_red", "ui_star_blue", "ui_badge" })
        {
            var iconPath = Path.Combine(root, "content", "icons", $"{iconId}.sprite.json");
            Assert.True(File.Exists(iconPath), $"Missing icon '{iconPath}'");
            AssertValidIconJson(iconPath, iconId, paletteNames);
        }
    }

    private static void AssertValidCharacterJson(string path, HashSet<string> paletteNames)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        Assert.Equal(16, root.GetProperty("frameWidth").GetInt32());
        Assert.Equal(24, root.GetProperty("frameHeight").GetInt32());
        Assert.Equal(OpenSandbox2D.Rendering.BodyFrames.Count, root.GetProperty("frameCount").GetInt32());
        var chars = new Dictionary<char, string>();
        foreach (var p in root.GetProperty("chars").EnumerateObject())
        {
            var color = p.Value.GetString() ?? "";
            chars[p.Name[0]] = color;
            if (!string.IsNullOrEmpty(color))
                Assert.Contains(color, paletteNames);
        }

        var rows = root.GetProperty("pixels").EnumerateArray().Select(e => e.GetString() ?? "").ToList();
        Assert.Equal(96, rows.Count);
        foreach (var row in rows)
        {
            Assert.Equal(16 * OpenSandbox2D.Rendering.BodyFrames.Count, row.Length);
            foreach (var ch in row)
                Assert.True(chars.ContainsKey(ch));
        }
    }

    private static void AssertValidIconJson(string path, string expectedId, HashSet<string> paletteNames)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        Assert.Equal(expectedId, root.GetProperty("id").GetString());
        var w = root.GetProperty("width").GetInt32();
        var h = root.GetProperty("height").GetInt32();
        var chars = new Dictionary<char, string>();
        foreach (var p in root.GetProperty("chars").EnumerateObject())
        {
            var color = p.Value.GetString() ?? "";
            chars[p.Name[0]] = color;
            if (!string.IsNullOrEmpty(color))
                Assert.Contains(color, paletteNames);
        }

        var rows = root.GetProperty("pixels").EnumerateArray().Select(e => e.GetString() ?? "").ToList();
        Assert.Equal(h, rows.Count);
        foreach (var row in rows)
        {
            Assert.Equal(w, row.Length);
            foreach (var ch in row)
                Assert.True(chars.ContainsKey(ch));
        }
    }

    [Fact]
    public void UnwitnessedCrime_GeneratesNoWantedLevel()
    {
        var map = MakeOpenMap("town_center", 32, 24);
        var npcWorld = new NpcWorld(Array.Empty<Npc>(), _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        var reported = police.ReportCrime(0, CrimeKind.MurderCivilian, "town_center", 160f, 160f, npcWorld, _ => map);
        Assert.False(reported);
        Assert.False(police.IsWanted(0));
        Assert.Equal(0, police.GetState(0).Stars);
    }

    [Fact]
    public void WitnessedCrime_StartsCallInTimer_AndRaisesWantedWhenComplete()
    {
        var map = MakeOpenMap("town_center", 36, 24);
        var witness = new Npc("civ_1", "", "Civilian", "town_center", 12, 10, 16, "", "fog", PanicKind.Flee, isBackground: true);
        var npcWorld = new NpcWorld([witness], _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        var px = 10 * 16f;
        var py = 10 * 16f;
        var accepted = police.ReportCrime(0, CrimeKind.MurderCivilian, "town_center", px, py, npcWorld, _ => map);
        Assert.True(accepted);
        Assert.False(police.IsWanted(0)); // still in witness call-in window

        var players = new[] { new PlayerObservation(0, "town_center", px, py) };
        var f0 = WorldPerceptionFrame.Create(12f, players);
        police.Tick(in f0, npcWorld, _ => map, 0.2f);
        Assert.Equal(1, police.GetState(0).PendingWitnessCount);
        Assert.True(police.GetState(0).WitnessProgress01 > 0f);
        Assert.Equal(0, police.GetState(0).Stars);

        // Advance past WitnessReportSeconds (2.4s) + dispatch delay
        for (var i = 0; i < 65; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            npcWorld.TickAll(in f, 0.05f);
        }

        var st = police.GetState(0);
        Assert.True(st.IsWanted);
        Assert.True(st.Stars >= 1);
        Assert.True(police.Units.Count >= 1, "Expected militia officer to dispatch after witness call completed.");
    }

    [Fact]
    public void CrimesIgnored_OnAHeldMap_NoWitnessNoWanted_ButOtherMapsStillCount()
    {
        var map = MakeOpenMap("interior_recwell", 36, 24);
        var other = MakeOpenMap("town_center", 36, 24);
        var witness = new Npc("civ_1", "", "Civilian", "interior_recwell", 12, 10, 16, "", "fog", PanicKind.Flee, isBackground: true);
        var bystander = new Npc("civ_2", "", "Civilian", "town_center", 12, 10, 16, "", "fog", PanicKind.Flee, isBackground: true);
        var npcWorld = new NpcWorld([witness, bystander], id => id == "town_center" ? other : map);
        var police = new PoliceSystem(PoliceConfig.Default())
        {
            CrimesIgnored = (_, mapId) => mapId == "interior_recwell"
        };

        var px = 10 * 16f;
        var py = 10 * 16f;
        Assert.False(police.ReportCrime(0, CrimeKind.MurderCivilian, "interior_recwell", px, py, npcWorld, _ => map));
        Assert.False(police.ReportCrime(0, CrimeKind.PublicGunshot, "interior_recwell", px, py, npcWorld, _ => map, forceDirect: true));
        Assert.Equal(0f, npcWorld.GetAgent("civ_1")!.Brain.WitnessReportTimer);
        Assert.False(police.IsWanted(0));

        Assert.True(police.ReportCrime(0, CrimeKind.MurderCivilian, "town_center", px, py, npcWorld, _ => other));
        Assert.True(npcWorld.GetAgent("civ_2")!.Brain.WitnessReportTimer > 0f);
    }

    [Fact]
    public void CrimesIgnored_WhenAHoldStartsMidCall_TheWitnessCallIsDropped()
    {
        var map = MakeOpenMap("interior_recwell", 36, 24);
        var witness = new Npc("civ_1", "", "Civilian", "interior_recwell", 12, 10, 16, "", "fog", PanicKind.Flee, isBackground: true);
        var npcWorld = new NpcWorld([witness], _ => map);
        var held = false;
        var police = new PoliceSystem(PoliceConfig.Default()) { CrimesIgnored = (_, _) => held };

        var px = 10 * 16f;
        var py = 10 * 16f;
        Assert.True(police.ReportCrime(0, CrimeKind.MurderCivilian, "interior_recwell", px, py, npcWorld, _ => map));
        held = true;

        var players = new[] { new PlayerObservation(0, "interior_recwell", px, py) };
        for (var i = 0; i < 80; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            npcWorld.TickAll(in f, 0.05f);
        }

        Assert.False(police.IsWanted(0));
        Assert.Equal(0, police.GetState(0).Stars);
        Assert.Equal(0, police.GetState(0).PendingWitnessCount);
        Assert.Empty(police.Units);
    }

    [Fact]
    public void SilencingWitnessBeforeReportCompletes_PreventsWantedStars()
    {
        var map = MakeOpenMap("town_center", 32, 24);
        var witness = new Npc("civ_1", "", "Civilian", "town_center", 12, 10, 16, "", "fog", PanicKind.Flee, isBackground: true);
        var npcWorld = new NpcWorld([witness], _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        var px = 10 * 16f;
        var py = 10 * 16f;
        police.ReportCrime(0, CrimeKind.AssaultCivilian, "town_center", px, py, npcWorld, _ => map);
        Assert.True(npcWorld.GetAgent("civ_1")!.Brain.WitnessReportTimer > 0f);

        // Eliminate witness before timer completes
        witness.Health.Damage(witness.Health.Max);

        var players = new[] { new PlayerObservation(0, "town_center", px, py) };
        for (var i = 0; i < 60; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
        }

        Assert.False(police.IsWanted(0));
        Assert.Equal(0, police.GetState(0).PendingWitnessCount);
    }

    [Fact]
    public void AssaultAndMurderOfficer_ImmediatelyEscalateLethalResponse()
    {
        var map = MakeOpenMap("moscow", 40, 30);
        var npcWorld = new NpcWorld(Array.Empty<Npc>(), _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        police.ReportCrime(0, CrimeKind.AssaultOfficer, "moscow", 200f, 200f, npcWorld, _ => map);
        var st = police.GetState(0);
        Assert.True(st.Stars >= 2);
        Assert.True(st.LethalAuthorized);

        police.ReportCrime(0, CrimeKind.MurderOfficer, "moscow", 200f, 200f, npcWorld, _ => map);
        Assert.True(st.Stars >= 3);
        Assert.Equal(1, st.OfficersDown);
    }

    [Fact]
    public void Star1_NonLethalPatrol_ArrestsPlayerWithoutShooting()
    {
        var map = MakeOpenMap("town_center", 32, 24);
        var cop = new Npc("police_test_1", "", "Militia Patrolman", "town_center", 11, 10, 16, "", "slateblue",
            PanicKind.Fight, maxHealth: 3, spriteId: "militia_patrol") { IsPolice = true, IsDynamic = true };
        var npcWorld = new NpcWorld([cop], _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        var px = 10 * 16f;
        var py = 10 * 16f;
        police.SetWantedStars(0, 1, "town_center", px, py, npcWorld);
        Assert.False(police.GetState(0).LethalAuthorized);

        var players = new[] { new PlayerObservation(0, "town_center", px, py, GunDrawn: false) };
        var shotsFired = 0;
        var arrested = false;
        var fine = 0;

        // While conscious, standing near an officer does NOT auto-detain (officer must knock player out first)
        for (var i = 0; i < 40; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            npcWorld.TickAll(in f, 0.05f);
            shotsFired += npcWorld.DrainPendingShots().Count;
            Assert.DoesNotContain(police.DrainEvents(), ev => ev.Kind == PoliceEventKind.Arrested);
        }

        Assert.Equal(0, shotsFired);
        Assert.Equal(0f, police.GetState(0).ArrestProgress);
        Assert.True(cop.FightingUnarmed);

        // Once knocked out, the nearby officer detains the player cleanly without shooting
        var knockedOut = new[] { new PlayerObservation(0, "town_center", px, py, GunDrawn: false, IsUnconscious: true) };
        for (var i = 0; i < 80; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, knockedOut);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            npcWorld.TickAll(in f, 0.05f);
            shotsFired += npcWorld.DrainPendingShots().Count;
            foreach (var ev in police.DrainEvents())
            {
                if (ev.Kind == PoliceEventKind.Arrested)
                {
                    arrested = true;
                    fine = ev.Fine;
                }
            }

            if (arrested)
                break;
        }

        Assert.Equal(0, shotsFired);
        Assert.True(arrested, "Expected non-lethal Star 1 officer to detain knocked-out player.");
        Assert.Equal(25, fine);
        Assert.False(police.IsWanted(0));
    }

    [Fact]
    public void ResistingArrestAtStar1_AuthorizesLethalForce_AndEscalates()
    {
        var map = MakeOpenMap("town_center", 32, 24);
        var npcWorld = new NpcWorld(Array.Empty<Npc>(), _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        police.SetWantedStars(0, 1, "town_center", 160f, 160f, npcWorld);
        Assert.False(police.GetState(0).LethalAuthorized);

        police.ReportCrime(0, CrimeKind.ResistingArrest, "town_center", 160f, 160f, npcWorld, _ => map);
        var st = police.GetState(0);
        Assert.True(st.LethalAuthorized);
        Assert.True(st.Stars >= 2);
    }

    [Fact]
    public void Surrender_WhenUnarmedNearOfficer_SucceedsAndClearsWanted()
    {
        var map = MakeOpenMap("town_center", 32, 24);
        var cop = new Npc("police_test_s", "", "Militia Patrolman", "town_center", 13, 10, 16, "", "slateblue",
            PanicKind.Fight) { IsPolice = true, IsDynamic = true };
        var npcWorld = new NpcWorld([cop], _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        var px = 10 * 16f;
        var py = 10 * 16f;
        police.SetWantedStars(0, 2, "town_center", px, py, npcWorld);

        var players = new[] { new PlayerObservation(0, "town_center", px, py, GunDrawn: false) };
        var f = WorldPerceptionFrame.Create(12f, players);
        police.Tick(in f, npcWorld, _ => map, 0.05f);

        Assert.True(police.GetState(0).CanSurrender);
        Assert.True(police.TrySurrender(0, npcWorld, out var fine));
        Assert.Equal(65, fine);
        Assert.False(police.IsWanted(0));
        Assert.Contains(police.DrainEvents(), e => e.Kind == PoliceEventKind.Surrendered && e.Fine == 65);
    }

    [Fact]
    public void BreakingLineOfSight_TransitionsToEvading_AndClearsWantedAfterCooldown()
    {
        var map = MakeOpenMap("town_center", 28, 16);
        // Solid wall down x=14 blocking LOS between left and right halves
        for (var y = 0; y < 16; y++)
            map.Collision[y * 28 + 14] = true;

        var cop = new Npc("police_wall", "", "Militia Patrolman", "town_center", 6, 8, 16, "", "slateblue",
            PanicKind.Fight) { IsPolice = true, IsDynamic = true };
        var npcWorld = new NpcWorld([cop], _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        police.SetWantedStars(0, 1, "town_center", 8 * 16f, 8 * 16f, npcWorld);

        // Player hides completely behind the wall at x=22
        var hidden = new[] { new PlayerObservation(0, "town_center", 22 * 16f, 8 * 16f) };
        var sawEvading = false;
        var escaped = false;

        for (var i = 0; i < 480; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, hidden);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            if (police.GetState(0).Phase == WantedPhase.Evading)
                sawEvading = true;
            if (police.DrainEvents().Any(e => e.Kind == PoliceEventKind.Escaped))
            {
                escaped = true;
                break;
            }
        }

        Assert.True(sawEvading, "Expected player hidden behind wall to enter Evading phase.");
        Assert.True(escaped, "Expected wanted level to clear cleanly after search cooldown.");
        Assert.False(police.IsWanted(0));
    }

    [Fact]
    public void WardrobeDisguise_WhileEvading_DropsStarAndCutsCooldown()
    {
        var map = MakeOpenMap("town_center", 24, 16);
        var npcWorld = new NpcWorld(Array.Empty<Npc>(), _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        police.SetWantedStars(0, 3, "town_center", 100f, 100f, npcWorld);
        var st = police.GetState(0);
        // While Active (spotted), changing look has no stealth bonus
        Assert.False(police.NotifyAppearanceChanged(0));

        // Switch to Evading
        st.Phase = WantedPhase.Evading;
        st.EvadeRemaining = 30f;
        Assert.True(police.NotifyAppearanceChanged(0));
        Assert.Equal(2, st.Stars);
        Assert.True(st.EvadeRemaining < 15f);
        // Only once per chase
        Assert.False(police.NotifyAppearanceChanged(0));
    }

    [Fact]
    public void DoorBreach_WitnessedEntry_MovesPursuingOfficerIntoInterior()
    {
        var town = MakeOpenMap("town_center", 32, 24, [new Door(10, 8, "interior_bar", 5, 8)]);
        var bar = MakeOpenMap("interior_bar", 14, 12, [new Door(5, 10, "town_center", 10, 9)]);
        var maps = new Dictionary<string, TileMap>(StringComparer.OrdinalIgnoreCase)
        {
            ["town_center"] = town,
            ["interior_bar"] = bar
        };
        TileMap? Lookup(string id) => maps.TryGetValue(id, out var m) ? m : null;

        var npcWorld = new NpcWorld(Array.Empty<Npc>(), Lookup);
        var police = new PoliceSystem(PoliceConfig.Default());

        // Start a 2-star chase in town_center and dispatch a unit
        police.SetWantedStars(0, 2, "town_center", 10 * 16f, 10 * 16f, npcWorld);
        var townPlayer = new[] { new PlayerObservation(0, "town_center", 10 * 16f, 10 * 16f) };
        for (var i = 0; i < 20; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, townPlayer);
            police.Tick(in f, npcWorld, Lookup, 0.05f);
        }
        Assert.True(police.Units.Count >= 1);

        // Player ducks through the bar door while spotted
        police.NotifyPlayerUsedDoor(0, "town_center", 10, 8, "interior_bar", 5, 8, npcWorld);
        Assert.True(police.GetState(0).DoorEntryWitnessed);

        // Advance time inside interior_bar until officer breaches through door
        var barPlayer = new[] { new PlayerObservation(0, "interior_bar", 8 * 16f, 4 * 16f) };
        var breached = false;
        for (var i = 0; i < 80; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, barPlayer);
            police.Tick(in f, npcWorld, Lookup, 0.05f);
            if (police.DrainEvents().Any(e => e.Kind == PoliceEventKind.OfficerBreached))
            {
                breached = true;
                break;
            }
        }

        Assert.True(breached, "Expected pursuing officer who witnessed door entry to breach interior.");
        Assert.Contains(npcWorld.OnMap("interior_bar"), n => n.IsPolice);
    }

    [Fact]
    public void MultiPlayer_WantedState_IsolatesPlayersById()
    {
        var map = MakeOpenMap("town_center", 32, 24);
        var npcWorld = new NpcWorld(Array.Empty<Npc>(), _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        police.ReportCrime(0, CrimeKind.MurderOfficer, "town_center", 160f, 160f, npcWorld, _ => map);

        Assert.True(police.IsWanted(0));
        Assert.True(police.GetState(0).Stars >= 3);
        Assert.False(police.IsWanted(1));
        Assert.Equal(0, police.GetState(1).Stars);
    }

    [Fact]
    public void PoliceSpawner_PicksWalkableOffscreenOutdoors_AndDoorApronIndoors()
    {
        var town = MakeOpenMap("town_center", 60, 40);
        var townNav = new NavGrid(town);
        var rng = new Random(7);

        var okOut = PoliceSpawner.TryChooseSpawnTile(town, townNav, 30 * 16f, 20 * 16f, Array.Empty<Npc>(), rng,
            out var ox, out var oy, out var outDoor);
        Assert.True(okOut);
        Assert.False(outDoor);
        Assert.False(townNav.IsBlocked(ox, oy));
        var (wx, wy) = townNav.TileCenter(ox, oy);
        var dist = MathF.Sqrt((wx - 30 * 16f) * (wx - 30 * 16f) + (wy - 20 * 16f) * (wy - 20 * 16f));
        Assert.True(dist >= 180f, $"Outdoor officer spawned too close to player ({dist:0}px)");

        var room = MakeOpenMap("interior_bar", 18, 12, [new Door(9, 11, "town_center", 20, 20)]);
        var roomNav = new NavGrid(room);
        var okIn = PoliceSpawner.TryChooseSpawnTile(room, roomNav, 4 * 16f, 4 * 16f, Array.Empty<Npc>(), rng,
            out var ix, out var iy, out var inDoor);
        Assert.True(okIn);
        Assert.True(inDoor);
        Assert.False(roomNav.IsBlocked(ix, iy));
        Assert.True(Math.Abs(ix - 9) + Math.Abs(iy - 10) <= 2, $"Interior spawn ({ix},{iy}) should be at exit door apron (9,10).");
    }

    [Fact]
    public void DetentionTransition_Lifecycle_FiresMidpointExactlyOnce()
    {
        var t = new DetentionTransition();
        Assert.False(t.Active);
        Assert.True(t.TryStart("DETAINED", "Fine: $65"));
        Assert.False(t.TryStart("DUPLICATE", ""));
        Assert.True(t.Active);

        var triggers = 0;
        var sawFullBlack = false;
        for (var i = 0; i < 200 && t.Active; i++)
        {
            if (t.Update(0.05f))
                triggers++;
            if (t.Alpha >= 0.99f)
                sawFullBlack = true;
        }

        Assert.Equal(1, triggers);
        Assert.True(sawFullBlack);
        Assert.False(t.Active);
    }

    [Fact]
    public void FirstPublicGunshotWitnessCall_RaisesStar1OnFirstCompletion()
    {
        var cfg = PoliceConfig.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "police.json"));
        var map = MakeOpenMap("town_center", 36, 24);
        var witness = new Npc("civ_w1", "", "Civilian", "town_center", 12, 10, 16, "", "fog", PanicKind.Flee, isBackground: true);
        var npcWorld = new NpcWorld([witness], _ => map);
        var police = new PoliceSystem(cfg);

        var px = 10 * 16f;
        var py = 10 * 16f;
        Assert.True(police.ReportCrime(0, CrimeKind.PublicGunshot, "town_center", px, py, npcWorld, _ => map));
        Assert.False(police.IsWanted(0));

        var players = new[] { new PlayerObservation(0, "town_center", px, py, WeaponEquipped: true) };
        for (var i = 0; i < 65; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            npcWorld.TickAll(in f, 0.05f);
        }

        var st = police.GetState(0);
        Assert.True(st.IsWanted, "First completed witness call for a public gunshot must trigger Star 1.");
        Assert.Equal(1, st.Stars);
        Assert.True(police.Units.Count >= 1);
    }

    [Fact]
    public void Star1_ArmedPlayer_IsNotDetained_HoldsStandoffUntilUnarmed()
    {
        var cfg = PoliceConfig.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "police.json"));
        var map = MakeOpenMap("town_center", 32, 24);
        var cop = new Npc("police_standoff", "", "Militia Patrolman", "town_center", 11, 10, 16, "", "slateblue",
            PanicKind.Fight, maxHealth: 3, spriteId: "militia_patrol") { IsPolice = true, IsDynamic = true };
        var npcWorld = new NpcWorld([cop], _ => map);
        var police = new PoliceSystem(cfg);

        var px = 10 * 16f;
        var py = 10 * 16f;
        police.SetWantedStars(0, 1, "town_center", px, py, npcWorld);

        // Armed (weapon selected in hotbar, even after auto-holster stance fades) -> NOT detained, officer holds standoff
        var armed = new[] { new PlayerObservation(0, "town_center", px, py, GunDrawn: false, WeaponEquipped: true) };
        var shotsFired = 0;
        for (var i = 0; i < 50; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, armed);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            npcWorld.TickAll(in f, 0.05f);
            shotsFired += npcWorld.DrainPendingShots().Count;
        }

        Assert.Equal(0, shotsFired);
        Assert.Equal(0f, police.GetState(0).ArrestProgress);
        Assert.False(police.GetState(0).CanSurrender);
        Assert.True(police.GetState(0).ArmedStandoff);
        Assert.False(cop.WeaponHolstered);
        Assert.True(police.IsWanted(0));

        // Now player switches to an unarmed slot -> officer holsters and moves in to subdue unarmed (no auto-detain while conscious)
        var unarmed = new[] { new PlayerObservation(0, "town_center", px, py, GunDrawn: false, WeaponEquipped: false) };
        for (var i = 0; i < 30; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, unarmed);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            npcWorld.TickAll(in f, 0.05f);
            shotsFired += npcWorld.DrainPendingShots().Count;
            Assert.DoesNotContain(police.DrainEvents(), e => e.Kind == PoliceEventKind.Arrested);
        }

        Assert.True(cop.WeaponHolstered);
        Assert.True(cop.FightingUnarmed);

        // Once knocked out -> officer detains cleanly!
        var unarmedKo = new[] { new PlayerObservation(0, "town_center", px, py, GunDrawn: false, WeaponEquipped: false, IsUnconscious: true) };
        var arrested = false;
        for (var i = 0; i < 100; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, unarmedKo);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            npcWorld.TickAll(in f, 0.05f);
            shotsFired += npcWorld.DrainPendingShots().Count;
            if (police.DrainEvents().Any(e => e.Kind == PoliceEventKind.Arrested))
            {
                arrested = true;
                break;
            }
        }

        Assert.Equal(0, shotsFired);
        Assert.True(arrested, "Expected officer to detain once the unarmed player is knocked out.");
        Assert.False(police.IsWanted(0));
    }

    [Fact]
    public void Star2_UnarmedPlayer_IsApproachedAndDetained_InsteadOfShot()
    {
        var cfg = PoliceConfig.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "police.json"));
        var map = MakeOpenMap("town_center", 32, 24);
        var cop = new Npc("police_s2_detain", "", "Militia Patrolman", "town_center", 15, 10, 16, "", "slateblue",
            PanicKind.Fight, maxHealth: 3, spriteId: "militia_patrol") { IsPolice = true, IsDynamic = true };
        var npcWorld = new NpcWorld([cop], _ => map);
        var police = new PoliceSystem(cfg);

        var px = 10 * 16f;
        var py = 10 * 16f;
        police.SetWantedStars(0, 2, "town_center", px, py, npcWorld);
        Assert.True(police.GetState(0).LethalAuthorized);

        var unarmed = new[] { new PlayerObservation(0, "town_center", px, py, GunDrawn: false, WeaponEquipped: false) };
        var shotsFired = 0;
        var arrested = false;
        var fine = 0;
        // Approaches unarmed without shooting and without auto-detaining while player is still conscious
        for (var i = 0; i < 60; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, unarmed);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            npcWorld.TickAll(in f, 0.05f);
            shotsFired += npcWorld.DrainPendingShots().Count;
            Assert.DoesNotContain(police.DrainEvents(), ev => ev.Kind == PoliceEventKind.Arrested);
        }

        Assert.Equal(0, shotsFired);
        Assert.True(cop.FightingUnarmed);

        // Once knocked out, officer detains and collects the Star 2 fine
        var unarmedKo = new[] { new PlayerObservation(0, "town_center", px, py, GunDrawn: false, WeaponEquipped: false, IsUnconscious: true) };
        for (var i = 0; i < 120; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, unarmedKo);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            npcWorld.TickAll(in f, 0.05f);
            shotsFired += npcWorld.DrainPendingShots().Count;
            foreach (var ev in police.DrainEvents())
            {
                if (ev.Kind == PoliceEventKind.Arrested)
                {
                    arrested = true;
                    fine = ev.Fine;
                }
            }

            if (arrested)
                break;
        }

        Assert.Equal(0, shotsFired);
        Assert.True(arrested, "Expected Star 2 officer to detain unarmed player once knocked out.");
        Assert.Equal(65, fine);
        Assert.False(police.IsWanted(0));
    }

    [Fact]
    public void Star2_ArmedPlayer_IsEngagedLethally_AndNotDetained()
    {
        var cfg = PoliceConfig.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "police.json"));
        var map = MakeOpenMap("town_center", 32, 24);
        var cop = new Npc("police_s2_armed", "", "Militia Patrolman", "town_center", 11, 10, 16, "", "slateblue",
            PanicKind.Fight, maxHealth: 3, spriteId: "militia_patrol") { IsPolice = true, IsDynamic = true };
        var npcWorld = new NpcWorld([cop], _ => map);
        var police = new PoliceSystem(cfg);

        var px = 10 * 16f;
        var py = 10 * 16f;
        police.SetWantedStars(0, 2, "town_center", px, py, npcWorld);

        var armed = new[] { new PlayerObservation(0, "town_center", px, py, GunDrawn: true, WeaponEquipped: true) };
        var shotsFired = 0;
        var arrested = false;
        for (var i = 0; i < 40; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, armed);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
            npcWorld.TickAll(in f, 0.05f);
            shotsFired += npcWorld.DrainPendingShots().Count;
            if (police.DrainEvents().Any(e => e.Kind == PoliceEventKind.Arrested))
                arrested = true;
        }

        Assert.False(arrested, "Armed player at Star 2 must not be peacefully detained.");
        Assert.Equal(0f, police.GetState(0).ArrestProgress);
        Assert.True(shotsFired > 0, "Expected Star 2 officer to engage armed suspect with gunfire.");
    }

    [Fact]
    public void DisabledPolice_IgnoresCrimesWitnessesAndTick()
    {
        var map = MakeOpenMap("town_center", 36, 24);
        var witness = new Npc("civ_1", "", "Civilian", "town_center", 12, 10, 16, "", "fog", PanicKind.Flee, isBackground: true);
        var officer = new Npc("sergeant_kovalyov", "", "Sgt. Kovalyov", "town_center", 11, 10, 16, "", "slate", PanicKind.Fight);
        var npcWorld = new NpcWorld([witness, officer], _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());
        police.SetEnabled(false, npcWorld);

        var px = 10 * 16f;
        var py = 10 * 16f;
        Assert.False(police.ReportCrime(0, CrimeKind.MurderOfficer, "town_center", px, py, npcWorld, _ => map, forceDirect: true));
        police.AddHeat(0, 150f, "town_center", px, py, npcWorld);
        police.SetWantedStars(0, 4, "town_center", px, py, npcWorld);
        Assert.False(police.NotifyAppearanceChanged(0));
        Assert.False(police.TrySurrender(0, npcWorld, out _));

        var players = new[] { new PlayerObservation(0, "town_center", px, py, GunDrawn: true, WeaponEquipped: true) };
        var frame = WorldPerceptionFrame.Create(12f, players);
        police.Tick(in frame, npcWorld, _ => map, 1f);

        Assert.False(police.IsWanted(0));
        Assert.Equal(0, police.GetState(0).Stars);
        Assert.Equal(0, police.GetState(0).PendingWitnessCount);
        Assert.Empty(police.Units);
        Assert.Empty(police.DrainEvents());
    }

    [Fact]
    public void DisablingPoliceMidChase_ClearsAllPlayersDespawnsOfficersAndCalmsExisting()
    {
        var map = MakeOpenMap("town_center", 40, 30);
        var witness = new Npc("civ_w", "", "Civilian", "town_center", 14, 10, 16, "", "fog", PanicKind.Flee, isBackground: true);
        var officer = new Npc("sergeant_kovalyov", "", "Sgt. Kovalyov", "town_center", 11, 10, 16, "", "slate", PanicKind.Fight);
        var npcWorld = new NpcWorld([witness, officer], _ => map);
        var police = new PoliceSystem(PoliceConfig.Default());

        var px = 10 * 16f;
        var py = 10 * 16f;
        police.SetWantedStars(0, 3, "town_center", px, py, npcWorld);
        police.SetWantedStars(101, 2, "town_center", px + 32f, py, npcWorld);
        npcWorld.GetAgent("civ_w")!.Brain.WitnessReportTimer = 2f;
        npcWorld.GetAgent("civ_w")!.Brain.WitnessedCrimePlayerId = 0;

        var players = new[]
        {
            new PlayerObservation(0, "town_center", px, py, WeaponEquipped: true),
            new PlayerObservation(101, "town_center", px + 32f, py, WeaponEquipped: true)
        };
        for (var i = 0; i < 25; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, npcWorld, _ => map, 0.05f);
        }

        Assert.True(police.Units.Count >= 1);
        Assert.True(officer.Alerted);

        police.SetEnabled(false, npcWorld);

        Assert.False(police.Enabled);
        Assert.False(police.IsWanted(0));
        Assert.False(police.IsWanted(101));
        Assert.Empty(police.Units);
        Assert.DoesNotContain(npcWorld.All, n => n.IsDynamic && n.IsPolice);
        Assert.Equal(0f, npcWorld.GetAgent("civ_w")!.Brain.WitnessReportTimer);
        Assert.False(officer.Alerted);
        Assert.False(npcWorld.GetAgent("sergeant_kovalyov")!.Brain.IsPoliceOfficer);
    }
}
