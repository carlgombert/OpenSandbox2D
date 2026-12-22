using System.Text.Json;

namespace OpenSandbox2D.Weather;

/// <summary>
/// Steady-state look and feel of one <see cref="WeatherKind"/> (content/data/weather.json). Values are 0..1 unless
/// noted. Pure data.
/// </summary>
public sealed record WeatherProfile
{
    public WeatherKind Kind { get; init; }
    /// <summary>Sky cover: dims and cools the light, fades sun shadows, drives cloud shadows.</summary>
    public float Cloud { get; init; }
    public float Rain { get; init; }
    public float Snow { get; init; }
    public float Fog { get; init; }
    /// <summary>Base wind speed 0..1 (1 = a strong blow).</summary>
    public float Wind { get; init; } = 0.15f;
    /// <summary>How often and how hard gusts come, 0..1.</summary>
    public float Gustiness { get; init; } = 0.2f;
    /// <summary>Lightning strikes per real minute at full strength.</summary>
    public float StrikesPerMinute { get; init; }
    /// <summary>Spell length in game hours.</summary>
    public float MinHours { get; init; } = 2f;
    public float MaxHours { get; init; } = 5f;
    /// <summary>Game hours to blend into this kind.</summary>
    public float TransitionHours { get; init; } = 0.5f;
}

/// <summary>Profiles for every kind, with code defaults for anything weather.json leaves out.</summary>
public sealed class WeatherCatalog
{
    private readonly WeatherProfile[] _byKind;

    public WeatherCatalog(IEnumerable<WeatherProfile> profiles)
    {
        _byKind = Defaults().ToArray();
        foreach (var p in profiles)
            _byKind[(int)p.Kind] = p;
    }

    public WeatherProfile this[WeatherKind kind] => _byKind[(int)kind];

    public static WeatherCatalog Default { get; } = new(Array.Empty<WeatherProfile>());

    public static IReadOnlyList<WeatherProfile> Defaults() =>
    [
        new() { Kind = WeatherKind.Clear, Cloud = 0.08f, Wind = 0.14f, Gustiness = 0.2f, MinHours = 3f, MaxHours = 8f, TransitionHours = 0.6f },
        new() { Kind = WeatherKind.Overcast, Cloud = 0.72f, Wind = 0.28f, Gustiness = 0.3f, MinHours = 1.5f, MaxHours = 4.5f, TransitionHours = 0.5f },
        new() { Kind = WeatherKind.LightRain, Cloud = 0.82f, Rain = 0.38f, Wind = 0.3f, Gustiness = 0.3f, MinHours = 1f, MaxHours = 3f, TransitionHours = 0.45f },
        new() { Kind = WeatherKind.HeavyRain, Cloud = 0.94f, Rain = 0.85f, Wind = 0.52f, Gustiness = 0.5f, MinHours = 0.6f, MaxHours = 2f, TransitionHours = 0.4f },
        new() { Kind = WeatherKind.Thunderstorm, Cloud = 1f, Rain = 1f, Wind = 0.72f, Gustiness = 0.8f, StrikesPerMinute = 5f, MinHours = 0.5f, MaxHours = 1.5f, TransitionHours = 0.4f },
        new() { Kind = WeatherKind.Fog, Cloud = 0.5f, Fog = 1f, Wind = 0.04f, Gustiness = 0.05f, MinHours = 1f, MaxHours = 3f, TransitionHours = 0.6f },
        new() { Kind = WeatherKind.Snow, Cloud = 0.86f, Snow = 0.75f, Wind = 0.3f, Gustiness = 0.35f, MinHours = 2f, MaxHours = 5f, TransitionHours = 0.6f }
    ];

    public static WeatherCatalog LoadFromFile(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path)) : Default;

    public static WeatherCatalog Parse(string json)
    {
        var dtos = JsonSerializer.Deserialize<List<ProfileDto>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? new List<ProfileDto>();

        var list = new List<WeatherProfile>();
        var defaults = Defaults();
        foreach (var d in dtos)
        {
            if (!WeatherKinds.TryParse(d.Kind, out var kind))
                throw new InvalidDataException($"weather.json: unknown kind '{d.Kind}'.");
            var b = defaults[(int)kind];
            var min = d.MinHours ?? b.MinHours;
            list.Add(new WeatherProfile
            {
                Kind = kind,
                Cloud = Clamp01(d.Cloud ?? b.Cloud),
                Rain = Clamp01(d.Rain ?? b.Rain),
                Snow = Clamp01(d.Snow ?? b.Snow),
                Fog = Clamp01(d.Fog ?? b.Fog),
                Wind = Clamp01(d.Wind ?? b.Wind),
                Gustiness = Clamp01(d.Gustiness ?? b.Gustiness),
                StrikesPerMinute = Math.Max(0f, d.StrikesPerMinute ?? b.StrikesPerMinute),
                MinHours = Math.Max(0.1f, min),
                MaxHours = Math.Max(Math.Max(0.1f, min), d.MaxHours ?? b.MaxHours),
                TransitionHours = Math.Max(0.02f, d.TransitionHours ?? b.TransitionHours)
            });
        }

        return new WeatherCatalog(list);
    }

    private static float Clamp01(float v) => Math.Clamp(v, 0f, 1f);

    private sealed class ProfileDto
    {
        public string? Kind { get; set; }
        public float? Cloud { get; set; }
        public float? Rain { get; set; }
        public float? Snow { get; set; }
        public float? Fog { get; set; }
        public float? Wind { get; set; }
        public float? Gustiness { get; set; }
        public float? StrikesPerMinute { get; set; }
        public float? MinHours { get; set; }
        public float? MaxHours { get; set; }
        public float? TransitionHours { get; set; }
    }
}
