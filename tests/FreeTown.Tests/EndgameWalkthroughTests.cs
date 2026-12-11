using FreeTown.Combat.Encounters;
using FreeTown.Cutscene;
using FreeTown.Story;

namespace FreeTown.Tests;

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

        public bool HasFlag(string flag) => Flags.Contains(flag);
        public void SetFlag(string flag) => Flags.Add(flag);
        public void ClearFlag(string flag) => Flags.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => Items.GetValueOrDefault(itemId) >= minCount;
        public bool IsNpcDead(string npcId) => false;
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
        Choose("met_carl", "carl_lift_started");                  // Carl: "Let's go. Just the lift."
        Assert.Contains("to_the_rec", _played);
        Assert.Equal("interior_recwell", _s.MapId);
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

        Win("recwell");
        Use("recwell_squat");
        Choose("leg_day_done");                                   // the squat minigame's onWin
        Assert.Contains("leg_day_after", _played);
        Assert.DoesNotContain("leg_day_after_alone", _played);
        Assert.True(_s.HasFlag("carl_walter_next"));
        Assert.True(Done("leg_day"));
        Assert.False(PoliceHeld("interior_recwell"));
        Assert.DoesNotContain(_world.Shown(_s), x => x.Id.StartsWith("recwell_", StringComparison.Ordinal));
        Assert.False(RegularsIn());                               // nobody walks back in while you stand there

        At("town_center", 102, 61);
        At("interior_recwell", 15, 14);
        Assert.True(RegularsIn());                                // next time you come in, the regulars are back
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
