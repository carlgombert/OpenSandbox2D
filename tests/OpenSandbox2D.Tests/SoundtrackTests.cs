using System.Text;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Tests;

public class SoundtrackTests
{
    private const string Json = """
    {
      "dayparts": [
        { "id": "day", "from": 6, "to": 20 },
        { "id": "night", "from": 20, "to": 6 }
      ],
      "gapSeconds": [60, 120],
      "firstGapSeconds": [5, 10],
      "interruptGapSeconds": [20, 30],
      "fadeInSeconds": 1,
      "fadeOutSeconds": 2,
      "duck": { "dialogue": 0.5, "cutscene": 0.25, "paused": 0.35, "seconds": 0.5 },
      "danger": { "wantedStars": 1, "holdSeconds": 25 },
      "situations": {
        "outdoors": { "volume": 1 },
        "interior": { "volume": 0.5 },
        "venue": { "volume": 0, "fadeOutSeconds": 1, "resumeGapSeconds": [10, 10] },
        "danger": { "volume": 0, "fadeOutSeconds": 1, "resumeGapSeconds": [40, 40] },
        "arena": { "volume": 0 }
      },
      "maps": { "interior_bar": "venue", "arena_*": "arena", "interior_arena_*": "outdoors" },
      "cutscenes": { "train_*": "ride" },
      "tracks": [
        { "id": "s1", "file": "audio/soundtrack/Spring1.mp3", "seasons": ["spring"], "times": ["day"], "situations": ["outdoors", "interior"], "volume": 0.8 },
        { "id": "s2", "file": "audio/soundtrack/Spring2.mp3", "seasons": ["spring"], "times": ["day"], "situations": ["outdoors", "interior"], "volume": 0.8 },
        { "id": "s3", "file": "audio/soundtrack/Spring3.mp3", "seasons": ["spring"], "times": ["day"], "situations": ["outdoors"], "volume": 0.8 },
        { "id": "f1", "file": "audio/soundtrack/Fall1.mp3", "seasons": ["fall"], "times": ["day"], "volume": 0.8 }
      ]
    }
    """;

    private static SoundtrackCatalog Catalog() => SoundtrackCatalog.Parse(Json, "test.json");

    private static SoundtrackContext Day(string situation = "outdoors", string season = "spring") => new(season, 10f, situation);

    /// <summary>Tick in small steps until a piece starts (or the time runs out).</summary>
    private static float RunUntilPlaying(SoundtrackPlanner p, SoundtrackContext ctx, float maxSeconds)
    {
        var t = 0f;
        while (p.CurrentTrackId is null && t < maxSeconds)
        {
            p.Update(in ctx, 0.1f);
            t += 0.1f;
        }

        return t;
    }

    [Fact]
    public void ContentFile_Parses_AndEverySeasonHasMusic()
    {
        var path = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content", "data", "soundtrack.json");
        var catalog = SoundtrackCatalog.LoadFromFile(path);
        Assert.NotEmpty(catalog.Tracks);
        foreach (var season in SoundtrackSeason.All)
            Assert.Contains(catalog.Tracks, t => t.AllowsSeason(season));
        Assert.All(catalog.Tracks, t => Assert.InRange(t.Volume, 0f, 1f));
        Assert.True(catalog.Gap.Min >= 30f, "deliberate silences between pieces");
        Assert.False(catalog.Situation(SoundtrackSituation.Danger).Audible);
        Assert.Equal("night", catalog.DaypartAt(23f));
    }

    [Theory]
    [InlineData("Fall", SoundtrackSeason.Autumn)]
    [InlineData("autumn", SoundtrackSeason.Autumn)]
    [InlineData(" WINTER ", SoundtrackSeason.Winter)]
    [InlineData("monsoon", null)]
    public void Season_FallAndAutumnAreTheSame(string name, string? expected) =>
        Assert.Equal(expected, SoundtrackSeason.Normalize(name));

    [Fact]
    public void Season_FallbackTurnsEveryNDays()
    {
        Assert.Equal("spring", SoundtrackSeason.FromDay(1, 28));
        Assert.Equal("spring", SoundtrackSeason.FromDay(28, 28));
        Assert.Equal("summer", SoundtrackSeason.FromDay(29, 28));
        Assert.Equal("winter", SoundtrackSeason.FromDay(4 * 28, 28));
        Assert.Equal("spring", SoundtrackSeason.FromDay(4 * 28 + 1, 28));
    }

    [Fact]
    public void FallTrack_PlaysInAutumn_WhicheverNameTheWorldUses()
    {
        var c = Catalog();
        var p = new SoundtrackPlanner(c, new Random(1));
        Assert.Equal(new[] { "f1" }, p.Eligible(Day(season: "Autumn")));
        Assert.Equal(new[] { "f1" }, p.Eligible(Day(season: "fall")));
    }

    [Fact]
    public void ShuffleBag_NeverRepeatsBack_ToBack_AndPlaysAllBeforeRepeating()
    {
        var bag = new ShuffleBag();
        var rng = new Random(7);
        var ids = new[] { "a", "b", "c" };
        string? last = null;
        for (var round = 0; round < 50; round++)
        {
            var seen = new HashSet<string>();
            for (var i = 0; i < ids.Length; i++)
            {
                var pick = bag.Pick(ids, rng)!;
                Assert.NotEqual(last, pick);
                Assert.True(seen.Add(pick), "a track repeated inside one round");
                last = pick;
            }
        }

        Assert.Equal("x", bag.Pick(new[] { "x" }, rng));
        Assert.Equal("x", bag.Pick(new[] { "x" }, rng));   // the only one may repeat
        Assert.Null(bag.Pick(Array.Empty<string>(), rng));
    }

    [Fact]
    public void Planner_StartsAfterTheFirstGap_ThenWaitsAMinuteOrMoreBetweenPieces()
    {
        var p = new SoundtrackPlanner(Catalog(), new Random(3));
        Assert.InRange(p.GapRemaining, 5f, 10f);
        var waited = RunUntilPlaying(p, Day(), 30f);
        Assert.InRange(waited, 4.9f, 10.2f);
        Assert.NotNull(p.CurrentTrackId);
        var first = p.CurrentTrackId;

        // Fades in, at the track's volume.
        for (var i = 0; i < 20; i++)
            p.Update(Day(), 0.1f);
        Assert.Equal(0.8f, p.Voices.Single().Volume, 0.001f);

        p.NotifyEnded(p.Voices.Single().PlayId);
        Assert.Null(p.CurrentTrackId);
        Assert.InRange(p.GapRemaining, 60f, 120f);
        var gap = RunUntilPlaying(p, Day(), 200f);
        Assert.InRange(gap, 59.9f, 120.2f);
        Assert.NotEqual(first, p.CurrentTrackId);
    }

    [Fact]
    public void Planner_NothingFits_MeansSilence()
    {
        var p = new SoundtrackPlanner(Catalog(), new Random(3));
        RunUntilPlaying(p, new SoundtrackContext("spring", 23f, "outdoors"), 60f);
        Assert.Null(p.CurrentTrackId);
        Assert.Empty(p.Voices);

        // Morning comes: the score starts right away (the gap already ran out).
        p.Update(Day(), 0.1f);
        Assert.NotNull(p.CurrentTrackId);
    }

    [Fact]
    public void Planner_APlayingPieceFinishes_WhenTheHourOrSeasonTurns()
    {
        var p = new SoundtrackPlanner(Catalog(), new Random(3));
        RunUntilPlaying(p, Day(), 30f);
        var id = p.CurrentTrackId;
        p.Update(new SoundtrackContext("summer", 23f, "outdoors"), 5f);
        Assert.Equal(id, p.CurrentTrackId);
        Assert.True(p.Voices.Single().Volume > 0.5f);
    }

    [Fact]
    public void Planner_GoingIndoors_LowersThePiece_WithoutStoppingIt()
    {
        var p = new SoundtrackPlanner(Catalog(), new Random(5));
        // Only s1/s2 may play indoors; keep starting until one of them is up.
        RunUntilPlaying(p, Day("interior"), 30f);
        var id = p.CurrentTrackId;
        Assert.Contains(id, new[] { "s1", "s2" });
        for (var i = 0; i < 30; i++)
            p.Update(Day("interior"), 0.1f);
        Assert.Equal(0.4f, p.Voices.Single().Volume, 0.01f);

        for (var i = 0; i < 30; i++)
            p.Update(Day(), 0.1f);
        Assert.Equal(id, p.CurrentTrackId);
        Assert.Equal(0.8f, p.Voices.Single().Volume, 0.01f);
    }

    [Fact]
    public void Planner_APieceNotAllowedInTheNewSituation_FadesOut()
    {
        var c = Catalog();
        var p = new SoundtrackPlanner(c, new Random(5));
        // Play s3 (outdoors only) by marking the others unavailable.
        p.MarkUnavailable("s1");
        p.MarkUnavailable("s2");
        RunUntilPlaying(p, Day(), 30f);
        Assert.Equal("s3", p.CurrentTrackId);
        p.Update(Day("interior"), 0.1f);
        Assert.Null(p.CurrentTrackId);
        Assert.InRange(p.GapRemaining, 20f, 30f);
        for (var i = 0; i < 25; i++)
            p.Update(Day("interior"), 0.1f);
        Assert.Empty(p.Voices);
    }

    [Fact]
    public void Planner_Danger_FadesTheScoreOut_AndItComesBackOnlyAfterAQuietSpell()
    {
        var p = new SoundtrackPlanner(Catalog(), new Random(9));
        RunUntilPlaying(p, Day(), 30f);
        for (var i = 0; i < 20; i++)
            p.Update(Day(), 0.1f);
        Assert.Equal(0.8f, p.Voices.Single().Volume, 0.001f);

        p.Update(Day("danger"), 0.5f);
        Assert.Null(p.CurrentTrackId);
        Assert.Equal(0.4f, p.Voices.Single().Volume, 0.001f);
        p.Update(Day("danger"), 0.6f);
        Assert.Empty(p.Voices);

        // A long fight: no music starts during it.
        for (var i = 0; i < 300; i++)
            p.Update(Day("danger"), 1f);
        Assert.Null(p.CurrentTrackId);

        // Calm again: the danger rule's 40 s of quiet first.
        p.Update(Day(), 0.1f);
        Assert.InRange(p.GapRemaining, 39f, 40f);
        var waited = RunUntilPlaying(p, Day(), 100f);
        Assert.InRange(waited, 39f, 41f);
    }

    [Fact]
    public void Planner_DucksUnderDialogueCutscenesAndPause_AndScriptCues()
    {
        var p = new SoundtrackPlanner(Catalog(), new Random(2));
        RunUntilPlaying(p, Day(), 30f);
        for (var i = 0; i < 20; i++)
            p.Update(Day(), 0.1f);
        var full = p.Voices.Single().Volume;

        var talk = Day() with { Dialogue = true };
        for (var i = 0; i < 10; i++)
            p.Update(in talk, 0.1f);
        Assert.Equal(full * 0.5f, p.Voices.Single().Volume, 0.001f);

        var scene = Day() with { Cutscene = true, Dialogue = true };
        for (var i = 0; i < 10; i++)
            p.Update(in scene, 0.1f);
        Assert.Equal(full * 0.25f, p.Voices.Single().Volume, 0.001f);

        p.ScriptDuck(0f, 0f);
        p.Update(Day(), 0.01f);
        Assert.Equal(0f, p.Voices.Single().Volume, 0.001f);
        p.ReleaseScriptDuck(1f);
        for (var i = 0; i < 15; i++)
            p.Update(Day(), 0.1f);
        Assert.Equal(full, p.Voices.Single().Volume, 0.001f);
    }

    [Fact]
    public void Planner_DoesNotStartNewPiece_WhilePausedOrInCutscene()
    {
        var p = new SoundtrackPlanner(Catalog(), new Random(3));
        var paused = Day() with { Paused = true };
        for (var i = 0; i < 200; i++)
            p.Update(in paused, 0.1f);
        Assert.Null(p.CurrentTrackId);

        var cutscene = Day() with { Cutscene = true };
        for (var i = 0; i < 200; i++)
            p.Update(in cutscene, 0.1f);
        Assert.Null(p.CurrentTrackId);

        RunUntilPlaying(p, Day(), 15f);
        Assert.NotNull(p.CurrentTrackId);
    }

    [Fact]
    public void Planner_Skip_CrossfadesOutgoingAndIncomingVoices()
    {
        var p = new SoundtrackPlanner(Catalog(), new Random(11));
        RunUntilPlaying(p, Day(), 30f);
        for (var i = 0; i < 20; i++)
            p.Update(Day(), 0.1f);
        var first = p.CurrentTrackId!;

        p.Skip();
        var sawOverlap = false;
        for (var i = 0; i < 40; i++)
        {
            p.Update(Day(), 0.1f);
            if (p.Voices.Count == 2)
                sawOverlap = true;
        }

        Assert.True(sawOverlap, "outgoing piece should still be fading out as the next fades in");
        Assert.NotNull(p.CurrentTrackId);
        Assert.NotEqual(first, p.CurrentTrackId);
        Assert.Single(p.Voices);
    }

    [Fact]
    public void ContentFiles_ExistAndCachedWavsParseCleanly()
    {
        var contentDir = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");
        var catalog = SoundtrackCatalog.LoadFromFile(Path.Combine(contentDir, "data", "soundtrack.json"));
        Assert.NotEmpty(catalog.Tracks);
        foreach (var track in catalog.Tracks)
        {
            var srcPath = Path.Combine(contentDir, track.File);
            Assert.True(File.Exists(srcPath), $"Missing source audio file: {track.File}");

            var wavPath = Path.Combine(contentDir, SoundtrackCatalog.PlayableFile(track.File));
            if (File.Exists(wavPath))
            {
                using var reader = WavStreamReader.Open(wavPath);
                Assert.True(reader.Format.DurationSeconds > 1f, $"{track.Id}: cached WAV duration too short");
                var buf = new byte[reader.Format.BlockAlign * 16];
                Assert.True(reader.Read(buf) > 0, $"{track.Id}: cached WAV returned no PCM");
            }
        }
    }

    [Fact]
    public void Planner_SkipsTracksThatCannotPlay()
    {
        var p = new SoundtrackPlanner(Catalog(), new Random(4));
        RunUntilPlaying(p, Day(), 30f);
        var bad = p.CurrentTrackId!;
        p.NotifyFailed(p.Voices.Single().PlayId);
        Assert.DoesNotContain(bad, p.Eligible(Day()));
        RunUntilPlaying(p, Day(), 5f);
        Assert.NotNull(p.CurrentTrackId);
        Assert.NotEqual(bad, p.CurrentTrackId);
    }

    [Fact]
    public void Situation_ResolvesByPriority()
    {
        var c = Catalog();
        SoundtrackSituationInput In(string? map = "town_center", string? cutscene = null, bool title = false, bool arena = false,
            bool casino = false, int stars = 0, float sinceViolence = float.MaxValue) =>
            new(title, map, cutscene, arena, casino, stars, sinceViolence);

        Assert.Equal("outdoors", SoundtrackSituation.Resolve(In(), c));
        Assert.Equal("interior", SoundtrackSituation.Resolve(In("interior_home"), c));
        Assert.Equal("venue", SoundtrackSituation.Resolve(In("interior_bar"), c));
        Assert.Equal("arena", SoundtrackSituation.Resolve(In("arena_yard"), c));
        Assert.Equal("outdoors", SoundtrackSituation.Resolve(In("interior_arena_lobby"), c));   // longest prefix wins
        Assert.Equal("title", SoundtrackSituation.Resolve(In(title: true, stars: 3), c));
        Assert.Equal("arena", SoundtrackSituation.Resolve(In(arena: true, stars: 3), c));
        Assert.Equal("danger", SoundtrackSituation.Resolve(In(stars: 1), c));
        Assert.Equal("danger", SoundtrackSituation.Resolve(In("interior_bar", sinceViolence: 3f), c));
        Assert.Equal("outdoors", SoundtrackSituation.Resolve(In(sinceViolence: 30f), c));
        Assert.Equal("ride", SoundtrackSituation.Resolve(In(cutscene: "train_ribnita_to_moscow"), c));
        Assert.Equal("casino", SoundtrackSituation.Resolve(In("interior_home", casino: true), c));
    }

    [Fact]
    public void PlayableFile_IsTheCachedWav_ForAnMp3()
    {
        Assert.Equal(Path.Combine("audio", "soundtrack", ".cache", "Spring1.wav"),
            SoundtrackCatalog.PlayableFile("audio/soundtrack/Spring1.mp3"));
        Assert.Equal("audio/x.wav", SoundtrackCatalog.PlayableFile("audio/x.wav"));
    }

    [Fact]
    public void Catalog_RejectsUnknownSeasonsAndDayparts()
    {
        Assert.Throws<InvalidDataException>(() => SoundtrackCatalog.Parse(
            """{ "tracks": [ { "id": "a", "file": "a.mp3", "seasons": ["monsoon"] } ] }""", "t"));
        Assert.Throws<InvalidDataException>(() => SoundtrackCatalog.Parse(
            """{ "dayparts": [ { "id": "day", "from": 6, "to": 20 } ], "tracks": [ { "id": "a", "file": "a.mp3", "times": ["dusk"] } ] }""", "t"));
    }

    [Fact]
    public void WavStreamReader_StreamsTheSamples_InWholeFrames_PastExtraChunks()
    {
        var samples = Enumerable.Range(0, 1000).SelectMany(i => BitConverter.GetBytes((short)(i * 3))).ToArray(); // 500 stereo frames
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.ASCII, leaveOpen: true))
        {
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(4 + 8 + 16 + 8 + 6 + 8 + samples.Length);
            w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt "));
            w.Write(16);
            w.Write((short)1);
            w.Write((short)2);
            w.Write(44100);
            w.Write(44100 * 4);
            w.Write((short)4);
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("FLLR"));   // afconvert pads its header like this
            w.Write(6);
            w.Write(new byte[6]);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(samples.Length);
            w.Write(samples);
        }

        ms.Position = 0;
        using var reader = new WavStreamReader(ms, "test.wav");
        Assert.Equal(44100, reader.Format.SampleRate);
        Assert.Equal(2, reader.Format.Channels);
        var buf = new byte[300];   // not a whole number of frames: reads must still be
        var all = new List<byte>();
        int n;
        while ((n = reader.Read(buf)) > 0)
        {
            Assert.Equal(0, n % 4);
            all.AddRange(buf.Take(n));
        }

        Assert.True(reader.AtEnd);
        Assert.Equal(samples, all.ToArray());
    }

    [Fact]
    public void Settings_MusicVolumeIsClamped_AndDefaultsBelowFull()
    {
        var s = new OpenSandbox2D.Save.GameSettings();
        Assert.InRange(s.MusicVolume, 1, 9);
        s.MusicVolume = 42;
        Assert.Equal(10, s.Clamped().MusicVolume);
    }

    [Fact]
    public void CalendarSeasons_AllMapToDistinctEligibleSoundtrackPools()
    {
        var contentDir = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");
        var soundtrack = SoundtrackCatalog.LoadFromFile(Path.Combine(contentDir, "data", "soundtrack.json"));
        var calendarCfg = CalendarConfig.LoadFromFile(Path.Combine(contentDir, "data", "seasons.json"));
        var day = 1;
        var calendar = new GameCalendar(calendarCfg, () => day, () => 10f);
        var planner = new SoundtrackPlanner(soundtrack, new Random(1));

        var seenTracks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var season in SeasonNames.All)
        {
            calendar.SetDate(season, 1);
            var ctx = new SoundtrackContext(SeasonNames.Id(calendar.CurrentSeason), 10f, "outdoors");
            var eligible = planner.Eligible(in ctx);
            Assert.NotEmpty(eligible);
            foreach (var id in eligible)
                Assert.True(seenTracks.Add(id), $"Season {season} overlapped track '{id}' with another season");
        }

        Assert.Equal(soundtrack.Tracks.Count, seenTracks.Count);
    }

    [Fact]
    public void ContentSoundtrack_StopsQueueingAtEveningDusk_AndBaselineGainIs70Percent()
    {
        var contentDir = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");
        var soundtrack = SoundtrackCatalog.LoadFromFile(Path.Combine(contentDir, "data", "soundtrack.json"));
        var planner = new SoundtrackPlanner(soundtrack, new Random(7));

        // Morning & afternoon have seasonal music; evening/dusk (18:00+) and night do not queue new pieces.
        foreach (var season in SoundtrackSeason.All)
        {
            Assert.NotEmpty(planner.Eligible(new SoundtrackContext(season, 9f, "outdoors")));
            Assert.NotEmpty(planner.Eligible(new SoundtrackContext(season, 15f, "outdoors")));
            Assert.Empty(planner.Eligible(new SoundtrackContext(season, 18.5f, "outdoors")));
            Assert.Empty(planner.Eligible(new SoundtrackContext(season, 20f, "outdoors")));
            Assert.Empty(planner.Eligible(new SoundtrackContext(season, 23f, "outdoors")));
        }

        // Baseline music gain is toned down to 70% of full raw gain and respects the Music volume slider.
        Assert.Equal(0.70f, Game1.MusicBaselineGain, 0.001f);
        var settings = new OpenSandbox2D.Save.GameSettings { Volume = 8, MusicVolume = 7 };
        Assert.Equal(0.875f * 0.70f * 0.8f * 0.7f, Game1.ComputeMusicMasterVolume(settings), 0.0001f);
        settings.MusicVolume = 0;
        Assert.Equal(0f, Game1.ComputeMusicMasterVolume(settings), 0.0001f);
    }
}
