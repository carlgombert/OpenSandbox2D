using System.Globalization;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Market;
using OpenSandbox2D.Net;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Seasons;
using OpenSandbox2D.Weather;

namespace OpenSandbox2D;

/// <summary>
/// Host-authoritative weather lifecycle, seasonal climate binding, lightning/thunder audio dispatch,
/// lighting grade hook, LAN sync, harness staging, and the <c>weather</c> console command.
/// </summary>
public partial class Game1
{
    private const float LanWeatherInterval = 0.5f;

    private WeatherSim _weather = null!;
    private WeatherSprites? _weatherSprites;
    private readonly List<WeatherEvent> _weatherEvents = new(8);
    private int _weatherPrevDay = 1;
    private float _weatherPrevHour = 12f;
    private float _lanWeatherTimer;
    private int _lastBroadcastStrikeSerial;

    public WeatherFrame CurrentWeather => _weather?.Frame ?? WeatherFrame.Calm;

    private void LoadWeather()
    {
        var catalog = WeatherCatalog.LoadFromFile(Path.Combine(_dataDir, "weather.json"));
        IClimate climate = new SeasonClimate(_calendar);
        var seed = unchecked((int)(StableHash.Of("freetown_weather") ^ 0x4a2f19u));
        _weather = new WeatherSim(seed, catalog, climate);
        _weatherSprites = new WeatherSprites(GraphicsDevice);
        _weatherPrevDay = _clock.Day;
        _weatherPrevHour = _clock.Hour;
        _lastBroadcastStrikeSerial = _weather.StrikeSerial;

        if (string.IsNullOrWhiteSpace(_harness.Weather))
            _weather.Update(0f, 0f, _clock.Day, _clock.Hour, _weatherEvents);
        else
            ApplyHarnessWeatherInitial();

        _log.Info($"Weather: {_weather.Describe()}");
    }

    private void ReloadWeather()
    {
        if (_weather is null)
            return;
        var prev = _weather.Snapshot();
        var wasLocked = _weather.Locked;
        var catalog = WeatherCatalog.LoadFromFile(Path.Combine(_dataDir, "weather.json"));
        IClimate climate = new SeasonClimate(_calendar);
        var seed = unchecked((int)(StableHash.Of("freetown_weather") ^ 0x4a2f19u));
        _weather = new WeatherSim(seed, catalog, climate);
        _weather.Force(prev.Kind, instant: true, lockSpell: wasLocked);
        _weather.SetGround(prev.Wetness, prev.Puddles, prev.SnowCover);
        _weather.Update(0f, 0f, _clock.Day, _clock.Hour, _weatherEvents);
    }

    private void UnloadWeather()
    {
        _weatherSprites?.Dispose();
        _weatherSprites = null;
    }

    private void UpdateWeather(float dt)
    {
        if (_weather is null)
            return;

        _weather.Authoritative = !IsLanGuest;
        var elapsedHours = ComputeElapsedClockHours();
        _weatherEvents.Clear();
        _weather.Update(dt, elapsedHours, _clock.Day, _clock.Hour, _weatherEvents);
        DispatchWeatherEvents();
        PublishWeatherToMarket();

        if (IsLanHost && _netHost is not null && _netHost.GuestIds.Any())
        {
            var strikeFired = _weather.StrikeSerial != _lastBroadcastStrikeSerial;
            if (strikeFired || Tick(ref _lanWeatherTimer, dt, LanWeatherInterval))
            {
                _lastBroadcastStrikeSerial = _weather.StrikeSerial;
                _netHost.Broadcast(ToNetWeather(_weather.Snapshot()));
            }
        }
    }

    private WeatherKind? _marketWeatherSpell;

    /// <summary>Host only: a new spell (heavy rain, storm, unseasonal snow) is news for the stock market.</summary>
    private void PublishWeatherToMarket()
    {
        if (_weather is null || IsLanGuest || _weather.Target == _marketWeatherSpell)
            return;
        var first = _marketWeatherSpell is null;
        _marketWeatherSpell = _weather.Target;
        if (first)
            return;   // the weather the session started with is not news
        var season = _calendar?.CurrentSeason ?? Season.Spring;
        if (WeatherMarketSignal.SubjectFor(_weather.Target, season) is { } subject)
            _events.Publish(new MarketGameEvent("weather", SubjectId: subject));
    }

    private void AdvanceWeatherOnSleep(int prevDay, float prevHour)
    {
        if (_weather is null || IsLanGuest)
            return;

        var totalHours = (_clock.Day - prevDay) * 24f + (_clock.Hour - prevHour);
        if (totalHours > 0f)
        {
            _weatherEvents.Clear();
            _weather.Update(0f, totalHours, _clock.Day, _clock.Hour, _weatherEvents);
            _weatherEvents.Clear(); // don't play stale thunder after waking up
        }

        _weatherPrevDay = _clock.Day;
        _weatherPrevHour = _clock.Hour;
        BroadcastWeatherNow();
    }

    private float ComputeElapsedClockHours()
    {
        var day = _clock.Day;
        var hour = _clock.Hour;
        var delta = (day - _weatherPrevDay) * 24f + (hour - _weatherPrevHour);
        _weatherPrevDay = day;
        _weatherPrevHour = hour;
        // Guard against clock jumps backwards (save load / debug fx hour).
        return delta > 0f && delta < 48f ? delta : 0f;
    }

    private void DispatchWeatherEvents()
    {
        if (_weatherEvents.Count == 0)
            return;

        var world = _scenes.Current as WorldScene;
        var indoor = world is not null && world.IsInterior;

        foreach (var ev in _weatherEvents)
        {
            switch (ev.Kind)
            {
                case WeatherEventKind.Lightning:
                    world?.NotifyLightning(ev.Strength, ev.Seed);
                    break;
                case WeatherEventKind.Thunder:
                    if (_sfx is not null)
                    {
                        var id = ev.Distance < 0.42f ? WorldSfx.ThunderNear : WorldSfx.ThunderFar;
                        var vol = Math.Clamp(0.28f + ev.Strength * 0.72f, 0.15f, 1f);
                        if (indoor)
                            vol *= 0.45f;
                        var pitch = indoor ? -0.18f : (0.1f - ev.Distance * 0.25f);
                        var pan = (PuddleSites.Unit(PuddleSites.Hash(ev.Seed, 17, 91)) - 0.5f) * 0.75f;
                        _sfx.Play(id, vol, pitch: pitch, pan: pan);
                    }
                    break;
            }
        }
    }

    private LightingSample ApplyWeatherLighting(in LightingSample sample, bool indoor) =>
        _weather is null ? sample : WeatherGrade.Apply(in sample, _weather.Frame, indoor);

    private float ApplyWeatherDaylight(float rawDaylight, bool indoor) =>
        _weather is null || indoor ? rawDaylight : WeatherGrade.Daylight(rawDaylight, _weather.Frame);

    private string? FormatWeatherDebugLine()
    {
        if (_weather is null)
            return null;
        var f = _weather.Frame;
        var lockTag = _weather.Locked ? "*" : "";
        return $"WX:{WeatherKinds.Label(f.Kind).ToUpperInvariant()}{lockTag} C{f.Cloud:0.0} R{f.Rain:0.0} S{f.Snow:0.0} F{f.Fog:0.0} W{f.WindSpeed:0.0} {f.TemperatureC:0}C";
    }

    private void ApplyHarnessWeatherInitial()
    {
        var spec = _harness.Weather ?? "";
        var parts = spec.Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !WeatherKinds.TryParse(parts[0], out var kind))
        {
            _log.Error($"Harness: unknown weather '{spec}'");
            return;
        }

        _weather.Force(kind, instant: true, lockSpell: true);
        // Advance a couple seconds in wind/gust model so slant and gusts read naturally on frame 1.
        _weatherEvents.Clear();
        _weather.Update(2.5f, 0f, _clock.Day, _clock.Hour, _weatherEvents);

        var mod = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
        if (mod == "dry")
            _weather.SetGround(0f, 0f, 0f);
        else if (mod == "wet")
            _weather.SetGround(1f, 0.85f, 0f);
        else if (mod == "snow")
            _weather.SetGround(0f, 0f, 0.9f);
        else if (mod == "flash")
        {
            _weatherEvents.Clear();
            _weather.Strike(0.15f, _weatherEvents);
        }
    }

    private void StageHarnessWeather(WorldScene world)
    {
        if (string.IsNullOrWhiteSpace(_harness.Weather))
            return;

        if (_harness.Weather.Contains(":flash", StringComparison.OrdinalIgnoreCase))
        {
            _weatherEvents.Clear();
            _weather.Strike(0.12f, _weatherEvents);
            foreach (var ev in _weatherEvents)
            {
                if (ev.Kind == WeatherEventKind.Lightning)
                    world.NotifyLightning(ev.Strength, ev.Seed);
            }
        }

        world.SeedWeatherView();
    }

    private string OnConsoleWeather(string[] args)
    {
        if (_weather is null)
            return "weather: unavailable";

        if (args.Length == 0 || string.Equals(args[0], "status", StringComparison.OrdinalIgnoreCase))
            return _weather.Describe();

        if (IsLanGuest)
            return "weather: only the host can change weather";

        var sub = args[0].ToLowerInvariant();
        if (sub is "auto" or "unlock")
        {
            _weather.Unlock();
            BroadcastWeatherNow();
            return $"weather unlocked ({_weather.Describe()})";
        }

        if (sub == "strike")
        {
            var dist = args.Length >= 2 && float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
                ? Math.Clamp(d, 0f, 1f)
                : 0.2f;
            _weatherEvents.Clear();
            _weather.Strike(dist, _weatherEvents);
            DispatchWeatherEvents();
            SyncLightingFromClock();
            BroadcastWeatherNow();
            return $"lightning strike at distance {dist:0.00} (thunder in {Lightning.ThunderDelay(dist):0.1}s)";
        }

        if (sub == "ground")
        {
            if (args.Length < 4 ||
                !float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var wet) ||
                !float.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var pud) ||
                !float.TryParse(args[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var snow))
                return "usage: weather ground <wet 0..1> <puddles 0..1> <snow 0..1>";
            _weather.SetGround(wet, pud, snow);
            BroadcastWeatherNow();
            return _weather.Describe();
        }

        if (!WeatherKinds.TryParse(sub, out var kind))
            return "usage: weather [clear|overcast|rain|heavy|storm|fog|snow] [instant|blend] | weather auto | weather strike [0..1] | weather ground <w> <p> <s>";

        var blend = args.Length >= 2 && string.Equals(args[1], "blend", StringComparison.OrdinalIgnoreCase);
        _weather.Force(kind, instant: !blend, lockSpell: true);
        if (!blend)
        {
            _weatherEvents.Clear();
            _weather.Update(0.1f, 0f, _clock.Day, _clock.Hour, _weatherEvents);
            if (_scenes.Current is WorldScene w)
                w.SeedWeatherView();
        }

        SyncLightingFromClock();
        BroadcastWeatherNow();
        return _weather.Describe();
    }

    private void SendWeatherToGuest(int netId)
    {
        if (_netHost is not null && _weather is not null)
            _netHost.Send(netId, ToNetWeather(_weather.Snapshot()));
    }

    private void BroadcastWeatherNow()
    {
        if (IsLanHost && _netHost is not null && _weather is not null)
        {
            _lastBroadcastStrikeSerial = _weather.StrikeSerial;
            _netHost.Broadcast(ToNetWeather(_weather.Snapshot()));
        }
    }

    private void ApplyRemoteWeather(WeatherSnapshotMessage m)
    {
        _weather?.ApplySnapshot(FromNetWeather(m));
    }

    public static WeatherSnapshotMessage ToNetWeather(in WeatherSnapshot s) => new(
        (byte)s.Kind,
        (byte)s.Target,
        s.Blend,
        s.Cloud,
        s.Rain,
        s.Snow,
        s.Fog,
        s.WindX,
        s.WindY,
        s.Gust,
        s.Wetness,
        s.Puddles,
        s.SnowCover,
        s.TemperatureC,
        s.StrikeSerial,
        s.StrikeDistance,
        s.StrikeSeed);

    public static WeatherSnapshot FromNetWeather(WeatherSnapshotMessage m) => new(
        Enum.IsDefined(typeof(WeatherKind), m.Kind) ? (WeatherKind)m.Kind : WeatherKind.Clear,
        Enum.IsDefined(typeof(WeatherKind), m.Target) ? (WeatherKind)m.Target : WeatherKind.Clear,
        m.Blend,
        m.Cloud,
        m.Rain,
        m.Snow,
        m.Fog,
        m.WindX,
        m.WindY,
        m.Gust,
        m.Wetness,
        m.Puddles,
        m.SnowCover,
        m.TemperatureC,
        m.StrikeSerial,
        m.StrikeDistance,
        m.StrikeSeed);
}
