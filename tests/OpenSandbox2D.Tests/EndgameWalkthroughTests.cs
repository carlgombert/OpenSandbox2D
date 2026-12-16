using OpenSandbox2D.Combat.Encounters;
using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Story;
using OpenSandbox2D.World.Critters;
using OpenSandbox2D.World.Stacks;

namespace OpenSandbox2D.Tests;

/// <summary>
/// Plays the Moscow chapters through the real content: beats fire where the player stands, cutscenes set their
/// flags and hand over their items, spots are used, and dialogue choices and fights are stood in for by the flags
/// they set. A broken link anywhere in the chain (a typo'd flag, a beat that can never fire) fails here.
/// </summary>
public sealed class EndgameWalkthroughTests
{
    private sealed class State : IStoryState
    {
        public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Items { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Stats { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string MapId { get; set; } = "terminus";
        public int Day { get; set; } = 3;
        public float Hour { get; set; } = 12f;
        public float PlayerTileX { get; set; }
        public float PlayerTileY { get; set; }
        public int Cash { get; set; }

        IEnumerable<string> IStoryState.Flags => Flags;
        public bool HasFlag(string flag) => Flags.Contains(flag);
        public void SetFlag(string flag) => Flags.Add(flag);
        public void ClearFlag(string flag) => Flags.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => Items.GetValueOrDefault(itemId) >= minCount;
        public string HeldItem { get; set; } = "";
        public HashSet<string> Dead { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool IsNpcDead(string npcId) => Dead.Contains(npcId);
        public int GetStat(string statId) => Stats.GetValueOrDefault(statId);
        public void AddStat(string statId, int delta) => Stats[statId] = GetStat(statId) + delta;
    }

    private readonly string _content = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");
    private StoryDirector _story;
    private StoryWorld _world;
    private bool _freePlay;
    private readonly CutsceneCatalog _cutscenes;
    private readonly EncounterCatalog _encounters;
    private readonly State _s = new();
    private readonly List<string> _played = new();
    private readonly List<string> _resetMaps = new();

    public EndgameWalkthroughTests()
    {
        _story = StoryLoader.LoadFromDirectory(Path.Combine(_content, "story"));
        _world = StoryWorld.LoadFromDirectory(Path.Combine(_content, "story"));
        _cutscenes = CutsceneCatalog.LoadFromDirectory(Path.Combine(_content, "cutscenes"));
        _encounters = EncounterCatalog.LoadFromFile(Path.Combine(_content, "data", "encounters.json"));
    }

    private void Give(string id, int n = 1) => _s.Items[id] = _s.Items.GetValueOrDefault(id) + n;
    private void Take(string id, int n = 1) => _s.Items[id] = Math.Max(0, _s.Items.GetValueOrDefault(id) - n);

    private void Host(IEnumerable<StoryEffect> effects)
    {
        foreach (var e in effects)
        {
            switch (e)
            {
                case GiveItemEffect g: Give(g.ItemId, g.Count); break;
                case TakeItemEffect t: Take(t.ItemId, t.Count); break;
                case GiveCashEffect c: _s.Cash += c.Amount; break;
                case TakeCashEffect c: _s.Cash = Math.Max(0, _s.Cash - c.Amount); break;
                case CashInEffect c:
                    _s.Cash += _s.Items.GetValueOrDefault(c.ItemId) * c.Each;
                    _s.Items[c.ItemId] = 0;
                    break;
                case SetFlagEffect f: _s.SetFlag(f.Flag); break;
                case ClearFlagEffect f: _s.ClearFlag(f.Flag); break;
                case CutsceneEffect c: Play(c.CutsceneId); break;
                case ResetMapNpcsEffect r: _resetMaps.Add(r.MapId); break;
            }
        }
    }

    /// <summary>Runs a cutscene's effects on the state, as a full play (or a skip) would.</summary>
    private void Play(string id)
    {
        Assert.True(_cutscenes.TryGet(id, out var script), $"cutscene {id}");
        _played.Add(id);
        foreach (var step in Flatten(script!.Steps))
        {
            switch (step)
            {
                case IfFlagStep cond:
                    break;
                case SetFlagStep f when f.Value: _s.SetFlag(f.Flag); break;
                case SetFlagStep f: _s.ClearFlag(f.Flag); break;
                case GiveItemStep g: Give(g.ItemId, g.Count); break;
                case LoadMapStep m:
                    _s.MapId = m.MapId;
                    if (m.SpawnX is { } x && m.SpawnY is { } y)
                        (_s.PlayerTileX, _s.PlayerTileY) = (x, y);
                    break;
                case SetTimeStep t:
                    if (t.Next) _s.Day++;
                    _s.Hour = t.Hour;
                    break;
            }
        }
    }

    /// <summary>Stand somewhere: missions update and every beat that can fire there plays.</summary>
    private void At(string map, float x, float y, float? hour = null)
    {
        _s.MapId = map;
        (_s.PlayerTileX, _s.PlayerTileY) = (x, y);
        if (hour is { } h) _s.Hour = h;
        Settle();
    }

    private void Settle()
    {
        for (var i = 0; i < 20; i++)
        {
            var update = _story.Update(_s);
            Host(update.HostEffects);
            var beat = _story.NextBeat(_s, out var host);
            if (beat is null && update.IsEmpty)
                return;
            if (beat is null)
                continue;
            Host(host);
            if (beat.Cutscene is { } c)
                Play(c);
        }
    }

    private void Choose(params string[] flags)
    {
        foreach (var f in flags) _s.SetFlag(f);
        Settle();
    }

    private void Use(string spotId)
    {
        var spot = _world.Shown(_s).SingleOrDefault(x => x.Id == spotId);
        Assert.True(spot is not null, $"spot {spotId} not shown on {_s.MapId} with {string.Join(",", _s.Flags.Where(f => !f.StartsWith("beat_")))}");
        Assert.Null(StoryWorld.Use(spot!, _s, out var effects));
        Host(effects);
        if (spot!.Cutscene is { } c)
            Play(c);
        Settle();
    }

    private void Blocked(string spotId)
    {
        var spot = _world.Shown(_s).SingleOrDefault(x => x.Id == spotId);
        Assert.True(spot is not null, $"spot {spotId} not shown");
        Assert.NotNull(StoryWorld.Use(spot!, _s, out _));
    }

    /// <summary>From here on, play as a free-play save: only content marked <c>"freePlay": true</c> runs.</summary>
    private void AsFreePlay()
    {
        _freePlay = true;
        _story = _story.FreePlayOnly();
        _world = _world.FreePlayOnly();
    }

    private void Win(string encounter, params string[] groups)
    {
        var def = _encounters.Find(encounter);
        Assert.True(def is not null, $"encounter {encounter}");
        Assert.True(!_freePlay || def!.FreePlay, $"encounter {encounter} does not run in free play");
        Assert.True(def!.When.Evaluate(_s), $"encounter {encounter} is not running");
        foreach (var g in groups)
        {
            Assert.Contains(def.Groups, x => x.Id == g);
            _s.SetFlag(def.GroupClearFlag(g));
        }

        if (def.EndWhen is null)
            _s.SetFlag(def.DoneFlag);
        Settle();
    }

    private bool Done(string mission) => StoryDirector.IsDone(_story.Find(mission)!, _s);

    [Fact]
    public void FreePlay_RunsOnlyMarkedContent()
    {
        var story = _story.FreePlayOnly();
        var world = _world.FreePlayOnly();
        Assert.Contains(story.Missions, m => m.Id == "leg_day");
        Assert.All(story.Missions, m => Assert.True(m.FreePlay, m.Id));
        Assert.All(story.Beats, b => Assert.True(b.FreePlay, b.Id));
        Assert.All(world.Spots, x => Assert.True(x.FreePlay, x.Id));
        Assert.DoesNotContain(story.Beats, b => b.Id == "prologue");
        Assert.Empty(world.Locks);

        // a free-play beat or spot only plays cutscenes; whatever it needs must run in free play too
        foreach (var e in _encounters.All.Where(x => x.Map == "interior_recwell"))
            Assert.True(e.FreePlay, e.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegDay_ToTheRec_ClearIt_Squat(bool freePlay)
    {
        if (freePlay)
            AsFreePlay();
        var presence = StoryPresence.LoadFromFile(Path.Combine(_content, "story", "presence.json"));
        bool RegularsIn() => presence.IsPresent("bg_rec_bench", _s, story: !freePlay);
        Assert.True(RegularsIn());                                // a normal day at the rec
        bool PoliceHeld(string map) => _story.Missions.Any(m => m.HoldsPolice(map) && StoryDirector.IsActive(m, _s));
        Assert.False(PoliceHeld("interior_recwell"));

        At("town_center", 99, 21, 14f);
        Assert.False(_s.HasItem("smg"));
        Choose("met_carl", "carl_lift_started");                  // Carl: "Let's go. Just the lift."
        Assert.Contains("interior_recwell", _resetMaps);          // RecWell NPCs reset at mission start
        Assert.Contains("to_the_rec", _played);
        Assert.Equal("interior_recwell", _s.MapId);
        Assert.True(_s.HasItem("smg"));                           // Carl hands over his PPSh for the mission
        Assert.False(RegularsIn());                               // the fight's own people take the machines

        // every machine taken: the regulars stand calm at their posts until someone asks or someone shoots
        var fight = _encounters.Find("recwell")!;
        var regulars = fight.Groups.Single();
        Assert.True(fight.When.Evaluate(_s));
        Assert.False(regulars.CalmUntil!.Evaluate(_s));
        Assert.True(PoliceHeld("interior_recwell"));              // nobody calls the militia about the rec
        Assert.False(PoliceHeld("town_center"));                  // ...but the rest of town still does

        At("interior_recwell", 8, 7.4f);
        Assert.DoesNotContain(_world.Shown(_s), x => x.Id == "recwell_squat");
        Use("recwell_ask_rack");
        Assert.Contains("recwell_all_taken", _played);
        Assert.True(regulars.CalmUntil.Evaluate(_s));
        Assert.DoesNotContain(_world.Shown(_s), x => x.Id == "recwell_ask_rack");

        string Next() => StoryDirector.OpenObjectives(_story.Find("leg_day")!, _s).Single().Id;
        Assert.Equal("draw_smg", Next());                         // "Switch to Carl's sub machine gun."
        var legDay = _story.Find("leg_day")!;
        Assert.Equal("SWITCH TO THE SUB MACHINE GUN", legDay.Objectives.Single(o => o.Id == "draw_smg").CalloutEn);
        Assert.Equal("AIR THIS PLACE OUT", legDay.Objectives.Single(o => o.Id == "clear_rec").CalloutEn);
        _s.HeldItem = "smg";
        Settle();
        Assert.Equal("clear_rec", Next());                        // "Air this place out."
        _s.HeldItem = "";
        Settle();
        Assert.Equal("clear_rec", Next());                        // latched: putting it away doesn't go back

        Win("recwell");
        Use("recwell_squat");
        Choose("leg_day_done");                                   // the squat minigame's onWin
        Assert.Contains("leg_day_after", _played);
        Assert.DoesNotContain("leg_day_after_alone", _played);
        Assert.True(_s.HasFlag("carl_walter_next"));
        Assert.True(Done("leg_day"));
        Assert.False(_s.HasItem("smg"));                          // Carl took his PPSh back at the end of the mission
        Assert.False(PoliceHeld("interior_recwell"));
        Assert.DoesNotContain(_world.Shown(_s), x => x.Id.StartsWith("recwell_", StringComparison.Ordinal));
        Assert.False(RegularsIn());                               // nobody walks back in while you stand there

        At("town_center", 102, 61);
        At("interior_recwell", 15, 14);
        Assert.True(RegularsIn());                                // next time you come in, the regulars are back
    }

    /// <summary>Plays Leg Day from the moment the mission starts to the moment it is done.</summary>
    private void ClearTheRecAndSquat()
    {
        Assert.Equal("interior_recwell", _s.MapId);
        At("interior_recwell", 8, 7.4f);
        Use("recwell_ask_rack");
        Win("recwell");
        Use("recwell_squat");
        Choose("leg_day_done");
    }

    [Fact]
    public void LegDay_FreePlay_PlayAndReplayFromTheJournal()
    {
        AsFreePlay();
        At("town_center", 40, 40, 14f);
        var legDay = _story.Find("leg_day")!;

        // never met Carl: the journal still offers the mission
        var entry = Assert.Single(Journal.Build(_story, _s, replays: true), e => e.Id == "leg_day");
        Assert.Equal(JournalStatus.Available, entry.Status);
        Assert.True(entry.CanReplay);
        Assert.Null(entry.Current);                               // no map marker for a mission that has not started
        Assert.DoesNotContain(Journal.Build(_story, _s), e => e.Id == "leg_day");   // replays off: hidden as before

        for (var round = 1; round <= 2; round++)
        {
            Host(_story.Replay(legDay, _s).HostEffects);
            Settle();
            Assert.True(StoryDirector.IsActive(legDay, _s), $"round {round}");
            Assert.False(StoryDirector.CanReplay(legDay, _s));   // no restart while it runs
            Assert.Equal(round, _played.Count(c => c == "to_the_rec"));
            Assert.Equal(1, _s.Items.GetValueOrDefault("smg"));   // Carl lends the PPSh each time
            Assert.False(_s.HasFlag(_encounters.Find("recwell")!.DoneFlag));

            ClearTheRecAndSquat();
            Assert.True(Done("leg_day"), $"round {round}");
            Assert.Equal(round, _played.Count(c => c == "leg_day_after"));
            Assert.Equal(0, _s.Items.GetValueOrDefault("smg"));

            entry = Journal.Build(_story, _s, replays: true).Single(e => e.Id == "leg_day");
            Assert.Equal(JournalStatus.Done, entry.Status);
            Assert.True(entry.CanReplay);
        }
    }

    [Fact]
    public void Replays_OnlyOnFreePlayMissions_AndAlwaysRestart()
    {
        foreach (var m in _story.Missions.Where(m => m.Replay is not null))
        {
            Assert.True(m.FreePlay, $"{m.Id}: replay is a free-play feature, so the mission must run in free play");
            Assert.True(m.Replay!.Start.Count > 0, $"{m.Id}: replay.start must start the mission again");
        }

        Assert.NotNull(_story.Find("leg_day")!.Replay);
    }

    [Fact]
    public void MissionReplay_ClearsExactFlagsAndPrefixes()
    {
        var m = MissionDef.Parse("""
            { "id": "r", "title": "R", "group": "side", "start": { "flag": "go" },
              "replay": { "clear": ["go", "seen", "enc_r_*"], "start": [{ "setFlag": "go" }] },
              "objectives": [{ "id": "a", "en": "A", "done": { "flag": "seen" } }] }
            """, "test");
        var story = new StoryDirector(new[] { m }, Array.Empty<StoryBeat>());
        foreach (var f in new[] { "go", "seen", "enc_r_done", "enc_r_x_clear", "enc_q_done", "mission_r_a", "mission_r_done" })
            _s.SetFlag(f);

        Assert.True(StoryDirector.CanReplay(m, _s));
        Assert.Empty(story.Replay(m, _s).HostEffects);
        Assert.Equal(new[] { "enc_q_done", "go" }, _s.Flags.Order().ToArray());
        story.Update(_s);
        Assert.True(StoryDirector.IsActive(m, _s));

        Assert.Throws<InvalidDataException>(() => MissionDef.Parse("""
            { "id": "bad", "title": "B", "replay": { "clear": ["a*b"] },
              "objectives": [{ "id": "a", "en": "A", "done": { "flag": "x" } }] }
            """, "test"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegDay_ShootingFirst_SkipsTheAsk(bool freePlay)
    {
        if (freePlay)
            AsFreePlay();
        At("town_center", 99, 21, 14f);
        Choose("met_carl", "carl_lift_started");
        At("interior_recwell", 8, 7.4f);
        var fight = _encounters.Find("recwell")!;
        Choose(fight.GroupRousedFlag("regulars"));                // the game sets this when a calm group wakes up
        Assert.True(fight.Groups.Single().CalmUntil!.Evaluate(_s));
        Assert.DoesNotContain(_world.Shown(_s), x => x.Id == "recwell_ask_rack");
        Assert.DoesNotContain("recwell_all_taken", _played);
        Win("recwell");
        Use("recwell_squat");
        Choose("leg_day_done");
        Assert.True(Done("leg_day"));
        Assert.False(_s.HasItem("smg"));
    }

    [Fact]
    public void FreePlay_SideMissionsDefaultOn_AndJobBoardWorksWithoutStoryFlags()
    {
        // Side and job missions default to FreePlay = true unless explicitly opted out.
        var side = MissionDef.Parse("""
            { "id": "s1", "title": "Side", "group": "side",
              "objectives": [{ "id": "o", "en": "Do it", "done": { "flag": "ok" } }] }
            """, "test");
        var optedOut = MissionDef.Parse("""
            { "id": "s2", "title": "Story Only Side", "group": "side", "freePlay": false,
              "objectives": [{ "id": "o", "en": "Do it", "done": { "flag": "ok" } }] }
            """, "test");
        var main = MissionDef.Parse("""
            { "id": "m1", "title": "Main", "group": "main",
              "objectives": [{ "id": "o", "en": "Do it", "done": { "flag": "ok" } }] }
            """, "test");
        Assert.True(side.FreePlay);
        Assert.False(optedOut.FreePlay);
        Assert.False(main.FreePlay);

        // Moscow Job Board interaction and its 3 jobs work in Free Play without dolgov_met.
        AsFreePlay();
        At("moscow", 70, 19);
        Assert.Contains(_world.Shown(_s), x => x.Id == "job_board");
        Use("job_board");
        Choose("job_porter_active", "job_courier_active", "job_queue_active");

        At("interior_moscow_station", 36, 18);
        Use("porter_pickup");
        Assert.True(_s.HasItem("porter_suitcases"));

        At("moscow", 135, 23);
        Use("courier_pickup");
        Assert.True(_s.HasItem("courier_envelope"));

        At("interior_moscow_registry", 6, 6);
        Assert.Contains(_world.Shown(_s), x => x.Id == "queue_job");
    }

    [Fact]
    public void StarterKit_ContainsOnlyPistol()
    {
        var kit = OpenSandbox2D.Economy.StarterKit.LoadFromFile(Path.Combine(_content, "data", "starter_kit.json"));
        var item = Assert.Single(kit);
        Assert.Equal("pistol", item.Id);
        Assert.Equal(1, item.Count);
    }

    [Fact]
    public void LegDay_PreservesPlayerOwnedSmg()
    {
        AsFreePlay();
        Give("smg", 1);
        At("town_center", 99, 21, 14f);
        Choose("met_carl", "carl_lift_started");
        Assert.Equal(2, _s.Items["smg"]);
        At("interior_recwell", 8, 7.4f);
        Use("recwell_ask_rack");
        Win("recwell");
        Use("recwell_squat");
        Choose("leg_day_done");
        Assert.True(Done("leg_day"));
        Assert.Equal(1, _s.Items["smg"]);
    }

    [Fact]
    public void Moscow_PageTwo_ThroughTheHeist()
    {
        // ---- Chapter 4: up on the Express, the Registry, Space 14, stuck
        _s.SetFlag("will_moscow_discovered");
        Give("moscow_registry_slip");
        At("terminus", 28, 8);
        Assert.Contains("terminus_departure", _played);
        Assert.True(_s.HasItem("pavel_complaint_letter"));

        At("interior_moscow_station", 10, 15, 9f);
        Assert.Contains("moscow_arrival", _played);
        Assert.False(_s.HasItem("pavel_complaint_letter"));

        At("moscow", 39, 30);
        Assert.Contains("kovalyov_stop", _played);

        At("interior_moscow_registry", 34, 8);
        Choose("fyodor_will_asked");
        Assert.Contains("the_rest_of_the_will", _played);
        Assert.True(_s.HasItem("deed_space_14"));
        Assert.True(Done("page_two"));

        At("moscow", 165, 32);
        Assert.Contains("parking_space_14", _played);
        Assert.True(_s.HasFlag("moscow_blockade"));
        Assert.True(Done("space_14"));

        At("interior_moscow_station", 19.5f, 15);
        Assert.Contains("the_blockade", _played);

        // the jobs: porter (heavy suitcases to Lyuda), courier, the queue
        Choose("job_porter_active");
        At("interior_moscow_station", 36, 18);
        Use("porter_pickup");
        Assert.True(_s.HasItem("porter_suitcases"));
        Choose("job_courier_active");
        At("moscow", 135, 23);
        Use("courier_pickup");
        Assert.True(_s.HasItem("courier_envelope"));
        Choose("job_queue_active");
        At("interior_moscow_registry", 6, 6);
        Use("queue_job");

        // the room (Lyuda's dialogue sets it), then Zhenya
        At("interior_moscow_hotel", 15, 4.6f);
        Choose("hotel_room_paid");
        Assert.True(Done("stuck_in_moscow"));
        Assert.Contains("hotel_lobby_zhenya", _played);

        // ---- Chapter 5: casing
        At("interior_moscow_bank", 30, 42, 11f);
        Assert.Contains("heist_prep_casing", _played);
        Choose("casing_note_staffdoor", "casing_note_guards", "casing_note_board", "casing_inside_done");
        At("moscow", 61, 101);
        Use("casing_bay");
        At("moscow", 39, 114);
        Assert.Contains("heist_prep_casing_done", _played);
        Assert.True(Done("casing_the_bank"));

        // inside person: wrong twice and he bolts, back next evening, then the pitch lands
        At("moscow", 150, 99, 20f);
        Assert.Contains("heist_prep_inside", _played);
        Choose("kostya_bolted");
        At("moscow", 150, 99, 12f);
        Assert.False(_s.HasFlag("kostya_bolted"));
        At("moscow", 150, 99, 20f);
        Choose("heist_inside_done");
        Assert.Contains("heist_prep_inside_done", _played);
        Assert.True(Done("inside_person"));

        // gear: the crate can't be lifted while the kids stand over it
        At("interior_moscow_surplus", 4, 11);
        Assert.Contains("heist_prep_gear", _played);
        At("moscow", 123, 119);
        Blocked("battery_pickup");
        _s.SetFlag("encounter_gear_scavs_clear");
        Use("battery_pickup");
        Assert.True(_s.HasItem("battery_crate"));
        Win("gear", "scavs", "ambush");
        Take("battery_crate");
        Choose("petya_batteries_back");
        At("interior_moscow_surplus", 8, 8);
        Assert.Contains("heist_prep_gear_done", _played);
        Assert.True(_s.HasItem("heist_drill_kit"));
        Assert.True(Done("the_gear"));

        // getaway
        At("interior_moscow_garage", 9, 10);
        Assert.Contains("heist_prep_getaway", _played);
        Assert.True(_s.HasItem("bolt_cutters"));
        At("moscow", 62, 95);
        Blocked("alley_gate");
        Win("getaway", "liquor", "kiosk");
        Use("alley_gate");
        Assert.True(_s.HasFlag("alley_gate_cut"));
        Assert.True(Done("the_getaway"));

        // ---- the heist
        At("moscow", 61, 99);
        Choose("heist_go");
        Assert.Contains("heist_start", _played);
        Assert.Equal("interior_moscow_bank", _s.MapId);
        Blocked("daygate_keypad");
        _s.SetFlag("encounter_heist_bank_hall_clear");
        _s.SetFlag("encounter_heist_bank_office_clear");
        At("interior_moscow_bank", 10, 21);
        Choose("day_gate_open");                                  // the keypad minigame's onWin
        At("interior_moscow_bank", 30, 15);
        Blocked("mount_drill");
        _s.SetFlag("encounter_heist_bank_corridor_clear");
        Use("mount_drill");
        Assert.False(_s.HasItem("heist_drill_kit"));
        Choose("heist_vault_drilled");                            // the drill's onDone
        Assert.DoesNotContain("heist_vault_breach", _played);     // not while the waves are still up
        Win("heist_bank", "wave_back", "wave_count", "wave_reserve");
        Assert.Contains("heist_vault_breach", _played);

        // greed: four bricks
        At("interior_moscow_bank", 23, 6);
        Use("loot_c1_1");
        Use("loot_c1_2");
        At("interior_moscow_bank", 26.5f, 6);
        Use("loot_c2_1");
        Use("loot_c2_2");
        Assert.Equal(4, _s.Items["cash_brick"]);
        At("interior_moscow_bank", 37, 8);
        Use("barbu_pouch");

        At("interior_moscow_bank", 51.5f, 21);
        Blocked("roller_door");
        Win("heist_backoffice", "rush", "office", "bay");
        Use("roller_door");
        Assert.Equal("moscow", _s.MapId);
        Assert.True(_encounters.Find("heist_street")!.When.Evaluate(_s));

        _s.Cash = 37;
        At("moscow", 8, 31);
        Assert.Contains("heist_getaway", _played);
        Assert.True(_s.HasFlag("heist_done"));
        Assert.Equal(37 + 20000 + 4000, _s.Cash);
        Assert.Equal(0, _s.Items["cash_brick"]);
        Assert.True(Done("the_state_bank"));
        Assert.Equal("interior_moscow_hotel_room", _s.MapId);
        Assert.True(_encounters.Find("heist_street")!.EndWhen!.Evaluate(_s));
    }

    [Fact]
    public void Moscow_EarlyHotelRoomRental_DoesNotTriggerZhenyaBeforeBlockade()
    {
        _s.SetFlag("will_moscow_discovered");
        _s.SetFlag("moscow_arrival_seen");
        _s.SetFlag("page_two_claimed");

        // Rent Room 304 early to sleep before visiting Bay 14 / Dolgov.
        At("interior_moscow_hotel", 15, 6);
        Choose("hotel_room_paid");
        Assert.DoesNotContain("hotel_lobby_zhenya", _played);
        Assert.False(_s.HasFlag("met_zhenya"));
        Assert.Null(_world.LockedText("interior_moscow_hotel", 10, 2, _s));

        // Meet Dolgov and see the station blockade.
        At("moscow", 165, 32);
        Assert.Contains("parking_space_14", _played);
        At("interior_moscow_station", 19.5f, 15);
        Assert.Contains("the_blockade", _played);
        Assert.False(Done("stuck_in_moscow"));

        // Returning to the hotel lobby triggers Zhenya and completes Stuck in Moscow.
        At("interior_moscow_hotel", 15, 6);
        Assert.Contains("hotel_lobby_zhenya", _played);
        Assert.True(_s.HasFlag("met_zhenya"));
        Assert.True(Done("stuck_in_moscow"));
    }

    // ------------------------------------------------------------------ Item Four (Carl and AXO at Walter Library)
    private static readonly string[] WalterRevealPaths = { "walter_reveal", "walter_reveal_alone" };

    private CasingDef? Listening() =>
        CasingCatalog.LoadFromFile(Path.Combine(_content, "data", "casing.json")).ActiveFor(_s.MapId, _s, storyMode: !_freePlay);

    private bool GradAtThePanel() =>
        StacksCatalog.LoadFromFile(Path.Combine(_content, "data", "stacks.json")).ForMap("interior_walter_3")!.Operator!.When.Evaluate(_s);

    private bool HaileyIn() =>
        StoryPresence.LoadFromFile(Path.Combine(_content, "story", "presence.json")).IsPresent("axo_hailey", _s, story: !_freePlay);

    /// <summary>Carl: "Let's hit Walter." Bea tells you about the vents; you overhear all three.</summary>
    private CasingDef ItemFour_ToTheVents()
    {
        At("town_center", 99, 21, 20f);
        Choose("met_carl", "carl_study_invite");
        Assert.DoesNotContain("to_walter", _played);
        Choose("carl_walter_started");                            // Carl's "Let's hit Walter." then "Let's go."
        Assert.Contains("to_walter", _played);
        Assert.Equal("interior_walter", _s.MapId);
        Assert.True(_s.HasFlag("walter_arrived"));
        Assert.False(HaileyIn());                                 // she stopped coming in April

        At("interior_walter_3", 22, 24);
        Assert.Null(Listening());                                 // not until Bea says how
        Assert.False(GradAtThePanel());
        Choose("bea_talked");
        var job = Listening();
        Assert.NotNull(job);
        Assert.Equal("walter_listening", job!.Id);
        Assert.True(GradAtThePanel());                            // and the shelves start moving on their own
        return job;
    }

    private void Overhear(CasingDef job)
    {
        foreach (var note in job.Notes.Reverse())                 // any order: each vent plays what it overheard
        {
            Choose(note.Flag);
            Assert.Contains(note.Flag, _played);
        }

        Host(job.OnDone);
        Settle();
        Assert.True(_s.HasFlag("walter_listened"));
        Assert.Null(Listening());
        Assert.False(GradAtThePanel());                           // the grad student goes back to his book
    }

    private void ItemFour_Errands()
    {
        Assert.True(HaileyIn());
        At("interior_flat_peter_morrie", 14, 5);
        Use("walter_fridge");                                     // the Brita first: either order works
        Assert.False(Done("item_four"));
        Use("walter_couch");
        Assert.Equal(1, _s.Items["brita_pitcher"]);
        Assert.Equal(1, _s.Items["library_card_hailey"]);
        Assert.Equal(2, _s.Cash);
        Assert.DoesNotContain(_world.Shown(_s), x => x.Id is "walter_couch" or "walter_fridge");

        At("interior_walter_3", 23, 5);
        Take("library_card_hailey");                              // Hailey: "Here's your library card."
        Choose("card_returned");
        Assert.DoesNotContain(_played, p => p.StartsWith("walter_after", StringComparison.Ordinal));
        Take("brita_pitcher");                                    // "Here's your Brita too."
        Choose("brita_returned");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemFour_TheVents_TheReveal_TheCard_ThenChipotle(bool freePlay)
    {
        if (freePlay)
            AsFreePlay();
        Overhear(ItemFour_ToTheVents());
        Assert.DoesNotContain(_world.Shown(_s), x => x.Id == "walter_knock");   // tell Carl first

        At("interior_walter_2", 11, 9);
        Choose("carl_told");                                      // Carl: "...The Brita. I'm going up there."
        At("interior_walter_3", 28, 11);
        Use("walter_knock");
        Assert.Contains("walter_reveal", _played);
        Assert.DoesNotContain("walter_reveal_alone", _played);
        Assert.True(_s.HasFlag("walter_reveal_seen"));

        ItemFour_Errands();
        Assert.Contains("walter_after", _played);
        Assert.DoesNotContain("walter_after_alone", _played);
        Assert.True(_s.HasFlag("carl_chipotle_next"));
        Assert.True(_s.HasFlag("axo_chipotle_in"));
        Assert.True(Done("item_four"));
        Assert.Null(Listening());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemFour_CaughtAtTheVent_KenzieWalksYouDown_AndTheNotesKeep(bool freePlay)
    {
        if (freePlay)
            AsFreePlay();
        var job = ItemFour_ToTheVents();
        Choose(job.Notes[0].Flag);
        Host(job.OnCaught);
        Assert.Contains("walter_caught", _played);
        Assert.Equal("interior_walter_2", _s.MapId);
        Assert.Null(Listening());                                 // nobody's watching you down here

        At("interior_walter_3", 22, 24);
        Assert.Equal("walter_listening", Listening()!.Id);           // back upstairs, the job picks up again
        Assert.True(_s.HasFlag(job.Notes[0].Flag));               // what you heard, you heard
        Overhear(job);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemFour_CarlDiesAfterTheGate_TheGirlsTellYouAnyway(bool freePlay)
    {
        if (freePlay)
            AsFreePlay();
        Overhear(ItemFour_ToTheVents());
        _s.Dead.Add("friend_carl");
        At("interior_walter_3", 28, 11);
        Use("walter_knock");                                      // no Carl to tell: the door is the next thing
        Assert.Contains("walter_reveal_alone", _played);
        Assert.DoesNotContain("walter_reveal", _played);

        ItemFour_Errands();
        Assert.Contains("walter_after_alone", _played);
        Assert.False(_s.HasFlag("carl_chipotle_next"));
        Assert.True(Done("item_four"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemFour_BeaDead_HaileyDead_StillEnds(bool freePlay)
    {
        if (freePlay)
            AsFreePlay();
        At("town_center", 99, 21, 20f);
        Choose("met_carl", "carl_study_invite", "carl_walter_started");
        _s.Dead.Add("axo_bea");
        At("interior_walter_3", 22, 24);
        var job = Listening();
        Assert.NotNull(job);                                      // no Bea to ask: the vents are open anyway
        Assert.True(GradAtThePanel());
        Overhear(job!);

        At("interior_walter_2", 11, 9);
        Choose("carl_told");
        At("interior_walter_3", 28, 11);
        Use("walter_knock");
        _s.Dead.Add("axo_hailey");
        Settle();
        Assert.Contains("walter_after_no_hailey", _played);
        Assert.True(Done("item_four"));                           // the errands close with it
        Assert.DoesNotContain(_world.Shown(_s), x => x.Id is "walter_couch" or "walter_fridge");
    }

    [Fact]
    public void ItemFour_TheFlagsTheWalkthroughStandsInFor_AreSetByTheirDialogue()
    {
        static IEnumerable<System.Text.Json.JsonElement> Choices(string dialogue)
        {
            var path = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content", "dialogue", $"{dialogue}.json");
            var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.GetProperty("nodes").EnumerateObject()
                .SelectMany(n => n.Value.GetProperty("choices").EnumerateArray());
        }

        static bool Sets(string dialogue, string flag) => Choices(dialogue).Any(c =>
            c.TryGetProperty("effects", out var fx) &&
            fx.EnumerateArray().Any(e => e.TryGetProperty("setFlag", out var f) && f.GetString() == flag));

        Assert.True(Sets("friend_carl", "carl_walter_started"));
        Assert.True(Sets("friend_carl", "carl_told"));
        Assert.True(Sets("axo_bea", "bea_talked"));
        Assert.True(Sets("axo_hailey", "card_returned"));
        Assert.True(Sets("axo_hailey", "brita_returned"));

        // each hand-in takes the item it needs, and only shows while you carry it
        foreach (var (flag, item) in new[] { ("card_returned", "library_card_hailey"), ("brita_returned", "brita_pitcher") })
        {
            var give = Choices("axo_hailey").Where(c => c.TryGetProperty("effects", out var fx) &&
                                                        fx.EnumerateArray().Any(e => e.TryGetProperty("setFlag", out var f) && f.GetString() == flag)).ToList();
            Assert.NotEmpty(give);
            Assert.All(give, c =>
            {
                Assert.Equal(item, c.GetProperty("requires").GetProperty("item").GetString());
                Assert.Contains(c.GetProperty("effects").EnumerateArray(), e => e.TryGetProperty("takeItem", out var t) && t.GetString() == item);
            });
        }
    }

    // ------------------------------------------------------------------ Item Six (Chipotle, and Sergei's hens)
    private FlockDef? Hens() =>
        CritterCatalog.LoadFromFile(Path.Combine(_content, "data", "critters.json")).ActiveFor(_s.MapId, _s, storyMode: !_freePlay);

    /// <summary>The story-prop rules on Chipotle's map that hold now (the empty chicken pan, the A-board).</summary>
    private IReadOnlyList<string> ChipotleProps() =>
        StoryProps.LoadFromFile(Path.Combine(_content, "story", "props.json")).Rules
            .Where(r => r.Map == "interior_chipotle" && r.Holds(_s, story: !_freePlay))
            .Select(r => r.Swap ?? r.Add ?? "").ToList();

    /// <summary>After Item Four (or straight away in free play) Carl says "Let's go to Chipotle."</summary>
    private void ItemSix_Start()
    {
        if (!_freePlay)
            Choose("prologue_done", "train_finalized", "walter_after_seen", "carl_chipotle_next", "axo_chipotle_in");
        At("town_center", 99, 21, 13f);
        Choose("met_carl");
        Assert.False(_s.HasFlag(_story.Find("item_six")!.ActiveFlag));
        Choose("chipotle_started");                               // Carl: "Let's go."
        Assert.True(_s.HasFlag(_story.Find("item_six")!.ActiveFlag));
        Assert.DoesNotContain(_played, p => p.StartsWith("chipotle_", StringComparison.Ordinal));
        Assert.Null(Hens());
    }

    /// <summary>Off the train at the farm: Sergei's hens scatter; catch three by hand.</summary>
    private void ItemSix_CatchThree()
    {
        At("farm", 24, 9);
        var hens = Hens();
        Assert.NotNull(hens);
        Assert.Equal("chicken", hens!.ItemId);
        Assert.Equal(3, hens.Goal);
        Give("chicken", 2);
        Settle();
        Assert.False(StoryDirector.IsObjectiveDone(_story.Find("item_six")!, _story.Find("item_six")!.Objectives[1], _s));
        Give("chicken");
        Settle();
        Assert.True(StoryDirector.IsObjectiveDone(_story.Find("item_six")!, _story.Find("item_six")!.Objectives[1], _s));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemSix_OutOfChicken_HensFromTheFarm_BowlsAtTheRegister(bool freePlay)
    {
        if (freePlay)
            AsFreePlay();
        ItemSix_Start();

        At("interior_chipotle", 20, 8);                           // off the train, on the platform
        Assert.Contains("chipotle_arrive", _played);
        Assert.DoesNotContain("chipotle_arrive_alone", _played);
        Assert.True(_s.HasFlag("chipotle_no_chicken"));
        Assert.Contains("chipotle_line_no_chicken", ChipotleProps());
        Assert.Contains("chipotle_board_no_chicken", ChipotleProps());
        Assert.Null(Hens());                                      // not here: at the farm

        ItemSix_CatchThree();
        Assert.Contains("farm_hens", _played);
        Assert.True(_s.HasFlag("farm_hens_seen"));

        At("interior_chipotle", 20, 8);                           // the platform is too far from the register
        Assert.DoesNotContain("chipotle_bowls", _played);
        At("interior_chipotle", 27, 13);
        Assert.Contains("chipotle_bowls", _played);
        Assert.Equal(0, _s.Items["chicken"]);
        Assert.Equal(1, _s.Items["burrito_bowl"]);
        Assert.True(_s.HasFlag("chicken_delivered"));
        Assert.True(Done("item_six"));
        Assert.Empty(ChipotleProps());                            // chicken back in the pan
        At("farm", 24, 9);
        Assert.Null(Hens());                                      // and Sergei's yard goes quiet again
        Assert.True(_s.HasFlag("chipotle_left"));                 // the party goes home once you've gone
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemSix_TwoHensIsNotThree(bool freePlay)
    {
        if (freePlay)
            AsFreePlay();
        ItemSix_Start();
        At("interior_chipotle", 20, 8);
        At("farm", 24, 9);
        Give("chicken", 2);
        At("interior_chipotle", 27, 13);
        Assert.DoesNotContain("chipotle_bowls", _played);
        Assert.Equal(2, _s.Items["chicken"]);
        Assert.False(Done("item_six"));
        At("farm", 24, 9);
        Assert.NotNull(Hens());                                   // the yard still has hens to catch
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemSix_CarlDies_TheChapterOrdersAnyway(bool freePlay)
    {
        if (freePlay)
            AsFreePlay();
        ItemSix_Start();
        _s.Dead.Add("friend_carl");
        At("interior_chipotle", 20, 8);
        Assert.Contains("chipotle_arrive_alone", _played);
        Assert.DoesNotContain("chipotle_arrive", _played);
        ItemSix_CatchThree();
        At("interior_chipotle", 27, 13);
        Assert.Contains("chipotle_bowls_alone", _played);
        Assert.DoesNotContain("chipotle_bowls", _played);
        Assert.True(Done("item_six"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemSix_SergeiDead_TheHensAreStillInTheYard(bool freePlay)
    {
        if (freePlay)
            AsFreePlay();
        ItemSix_Start();
        _s.Dead.Add("mechanic_sergei");
        At("interior_chipotle", 20, 8);
        ItemSix_CatchThree();
        Assert.DoesNotContain("farm_hens", _played);
        Assert.True(_s.HasFlag("beat_farm_hens_no_sergei"));
        At("interior_chipotle", 27, 13);
        Assert.True(Done("item_six"));
    }

    [Fact]
    public void ItemSix_FreePlay_ReplayFromTheJournal_StartsOverAtTheTrain()
    {
        AsFreePlay();
        ItemSix_Start();
        At("interior_chipotle", 20, 8);
        ItemSix_CatchThree();
        At("interior_chipotle", 27, 13);
        Assert.True(Done("item_six"));

        var itemSix = _story.Find("item_six")!;
        Assert.True(StoryDirector.CanReplay(itemSix, _s));
        _played.Clear();
        At("town_center", 99, 21);
        Host(_story.Replay(itemSix, _s).HostEffects);
        Settle();
        Assert.True(StoryDirector.IsActive(itemSix, _s));
        Assert.False(_s.HasFlag("chipotle_no_chicken"));
        At("interior_chipotle", 20, 8);
        Assert.Contains("chipotle_arrive", _played);             // out of chicken all over again
        ItemSix_CatchThree();
        At("interior_chipotle", 27, 13);
        Assert.Contains("chipotle_bowls", _played);
        Assert.True(Done("item_six"));
    }

    [Fact]
    public void ItemSix_TheFlagsTheWalkthroughStandsInFor_AreSetByTheirDialogue()
    {
        static System.Text.Json.JsonDocument Load(string dialogue) => System.Text.Json.JsonDocument.Parse(File.ReadAllText(
            Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content", "dialogue", $"{dialogue}.json")));

        static IEnumerable<System.Text.Json.JsonElement> Choices(string dialogue) =>
            Load(dialogue).RootElement.GetProperty("nodes").EnumerateObject().SelectMany(n => n.Value.GetProperty("choices").EnumerateArray());

        static bool Has(System.Text.Json.JsonElement c, string effect, string value) =>
            c.TryGetProperty("effects", out var fx) &&
            fx.EnumerateArray().Any(e => e.TryGetProperty(effect, out var f) && f.ValueKind == System.Text.Json.JsonValueKind.String && f.GetString() == value);

        Assert.Contains(Choices("friend_carl"), c => Has(c, "setFlag", "chipotle_started"));
        // Zoya sells bowls, but not while there's no chicken
        var buy = Choices("chipotle_zoya").Where(c => Has(c, "giveItem", "burrito_bowl")).ToList();
        Assert.NotEmpty(buy);
        Assert.All(buy, c =>
        {
            Assert.Equal(16, c.GetProperty("requires").GetProperty("minCash").GetInt32());
            Assert.Contains(c.GetProperty("effects").EnumerateArray(), e => e.TryGetProperty("takeCash", out var t) && t.GetInt32() == 16);
        });
        var zoya = Load("chipotle_zoya").RootElement;
        Assert.Equal("no_chicken", zoya.GetProperty("starts").EnumerateArray()
            .First(st => st.GetProperty("requires").TryGetProperty("flag", out var f) && f.GetString() == "chipotle_no_chicken")
            .GetProperty("node").GetString());
        Assert.DoesNotContain(zoya.GetProperty("nodes").GetProperty("no_chicken").GetProperty("choices").EnumerateArray(),
            c => Has(c, "giveItem", "burrito_bowl"));
    }

    private IEnumerable<CutsceneStep> Flatten(IEnumerable<CutsceneStep> steps)
    {
        foreach (var s in steps)
        {
            if (s is IfFlagStep cond)
            {
                // evaluated lazily, so a flag set earlier in the same cutscene counts
                foreach (var x in Flatten(_s.HasFlag(cond.Flag) == cond.Value ? cond.Steps : cond.Else))
                    yield return x;
            }
            else if (s is SequenceStep seq)
            {
                foreach (var x in Flatten(seq.Steps))
                    yield return x;
            }
            else if (s is ParallelStep par)
            {
                foreach (var x in Flatten(par.Branches))
                    yield return x;
            }
            else
            {
                yield return s;
            }
        }
    }
}
