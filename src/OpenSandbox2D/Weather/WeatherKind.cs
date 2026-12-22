namespace OpenSandbox2D.Weather;

/// <summary>Discrete weather spells. Continuous values come from blending two kinds' profiles.</summary>
public enum WeatherKind : byte
{
    Clear,
    Overcast,
    LightRain,
    HeavyRain,
    Thunderstorm,
    Fog,
    Snow
}

public static class WeatherKinds
{
    public static readonly IReadOnlyList<WeatherKind> All = Enum.GetValues<WeatherKind>();

    public static bool IsPrecipitation(WeatherKind k) =>
        k is WeatherKind.LightRain or WeatherKind.HeavyRain or WeatherKind.Thunderstorm or WeatherKind.Snow;

    /// <summary>Console / harness names: clear, overcast, rain, heavy, storm, fog, snow (and the enum names).</summary>
    public static bool TryParse(string? text, out WeatherKind kind)
    {
        switch ((text ?? "").Trim().ToLowerInvariant())
        {
            case "clear": case "sun": case "sunny": kind = WeatherKind.Clear; return true;
            case "overcast": case "cloudy": case "clouds": kind = WeatherKind.Overcast; return true;
            case "rain": case "light": case "lightrain": case "drizzle": kind = WeatherKind.LightRain; return true;
            case "heavy": case "heavyrain": case "downpour": kind = WeatherKind.HeavyRain; return true;
            case "storm": case "thunder": case "thunderstorm": kind = WeatherKind.Thunderstorm; return true;
            case "fog": case "mist": kind = WeatherKind.Fog; return true;
            case "snow": kind = WeatherKind.Snow; return true;
            default: kind = WeatherKind.Clear; return false;
        }
    }

    public static string Label(WeatherKind k) => k switch
    {
        WeatherKind.Clear => "clear",
        WeatherKind.Overcast => "overcast",
        WeatherKind.LightRain => "rain",
        WeatherKind.HeavyRain => "heavy rain",
        WeatherKind.Thunderstorm => "thunderstorm",
        WeatherKind.Fog => "fog",
        WeatherKind.Snow => "snow",
        _ => k.ToString()
    };
}
