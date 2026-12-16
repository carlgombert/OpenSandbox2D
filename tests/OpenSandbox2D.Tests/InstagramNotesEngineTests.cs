using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Story;
using OpenSandbox2D.World;
using Xunit;

namespace OpenSandbox2D.Tests;

/// <summary>Engine pieces the Instagram Notes side mission added: recorded music, scripted shots, cutscene steps.</summary>
public class InstagramNotesEngineTests
{
    private sealed class State : IStoryState
    {
        public HashSet<string> FlagSet { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string MapId => "interior_como_tap";
        public int Day => 1;
        public float Hour => 21f;
        public bool HasFlag(string flag) => FlagSet.Contains(flag);
        public void SetFlag(string flag) => FlagSet.Add(flag);
        public void ClearFlag(string flag) => FlagSet.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => false;
        public bool IsNpcDead(string npcId) => false;
    }

    // ---- WAV

    private static byte[] Wav(int rate, short channels, short bits, int frames, short format = 1, bool listChunk = true)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        var blockAlign = (short)(channels * bits / 8);
        var data = frames * blockAlign;
        w.Write("RIFF"u8);
        w.Write(0);
        w.Write("WAVE"u8);
        w.Write("fmt "u8);
        w.Write(16);
        w.Write(format);
        w.Write(channels);
        w.Write(rate);
        w.Write(rate * blockAlign);
        w.Write(blockAlign);
        w.Write(bits);
        if (listChunk)
        {
            w.Write("LIST"u8);
            w.Write(5);             // odd size: padded to 6
            w.Write("INFOx"u8);
            w.Write((byte)0);
        }

        w.Write("data"u8);
        w.Write(data);
        for (var i = 0; i < data; i++)
            w.Write((byte)(i & 0xFF));
        w.Flush();
        var bytes = ms.ToArray();
        BitConverter.GetBytes(bytes.Length - 8).CopyTo(bytes, 4);
        return bytes;
    }

    [Fact]
    public void Wav_ParsesStereo16_SkippingOtherChunks()
    {
        var pcm = WavPcm.Parse(Wav(44100, 2, 16, 44100 * 3), "t.wav");
        Assert.Equal(44100, pcm.SampleRate);
        Assert.Equal(2, pcm.Channels);
        Assert.Equal(4, pcm.BlockAlign);
        Assert.Equal(44100 * 3 * 4, pcm.DataLength);
        Assert.Equal(3f, pcm.DurationSeconds, 0.001f);
        Assert.Equal(12 + 24 + 14 + 8, pcm.DataOffset);
    }

    [Fact]
    public void Wav_StartOffset_IsFrameAligned_AndFallsBackPastTheEnd()
    {
        var pcm = WavPcm.Parse(Wav(8000, 2, 16, 24000), "t.wav");
        var (offset, length) = pcm.From(1.5f);
        Assert.Equal(pcm.DataOffset + 12000 * 4, offset);
        Assert.Equal(12000 * 4, length);
        Assert.Equal(0, (offset - pcm.DataOffset) % pcm.BlockAlign);
        Assert.Equal((pcm.DataOffset, pcm.DataLength), pcm.From(10f));   // song shorter than the offset: whole song
    }

    [Fact]
    public void Wav_LowPassDullsHighFrequenciesWhilePreservingBass()
    {
        const int rate = 8000;
        static byte[] Tone(int frequency)
        {
            const int sampleRate = 8000;
            const int frames = sampleRate;
            var samples = new byte[frames * sizeof(short)];
            for (var frame = 0; frame < frames; frame++)
            {
                var value = (short)(8000 * MathF.Sin(2f * MathF.PI * frequency * frame / sampleRate));
                System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(samples.AsSpan(frame * sizeof(short)), value);
            }

            return samples;
        }

        static double Rms(ReadOnlySpan<byte> samples)
        {
            double sum = 0;
            var count = samples.Length / sizeof(short);
            for (var frame = 0; frame < count; frame++)
            {
                var sample = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(samples.Slice(frame * sizeof(short), sizeof(short)));
                sum += sample * sample;
            }

            return Math.Sqrt(sum / count);
        }

        var low = Tone(100);
        var high = Tone(2000);
        var lowBefore = Rms(low);
        var highBefore = Rms(high);
        var pcm = new WavPcm(rate, 1, 0, low.Length);
        pcm.ApplyLowPass(low, 500f);
        pcm.ApplyLowPass(high, 500f);

        Assert.True(Rms(low) > lowBefore * 0.8);
        Assert.True(Rms(high) < highBefore * 0.4);
    }

    [Theory]
    [InlineData(3, (short)8)]     // 8-bit
    [InlineData(3, (short)24)]    // 24-bit
    public void Wav_RejectsNon16Bit(int unused, short bits)
    {
        _ = unused;
        var ex = Assert.Throws<InvalidDataException>(() => WavPcm.Parse(Wav(44100, 2, bits, 100), "song.wav"));
        Assert.Contains("16-bit PCM", ex.Message);
    }

    [Fact]
    public void Wav_RejectsNonRiff()
    {
        Assert.Throws<InvalidDataException>(() => WavPcm.Parse(new byte[64], "x.wav"));
        Assert.Throws<InvalidDataException>(() => WavPcm.Parse(Wav(44100, 2, 16, 10, format: 3), "float.wav"));
    }

    [Fact]
    public void Wav_TheComoSong_IsPlayable()
    {
        var path = Path.Combine(RepoRoot(), "content", "audio", "como_karaoke.wav");
        if (!File.Exists(path))
            return;   // optional asset: the bar is silent without it
        var bytes = File.ReadAllBytes(path);
        var pcm = WavPcm.Parse(bytes, "como_karaoke.wav");
        var track = MusicCatalog.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "music.json")).Tracks.Single(t => t.Id == "como_karaoke");
        Assert.True(pcm.DurationSeconds > track.StartSeconds + 30f, "the loop after the start offset should be a real song");
    }

    // ---- music

    private const string Music = """
        { "tracks": [ { "id": "k", "file": "audio/k.wav", "map": "interior_como_tap", "startSeconds": 60, "volume": 0.5, "fadeSeconds": 1,
                        "silentWhen": { "flag": "shot", "notFlag": "cloned" } } ] }
        """;

    [Fact]
    public void MusicCatalog_ParsesTrack()
    {
        var t = MusicCatalog.Parse(Music, "m").Tracks.Single();
        Assert.Equal(60f, t.StartSeconds);
        Assert.Equal(0.5f, t.Volume);
        Assert.NotNull(t.SilentWhen);
        Assert.Throws<InvalidDataException>(() => MusicCatalog.Parse("""{ "tracks": [ { "id": "k", "file": "a", "map": "m", "volume": 2 } ] }""", "m"));
    }

    [Fact]
    public void MusicCatalog_ShippedFile_Loads()
    {
        var cat = MusicCatalog.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "music.json"));
        var k = Assert.Single(cat.Tracks, t => t.Id == "como_karaoke");
        Assert.Equal("interior_como_tap", k.Map);
        Assert.Equal(0f, k.StartSeconds);      // the file already starts where the song should
        Assert.Equal(0.2f, k.Volume);
        Assert.Equal(1800f, k.LowPassHz);
    }

    [Fact]
    public void MusicPlanner_FadesInOnItsMap_OutOffIt()
    {
        var tracks = MusicCatalog.Parse(Music, "m").Tracks;
        var p = new MusicPlanner();
        var s = new State();
        p.Update(tracks, "interior_como_tap", s, false, 0.5f);
        Assert.Equal(0.25f, p.VolumeOf("k"), 0.001f);
        p.Update(tracks, "interior_como_tap", s, false, 5f);
        Assert.Equal(0.5f, p.VolumeOf("k"), 0.001f);
        p.Update(tracks, "town_center", s, false, 0.5f);
        Assert.Equal(0.25f, p.VolumeOf("k"), 0.001f);
    }

    [Fact]
    public void MusicPlanner_TheShotCutsTheSong_UntilMorrieIsBack()
    {
        var tracks = MusicCatalog.Parse(Music, "m").Tracks;
        var p = new MusicPlanner();
        var s = new State();
        p.Update(tracks, "interior_como_tap", s, false, 5f);
        s.SetFlag("shot");
        p.Update(tracks, "interior_como_tap", s, false, 1f / 60f);
        Assert.Equal(0f, p.VolumeOf("k"));          // no fade: dead air
        p.Update(tracks, "interior_como_tap", s, false, 10f);
        Assert.Equal(0f, p.VolumeOf("k"));
        s.SetFlag("cloned");
        p.Update(tracks, "interior_como_tap", s, false, 5f);
        Assert.Equal(0.5f, p.VolumeOf("k"), 0.001f);
    }

    [Fact]
    public void MusicPlanner_DuckAndCut()
    {
        var tracks = MusicCatalog.Parse(Music, "m").Tracks;
        var p = new MusicPlanner();
        var s = new State();
        p.Update(tracks, "interior_como_tap", s, false, 5f);
        p.Duck(0.4f, 2f);
        p.Update(tracks, "interior_como_tap", s, false, 1f);
        Assert.Equal(0.7f, p.DuckLevel, 0.001f);
        p.Update(tracks, "interior_como_tap", s, false, 1f);
        Assert.Equal(0.2f, p.VolumeOf("k"), 0.001f);
        p.Duck(0f, 0f);
        Assert.Equal(0f, p.VolumeOf("k"));
        p.ReleaseDuck(1f);
        p.Update(tracks, "interior_como_tap", s, false, 1f);
        Assert.Equal(0.5f, p.VolumeOf("k"), 0.001f);
    }

    // ---- cutscene steps

    [Fact]
    public void CutsceneLoader_ParsesGunShootAndMusic()
    {
        var script = CutsceneLoader.ParseJson("""
            { "id": "t", "steps": [
              { "type": "music", "volume": 0.35, "fade": 2 },
              { "type": "npc_gun", "npcId": "vivian", "aimNpc": "roommate_morrie" },
              { "type": "shoot", "from": "vivian", "target": "roommate_morrie" },
              { "type": "npc_gun", "npcId": "vivian", "drawn": false },
              { "type": "music", "volume": 0, "fade": 0 }
            ] }
            """);
        Assert.Equal(new MusicStep(0.35f, 2f), script.Steps[0]);
        Assert.Equal(new NpcGunStep("vivian", true, "roommate_morrie"), script.Steps[1]);
        Assert.Equal(new ShootStep("vivian", "roommate_morrie", null, "head"), script.Steps[2]);
        Assert.Equal(new NpcGunStep("vivian", false), script.Steps[3]);
    }

    [Fact]
    public void CutsceneRunner_EmitsGunShootAndMusicEvents()
    {
        var script = CutsceneLoader.ParseJson("""
            { "id": "t", "steps": [
              { "type": "npc_gun", "npcId": "vivian", "aimTileX": 3, "aimTileY": 4 },
              { "type": "shoot", "from": "vivian", "target": "roommate_morrie", "weapon": "sawed_off" },
              { "type": "music", "volume": 0, "fade": 0 }
            ] }
            """);
        var runner = new CutsceneRunner();
        runner.Start(script);
        runner.Advance(1f / 60f, false, false);
        var events = runner.DrainEvents().ToList();
        Assert.Contains(new CutsceneNpcGunEvent("vivian", true, null, 3f, 4f), events);
        Assert.Contains(new CutsceneShootEvent("vivian", "roommate_morrie", "sawed_off", "head"), events);
        Assert.Contains(new CutsceneMusicEvent(0f, 0f), events);
    }

    // ---- scripted execution

    private static TileMap Room()
    {
        var tiles = new int[20 * 10];
        Array.Fill(tiles, 1);
        return new TileMap("m", 20, 10, 16, tiles, new bool[20 * 10], 1, 1);
    }

    [Fact]
    public void Execute_KillsAProtectedCastMember_AndTakesTheHead()
    {
        var map = Room();
        var shotgun = new Weapon { Id = "sawed_off", Damage = 14, PelletCount = 8, FireInterval = 0.8f, MagazineSize = 2, ProjectileSpeed = 700, Range = 160, Knockback = 60 };
        var sys = new CombatSystem(new CombatConfig(), new Dictionary<string, Weapon> { ["sawed_off"] = shotgun }, map.IsBlocked, seed: 3);
        var vivian = new Npc("vivian", "", "Vivian", "m", 6, 4, 16, "", "fog", PanicKind.Fight, maxHealth: 400);
        var morrie = new Npc("roommate_morrie", "", "Morrie", "m", 7, 4, 16, "roommate_morrie", "fog", maxHealth: 100);
        Assert.False(morrie.CanBeKilled);

        Assert.True(sys.Execute(vivian, morrie, "sawed_off", map, HitZone.Head));

        Assert.True(morrie.IsDead);
        Assert.True(morrie.BodyDamage.IsDecapitated);
        Assert.False(vivian.IsDead);
        Assert.Contains(sys.Events, e => e.Kind == CombatEventKind.Shot && e.Npc == vivian && e.WeaponId == "sawed_off");
        var kill = Assert.Single(sys.Events, e => e.Kind == CombatEventKind.NpcKilled);
        Assert.False(kill.HeadPopped);                          // torn off whole: the head flies
        Assert.Equal(DismemberedParts.Head, kill.Severed);
        Assert.NotEmpty(sys.Projectiles);                      // a real volley left the barrel
        Assert.False(kill.FromPlayer);

        var x0 = morrie.X;
        for (var i = 0; i < 30; i++)
            sys.StepBodies(1f / 60f, map, new[] { vivian, morrie }, new Player(0, 0, 0));
        Assert.True(morrie.X > x0, "the body is thrown back, away from the shooter");
        Assert.False(sys.Execute(vivian, morrie, "sawed_off", map, HitZone.Head));   // already dead
    }

    private static string RepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "global.json")))
            dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("repo root not found");
    }
}
