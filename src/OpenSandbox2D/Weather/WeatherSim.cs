namespace OpenSandbox2D.Weather;

/// <summary>
/// Host-authoritative weather state machine. Spells of one <see cref="WeatherKind"/> last a few game hours, then the
/// climate's odds pick the next; the change blends smoothly, with clouds arriving before the rain and the rain
/// stopping before the clouds break. Wind gusts and lightning run in real seconds. Seeded and pure: the host runs it,
/// LAN guests mirror <see cref="Snapshot"/>s.
/// </summary>
public sealed class WeatherSim
{
    /// <summary>Longest slice the hour integration takes at once, so a long sleep still passes spell by spell.</summary>
    private const float MaxStepHours = 0.25f;

    private readonly WeatherCatalog _catalog;
    private readonly WindModel _wind;
    private readonly Lightning _lightning;
    private WeatherRng _rng;
    private WeatherProfile _from;
    private WeatherKind _fromKind;
    private WeatherKind _to;
    private WeatherKind? _queued;
    private float _blend = 1f;
    private float _spellLeft;
    private GroundWeather _ground;
    private float _temperature = 14f;
    private string _climateName = "";

    // Guest mirror.
    private WeatherSnapshot? _remote;
    private bool _remoteSynced;
    private WeatherFrame _remoteFrame = WeatherFrame.Calm;

    public WeatherSim(int seed, WeatherCatalog? catalog = null, IClimate? climate = null)
    {
        _catalog = catalog ?? WeatherCatalog.Default;
        Climate = climate ?? SeasonClimate.Fixed(Seasons.Season.Spring, Seasons.ClimateOdds.Mild);
        _rng = new WeatherRng(seed);
        _wind = new WindModel(seed);
        _lightning = new Lightning(seed);
        _fromKind = WeatherKind.Clear;
        _to = WeatherKind.Clear;
        _from = _catalog[WeatherKind.Clear];
        _spellLeft = _rng.Range(1f, 4f);
        Frame = Compose();
    }

    /// <summary>Swap in a seasons system at any time; the next spell uses its odds.</summary>
    public IClimate Climate { get; set; }

    /// <summary>Console-forced weather holds until <see cref="Unlock"/>.</summary>
    public bool Locked { get; private set; }

    /// <summary>False on a LAN guest: the frame comes from the host's snapshots.</summary>
    public bool Authoritative { get; set; } = true;

    public WeatherKind Current => _blend < 0.5f ? _fromKind : _to;
    public WeatherKind Target => _to;
    public float Blend => _blend;
    public float SpellHoursLeft => _spellLeft;
    public WeatherFrame Frame { get; private set; }
    public GroundWeather Ground => _ground;
    public int StrikeSerial => _lightning.Serial;

    /// <summary>
    /// Advance by <paramref name="dt"/> real (time-scaled) seconds and <paramref name="hours"/> game hours. Strikes and
    /// thunder land in <paramref name="events"/>.
    /// </summary>
    public void Update(float dt, float hours, int day, float hour, List<WeatherEvent> events)
    {
        if (!Authoritative)
        {
            UpdateRemote(dt, events);
            return;
        }

        var climate = Climate.Sample(day, hour);
        _temperature = climate.TemperatureC;
        _climateName = climate.Name;

        hours = Math.Max(0f, hours);
        while (hours > 0f)
        {
            var step = Math.Min(hours, MaxStepHours);
            hours -= step;
            AdvanceHours(step, climate);
        }

        var f = Compose();
        _wind.Update(dt, BlendedGustiness());
        _lightning.Update(dt, BlendedStrikes(), events);
        Frame = f with
        {
            Flash = _lightning.Flash
        };
        var (wx, wy) = _wind.Vector(BlendedWind());
        Frame = Frame with { WindX = wx, WindY = wy, Gust = _wind.Gust };
    }

    /// <summary>Change the weather now. <paramref name="instant"/> skips the blend and soaks or snows the ground.</summary>
    public void Force(WeatherKind kind, bool instant, bool lockSpell = true)
    {
        _from = instant ? _catalog[kind] : BlendedProfile();
        _fromKind = instant ? kind : Current;
        _to = kind;
        _queued = null;
        _blend = instant ? 1f : 0f;
        _spellLeft = SpellLength(kind);
        Locked = lockSpell;
        if (instant)
        {
            var p = _catalog[kind];
            if (p.Rain > 0f)
            {
                _ground.Wetness = 1f;
                _ground.Puddles = Math.Max(_ground.Puddles, Math.Clamp((p.Rain - 0.2f) * 1.1f, 0.2f, 0.9f));
            }

            if (p.Snow > 0f)
                _ground.SnowCover = Math.Max(_ground.SnowCover, 0.85f);
        }

        Frame = Compose() with { Flash = _lightning.Flash };
    }

    public void Unlock()
    {
        Locked = false;
        _spellLeft = Math.Min(_spellLeft, 0.5f);
    }

    /// <summary>Set the ground directly (console, harness).</summary>
    public void SetGround(float wetness, float puddles, float snowCover)
    {
        _ground.Wetness = Math.Clamp(wetness, 0f, 1f);
        _ground.Puddles = Math.Clamp(puddles, 0f, 1f);
        _ground.SnowCover = Math.Clamp(snowCover, 0f, 1f);
        Frame = Compose() with { Flash = _lightning.Flash };
    }

    /// <summary>Strike now at <paramref name="distance"/> (0 overhead .. 1 far).</summary>
    public void Strike(float distance, List<WeatherEvent> events)
    {
        _lightning.Strike(distance, events);
        Frame = Frame with { Flash = _lightning.Flash };
    }

    public WeatherSnapshot Snapshot()
    {
        var f = Frame;
        return new WeatherSnapshot(
            f.Kind, f.Target, f.Blend, f.Cloud, f.Rain, f.Snow, f.Fog, f.WindX, f.WindY, f.Gust,
            f.Wetness, f.Puddles, f.SnowCover, f.TemperatureC,
            _lightning.Serial, _lightning.LastDistance, _lightning.LastSeed);
    }

    /// <summary>Guest: take the host's latest state. Values ease toward it in <see cref="Update"/>.</summary>
    public void ApplySnapshot(WeatherSnapshot s) => _remote = s;

    public string Describe()
    {
        var f = Frame;
        var lockText = Locked ? " (locked)" : "";
        var blend = _blend < 1f ? $" -> {WeatherKinds.Label(_to)} {_blend:P0}" : "";
        return $"{WeatherKinds.Label(Current)}{blend}{lockText} {_spellLeft:0.0}h left, {f.TemperatureC:0}C {_climateName} " +
               $"cloud {f.Cloud:0.00} rain {f.Rain:0.00} snow {f.Snow:0.00} fog {f.Fog:0.00} wind {f.WindSpeed:0.00} " +
               $"wet {f.Wetness:0.00} puddles {f.Puddles:0.00} cover {f.SnowCover:0.00}";
    }

    /// <summary>Pick the next spell from the odds, after temperature turns rain to snow and back. Pure.</summary>
    public static WeatherKind PickNext(WeatherKind current, in ClimateSample climate, float roll)
    {
        var odds = climate.Odds;
        Span<float> w = stackalloc float[WeatherKinds.All.Count];
        var total = 0f;
        foreach (var k in WeatherKinds.All)
        {
            var weight = odds.Weight(k);
            // Lean toward change without forbidding a long spell.
            if (k == current)
                weight *= 0.5f;
            w[(int)k] = weight;
            total += weight;
        }

        var pick = current;
        if (total > 0f)
        {
            var x = Math.Clamp(roll, 0f, 0.99999f) * total;
            foreach (var k in WeatherKinds.All)
            {
                x -= w[(int)k];
                if (x < 0f)
                {
                    pick = k;
                    break;
                }
            }
        }

        return ForTemperature(pick, climate.TemperatureC);
    }

    /// <summary>Cold turns rain to snow, warmth turns snow to rain, and thunder needs a warm day.</summary>
    public static WeatherKind ForTemperature(WeatherKind kind, float temperatureC)
    {
        if (kind == WeatherKind.Thunderstorm && temperatureC < 8f)
            kind = WeatherKind.HeavyRain;
        if (kind is WeatherKind.LightRain or WeatherKind.HeavyRain && temperatureC <= 1f)
            return WeatherKind.Snow;
        if (kind == WeatherKind.Snow && temperatureC > 3f)
            return WeatherKind.LightRain;
        return kind;
    }

    /// <summary>Weather builds: clear or foggy skies cloud over before anything falls out of them.</summary>
    public static bool NeedsBuildUp(WeatherKind from, WeatherKind to) =>
        from is WeatherKind.Clear or WeatherKind.Fog && WeatherKinds.IsPrecipitation(to);

    /// <summary>Clouds lead on the way in and lag on the way out. Pure.</summary>
    public static float LeadEase(float t) => Smooth(t / 0.6f);

    /// <summary>Precipitation lags on the way in and leads on the way out. Pure.</summary>
    public static float LagEase(float t) => Smooth((t - 0.4f) / 0.6f);

    private void AdvanceHours(float hours, in ClimateSample climate)
    {
        if (_blend < 1f)
        {
            _blend = Math.Min(1f, _blend + hours / _catalog[_to].TransitionHours);
            if (_blend >= 1f)
            {
                _from = _catalog[_to];
                _fromKind = _to;
            }
        }

        _spellLeft -= hours;
        if (_spellLeft <= 0f)
        {
            if (Locked)
                _spellLeft = SpellLength(_to);
            else if (_blend >= 1f)
                BeginNext(climate);
        }

        var f = Compose();
        _ground.Advance(hours, f.Rain, f.Snow, f.Cloud, BlendedWind(), climate.TemperatureC);
    }

    private void BeginNext(in ClimateSample climate)
    {
        WeatherKind next;
        if (_queued is { } q)
        {
            next = ForTemperature(q, climate.TemperatureC);
            _queued = null;
        }
        else
            next = PickNext(_to, climate, _rng.NextFloat());

        if (NeedsBuildUp(_to, next))
        {
            _queued = next;
            next = WeatherKind.Overcast;
        }

        _from = _catalog[_to];
        _fromKind = _to;
        _to = next;
        _blend = next == _fromKind ? 1f : 0f;
        _spellLeft = _queued is not null ? _rng.Range(0.4f, 1f) : SpellLength(next);
        // A new front can bring the wind round.
        _wind.Prevailing = _rng.NextFloat() < 0.7f ? _rng.Range(-0.4f, 0.5f) : MathF.PI + _rng.Range(-0.4f, 0.4f);
    }

    private float SpellLength(WeatherKind kind)
    {
        var p = _catalog[kind];
        return _rng.Range(p.MinHours, p.MaxHours);
    }

    private WeatherFrame Compose()
    {
        var a = _from;
        var b = _catalog[_to];
        var t = _blend;
        return new WeatherFrame(
            Current,
            _to,
            t,
            Cloud: Mix(a.Cloud, b.Cloud, t, leadsIn: true),
            Rain: Mix(a.Rain, b.Rain, t, leadsIn: false),
            Snow: Mix(a.Snow, b.Snow, t, leadsIn: false),
            Fog: Lerp(a.Fog, b.Fog, Smooth(t)),
            WindX: Frame.WindX,
            WindY: Frame.WindY,
            Gust: Frame.Gust,
            Flash: 0f,
            Wetness: _ground.Wetness,
            Puddles: _ground.Puddles,
            SnowCover: _ground.SnowCover,
            TemperatureC: _temperature);
    }

    private WeatherProfile BlendedProfile()
    {
        var f = Compose();
        return _catalog[_to] with
        {
            Kind = Current,
            Cloud = f.Cloud,
            Rain = f.Rain,
            Snow = f.Snow,
            Fog = f.Fog,
            Wind = BlendedWind(),
            Gustiness = BlendedGustiness(),
            StrikesPerMinute = BlendedStrikes()
        };
    }

    private float BlendedWind() => Lerp(_from.Wind, _catalog[_to].Wind, Smooth(_blend));
    private float BlendedGustiness() => Lerp(_from.Gustiness, _catalog[_to].Gustiness, Smooth(_blend));
    private float BlendedStrikes() => Mix(_from.StrikesPerMinute, _catalog[_to].StrikesPerMinute, _blend, leadsIn: false);

    /// <summary>Clouds (<paramref name="leadsIn"/>) arrive early and leave late; rain does the opposite.</summary>
    private static float Mix(float from, float to, float t, bool leadsIn)
    {
        var rising = to >= from;
        var e = rising == leadsIn ? LeadEase(t) : LagEase(t);
        return Lerp(from, to, e);
    }

    private void UpdateRemote(float dt, List<WeatherEvent> events)
    {
        if (_remote is not { } s)
        {
            Frame = Frame with { Flash = _lightning.Flash };
            return;
        }

        if (!_remoteSynced)
        {
            // Adopt the host's strike count on join so an old strike does not flash now.
            _remoteSynced = true;
            _remoteFrame = s.ToFrame();
            _lightning.ApplyRemote(s.StrikeSerial, s.StrikeDistance, s.StrikeSeed, new List<WeatherEvent>());
            _lightning.Update(10f, 0f, new List<WeatherEvent>());
        }
        else
            _lightning.ApplyRemote(s.StrikeSerial, s.StrikeDistance, s.StrikeSeed, events);

        _lightning.Update(dt, 0f, events);
        var target = s.ToFrame();
        var k = 1f - MathF.Exp(-Math.Max(0f, dt) * 2.5f);
        var c = _remoteFrame;
        _remoteFrame = target with
        {
            Cloud = Lerp(c.Cloud, target.Cloud, k),
            Rain = Lerp(c.Rain, target.Rain, k),
            Snow = Lerp(c.Snow, target.Snow, k),
            Fog = Lerp(c.Fog, target.Fog, k),
            WindX = Lerp(c.WindX, target.WindX, k),
            WindY = Lerp(c.WindY, target.WindY, k),
            Gust = Lerp(c.Gust, target.Gust, k),
            Wetness = Lerp(c.Wetness, target.Wetness, k),
            Puddles = Lerp(c.Puddles, target.Puddles, k),
            SnowCover = Lerp(c.SnowCover, target.SnowCover, k)
        };
        _fromKind = s.Kind;
        _to = s.Target;
        _blend = s.Blend;
        _temperature = s.TemperatureC;
        Frame = _remoteFrame with { Flash = _lightning.Flash };
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }
}
