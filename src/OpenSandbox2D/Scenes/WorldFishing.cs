using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Fishing;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Rendering.Fx;
using OpenSandbox2D.Seasons;
using OpenSandbox2D.Ui;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Fishing glue for <see cref="WorldScene"/>: finds spots, runs the <see cref="FishingSession"/> from the
/// player's held button, pays out catches, and drives sound, effects and the painter.
/// </summary>
public sealed class WorldFishing
{
    private readonly FishingCatalog? _catalog;
    private readonly string _mapId;
    private readonly Inventory _inventory;
    private readonly ItemCatalog _items;
    private readonly EventBus _events;
    private readonly Func<float> _hour;
    private readonly Func<Season>? _season;
    private readonly ISfxSink? _sfx;
    private readonly FishingPainter _painter;
    private readonly FishingFx _fx = new();
    private Random _rng = new();
    private readonly List<(float Delay, string Id, float Volume, float Pitch)> _pendingSfx = new();
    private FishingSession? _session;
    private FishingSpot? _spot;
    private float _reelTick;

    public WorldFishing(
        FishingCatalog? catalog,
        string mapId,
        Inventory inventory,
        ItemCatalog items,
        EventBus events,
        Func<float> hour,
        SpriteFactory sprites,
        ISfxSink? sfx,
        Func<Season>? season = null)
    {
        _catalog = catalog;
        _mapId = mapId;
        _inventory = inventory;
        _items = items;
        _events = events;
        _hour = hour;
        _season = season;
        _sfx = sfx;
        _painter = new FishingPainter(sprites);
    }

    public bool Active => _session is not null;
    public FishingSession? Session => _session;

    public FishingSpot? SpotAt(int tx, int ty) => _catalog?.SpotAt(_mapId, tx, ty);

    public void Start(FishingSpot spot)
    {
        if (_catalog is null)
            return;
        _spot = spot;
        _session = new FishingSession(_catalog.Tuning, _catalog.Fish, _hour, _rng, _season);
        _fx.Reset();
        _pendingSfx.Clear();
    }

    public void Stop()
    {
        if (_session is { LineOut: true })
            _sfx?.Play("fish_reel", 0.5f);
        _session = null;
        _spot = null;
    }

    /// <summary>Esc, or walking while the line is in, puts the rod away.</summary>
    public bool ShouldExit(in PlayerIntent intent) =>
        _session is not null && (intent.Cancel || (_session.Idle && (intent.MoveX != 0 || intent.MoveY != 0)));

    /// <summary>Which way the angler faces (the spot's cast direction).</summary>
    public Facing Facing => _spot is null ? Facing.South : FacingOf(_spot);

    /// <summary>Steps the rod from the held button. The scene moves (or rather holds) the player.</summary>
    public void Update(in PlayerIntent intent, float dt, Player player)
    {
        if (_session is null || _spot is null)
            return;
        _session.Update(dt, intent.Hold);
        var rig = Rig(player);
        var bob = FishingPainter.Bobber(_session, _fx, rig, _catalog!.Tuning.CastFlight);
        _fx.Update(dt, _session, bob.X, bob.Y);
        HandleCues(_session);
        PlayPendingSounds(dt);
        // a story beat can put the rod away mid-catch (Peter's third fish): nothing left to reel
        if (_session is null)
        {
            _pendingSfx.Clear();
            return;
        }

        ReelClicks(dt, _session, intent.Hold);
    }

    private void HandleCues(FishingSession s)
    {
        foreach (var cue in s.Cues)
        {
            switch (cue)
            {
                case FishingCue.Cast:
                    _sfx?.Play("fish_cast", 0.4f + 0.4f * s.Power, pitch: 0.3f * s.Power);
                    break;
                case FishingCue.Splash:
                    _sfx?.Play("fish_splash", 0.55f);
                    break;
                case FishingCue.Nibble:
                    _sfx?.Play("fish_nibble", 0.35f, pitch: (float)_rng.NextDouble() * 0.3f);
                    break;
                case FishingCue.Bite:
                    _sfx?.Play("fish_bite", 0.85f);
                    break;
                case FishingCue.Hook:
                    _sfx?.Play("fish_splash", 0.6f, pitch: 0.3f);
                    break;
                case FishingCue.Caught:
                    Land(s);
                    break;
                case FishingCue.Escaped:
                    _sfx?.Play("fish_escape", 0.6f);
                    _events.Publish(new HudToast($"The {Name(s.Fish!.Id).ToLowerInvariant()} got away…", Icon(s.Fish.Id)));
                    break;
                case FishingCue.Missed:
                    _sfx?.Play("fish_escape", 0.4f, pitch: 0.3f);
                    _events.Publish(new HudToast("Too slow, it slipped the hook"));
                    break;
                case FishingCue.ReelIn:
                    _sfx?.Play("fish_reel", 0.5f);
                    break;
            }
        }
    }

    private void Land(FishingSession s)
    {
        var fish = s.Fish!;
        var name = Name(fish.Id);
        var left = _inventory.Give(fish.Id, 1, notify: false);
        // little rising arpeggio; a perfect catch gets the top note
        Chime(0f, 0f);
        Chime(0.11f, 0.33f);
        Chime(0.22f, 0.58f);
        if (s.Perfect)
            Chime(0.33f, 1f);
        if (left > 0)
        {
            _events.Publish(new HudToast($"Bag full, threw the {name.ToLowerInvariant()} back", Icon(fish.Id)));
            return;
        }

        var text = fish.Junk
            ? $"Reeled in {Article(name)} {name.ToLowerInvariant()}"
            : $"{(s.Perfect ? "Perfect! " : "Caught ")}{(s.Perfect ? name : $"{Article(name)} {name.ToLowerInvariant()}")} · {s.CatchCm} cm";
        _events.Publish(new HudToast(text, Icon(fish.Id)));
        _events.Publish(new FishCaughtEvent(fish.Id, fish.Junk));
    }

    private void Chime(float delay, float pitch) => _pendingSfx.Add((delay, "fish_catch", 0.55f, pitch));

    private void PlayPendingSounds(float dt)
    {
        for (var i = _pendingSfx.Count - 1; i >= 0; i--)
        {
            var p = _pendingSfx[i];
            p.Delay -= dt;
            if (p.Delay <= 0f)
            {
                _sfx?.Play(p.Id, p.Volume, pitch: p.Pitch);
                _pendingSfx.RemoveAt(i);
            }
            else
            {
                _pendingSfx[i] = p;
            }
        }
    }

    private void ReelClicks(float dt, FishingSession s, bool held)
    {
        if (s.Phase != FishingPhase.Reeling)
            return;
        // reel clicks: fast while cranking, slow ratchet while the fish runs
        _reelTick -= dt;
        if (_reelTick <= 0f)
        {
            _sfx?.Play("fish_reel", held ? 0.28f : 0.16f, pitch: s.InBar ? 0.2f : -0.2f);
            _reelTick = held ? 0.07f : 0.16f;
        }
    }

    public IReadOnlyList<HudHint> Hints()
    {
        if (_session is null)
            return Array.Empty<HudHint>();
        var main = _session.Phase switch
        {
            FishingPhase.Ready => "Hold to cast",
            FishingPhase.Charging => "Release to cast",
            FishingPhase.Casting => "…",
            FishingPhase.Waiting => "Reel in",
            FishingPhase.Bite => "Hook it!",
            FishingPhase.Reeling => "Hold to lift",
            _ => "Continue"
        };
        return new[] { new HudHint("Space", main), new HudHint("Esc", "Put away") };
    }

    // ------------------------------------------------------------------ drawing

    public void DrawWorld(SpriteBatch sb, Player player, float camX, float camY)
    {
        if (_session is null)
            return;
        _painter.DrawWorld(sb, _session, _fx, Rig(player), _catalog!.Tuning.CastFlight, camX, camY);
    }

    public void DrawOverlay(SpriteBatch sb, Player player, float camX, float camY)
    {
        if (_session is null)
            return;
        var icon = _session.Fish is { } f ? Icon(f.Id) : null;
        _painter.DrawOverlay(sb, _session, _fx, Rig(player), camX, camY, icon);
    }

    private FishingRig Rig(Player player)
    {
        var (dx, dy) = _spot?.Cast.ToLowerInvariant() switch
        {
            "north" => (0f, -1f),
            "east" => (1f, 0f),
            "west" => (-1f, 0f),
            _ => (0f, 1f)
        };
        return new FishingRig(player.X + Player.BodyWidth / 2f, player.Y + Player.BodyHeight, dx, dy);
    }

    private static Facing FacingOf(FishingSpot spot) => spot.Cast.ToLowerInvariant() switch
    {
        "north" => Facing.North,
        "east" => Facing.East,
        "west" => Facing.West,
        _ => Facing.South
    };

    private string Name(string id) => _items.GetOrFallback(id).NameEn;
    private string Icon(string id) => _items.GetOrFallback(id).Icon;

    private static string Article(string name) =>
        name.Length > 0 && "aeiouAEIOU".Contains(name[0]) ? "an" : "a";

    // ------------------------------------------------------------------ harness

    /// <summary>Harness: start fishing on the first spot and fast-forward to a phase for a screenshot.</summary>
    public bool DebugStage(string phase, Player player, TileMap map)
    {
        var spot = _catalog?.Spots.FirstOrDefault(s => string.Equals(s.Map, _mapId, StringComparison.OrdinalIgnoreCase));
        if (spot is null)
            return false;
        player.SetPosition((spot.X + spot.W / 2f) * map.TileSize - Player.BodyWidth / 2f,
            (spot.Y + spot.H - 1) * map.TileSize + 2f);
        const float dt = 1f / 60f;
        // deterministic shot: first seed whose bite is a real fish (not junk)
        for (var seed = 1; seed < 50; seed++)
        {
            _rng = new Random(seed);
            var probe = new FishingSession(_catalog!.Tuning, _catalog.Fish, _hour, new Random(seed), _season);
            probe.Update(dt, false);
            for (var i = 0; i < 26; i++)
                probe.Update(dt, true);
            for (var i = 0; i < 60 * 30 && probe.Phase != FishingPhase.Bite; i++)
                probe.Update(dt, false);
            if (probe.Fish is { Junk: false })
                break;
        }

        Start(spot);
        void Step(bool hold)
        {
            player.Update(map, PlayerIntent.None(0), dt, Facing);
            Update(new PlayerIntent(0, 0, 0, false, hold: hold), dt, player);
        }

        Step(false);
        var want = phase.ToLowerInvariant();
        if (want == "ready")
        {
            for (var i = 0; i < 30; i++)
                Step(false);
            return true;
        }

        // charge to ~80% power
        for (var i = 0; i < 26; i++)
            Step(true);
        if (want == "charge")
            return true;
        Step(false);
        if (want == "cast")
        {
            for (var i = 0; i < 18; i++)
                Step(false);
            return true;
        }

        for (var i = 0; i < 60 * 30 && _session!.Phase != FishingPhase.Bite; i++)
        {
            Step(false);
            if (want == "wait" && _session.Phase == FishingPhase.Waiting && _session.PhaseTime > 1.3f)
                return true;
        }
        if (want == "bite")
        {
            for (var i = 0; i < 6; i++)
                Step(false);
            return true;
        }

        Step(true);
        if (_session!.Phase != FishingPhase.Reeling)
            return want == "catch";
        // reel with a simple tracker; "reel" stops mid-fight
        for (var i = 0; i < 60 * 40 && _session.Phase == FishingPhase.Reeling; i++)
        {
            if (want == "reel" && i > 90)
                return true;
            var mid = _session.Bar!.Position + _session.Bar.Size * 0.5f;
            Step(_session.FishMotion!.Position > mid + 0.02f ? _session.Bar.Velocity < 1f : _session.Bar.Velocity < -0.6f);
        }

        for (var i = 0; i < 20; i++)
            Step(false);
        return true;
    }
}
