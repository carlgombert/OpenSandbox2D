using System.Text.Json;

namespace OpenSandbox2D.Rendering;

public readonly record struct GradeParams(float Temperature, float Saturation, float Contrast)
{
    public static GradeParams Neutral => new(0f, 1f, 1f);
}

public readonly record struct LightingSample(
    float AmbientR,
    float AmbientG,
    float AmbientB,
    float Intensity,
    float Daylight,
    GradeParams Grade);

public sealed class LightingKeyframe
{
    public float Hour { get; init; }
    public float AmbientR { get; init; }
    public float AmbientG { get; init; }
    public float AmbientB { get; init; }
    public float Intensity { get; init; }
    public float Daylight { get; init; }
    public GradeParams Grade { get; init; }
}

/// <summary>Interpolates lighting keyframes by hour with midnight wrap. Pure C#.</summary>
public sealed class TimeOfDayLighting
{
    private readonly LightingKeyframe[] _keys;
    public LightingSample Indoor { get; }

    public TimeOfDayLighting(IReadOnlyList<LightingKeyframe> keyframes, LightingSample indoor)
    {
        if (keyframes is null || keyframes.Count < 2)
            throw new ArgumentException("At least two lighting keyframes required.");

        _keys = keyframes.OrderBy(k => k.Hour).ToArray();
        Indoor = indoor;
    }

    public LightingSample Evaluate(float hour)
    {
        hour = NormalizeHour(hour);
        var (a, b, t) = FindSegment(hour);
        return Lerp(a, b, t);
    }

    public static float NormalizeHour(float hour)
    {
        hour %= 24f;
        if (hour < 0f)
            hour += 24f;
        return hour;
    }

    private (LightingKeyframe a, LightingKeyframe b, float t) FindSegment(float hour)
    {
        // Keys may include 24 as alias of 0 for wrap convenience.
        for (var i = 0; i < _keys.Length - 1; i++)
        {
            var a = _keys[i];
            var b = _keys[i + 1];
            if (hour >= a.Hour && hour <= b.Hour)
            {
                var span = b.Hour - a.Hour;
                var t = span <= 0.0001f ? 0f : (hour - a.Hour) / span;
                return (a, b, t);
            }
        }

        // Wrap: last → first (+24).
        var last = _keys[^1];
        var first = _keys[0];
        var lastHour = last.Hour >= 24f ? 24f : last.Hour;
        var firstHour = first.Hour + 24f;
        if (hour >= lastHour || hour <= first.Hour)
        {
            var h = hour < first.Hour ? hour + 24f : hour;
            var span = firstHour - lastHour;
            var t = span <= 0.0001f ? 0f : (h - lastHour) / span;
            return (last, first, Math.Clamp(t, 0f, 1f));
        }

        return (_keys[0], _keys[0], 0f);
    }

    private static LightingSample Lerp(LightingKeyframe a, LightingKeyframe b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new LightingSample(
            Lerp(a.AmbientR, b.AmbientR, t),
            Lerp(a.AmbientG, b.AmbientG, t),
            Lerp(a.AmbientB, b.AmbientB, t),
            Lerp(a.Intensity, b.Intensity, t),
            Lerp(a.Daylight, b.Daylight, t),
            new GradeParams(
                Lerp(a.Grade.Temperature, b.Grade.Temperature, t),
                Lerp(a.Grade.Saturation, b.Grade.Saturation, t),
                Lerp(a.Grade.Contrast, b.Grade.Contrast, t)));
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    public static TimeOfDayLighting LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return CreateDefault();

        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<LightingFileDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidDataException("lighting.json deserialized to null.");

        if (dto.Keyframes is null || dto.Keyframes.Count < 2)
            throw new InvalidDataException("lighting.json needs at least two keyframes.");

        var keys = dto.Keyframes.Select(ParseKey).ToList();
        var indoor = dto.Indoor is null
            ? DefaultIndoor()
            : ParseSample(dto.Indoor);
        return new TimeOfDayLighting(keys, indoor);
    }

    public static TimeOfDayLighting CreateDefault()
    {
        var keys = new[]
        {
            new LightingKeyframe
            {
                Hour = 0, AmbientR = 0.22f, AmbientG = 0.28f, AmbientB = 0.55f,
                Intensity = 0.55f, Daylight = 0.15f, Grade = GradeParams.Neutral with { Temperature = -0.15f, Saturation = 0.85f }
            },
            new LightingKeyframe
            {
                Hour = 12, AmbientR = 1f, AmbientG = 1f, AmbientB = 0.98f,
                Intensity = 1f, Daylight = 1f, Grade = GradeParams.Neutral
            },
            new LightingKeyframe
            {
                Hour = 19, AmbientR = 1f, AmbientG = 0.55f, AmbientB = 0.42f,
                Intensity = 0.75f, Daylight = 0.4f, Grade = GradeParams.Neutral with { Temperature = 0.25f }
            },
            new LightingKeyframe
            {
                Hour = 24, AmbientR = 0.22f, AmbientG = 0.28f, AmbientB = 0.55f,
                Intensity = 0.55f, Daylight = 0.15f, Grade = GradeParams.Neutral with { Temperature = -0.15f, Saturation = 0.85f }
            }
        };
        return new TimeOfDayLighting(keys, DefaultIndoor());
    }

    private static LightingSample DefaultIndoor() => new(
        1f,
        0.88f,
        0.72f,
        0.92f,
        0.35f,
        GradeParams.Neutral with { Temperature = 0.08f, Saturation = 0.95f });

    private static LightingKeyframe ParseKey(KeyframeDto dto)
    {
        var (r, g, b) = ReadRgb(dto.AmbientColor, 1f, 1f, 1f);
        return new LightingKeyframe
        {
            Hour = dto.Hour,
            AmbientR = r,
            AmbientG = g,
            AmbientB = b,
            Intensity = dto.Intensity ?? 1f,
            Daylight = dto.Daylight ?? 1f,
            Grade = ParseGrade(dto.Grade)
        };
    }

    private static LightingSample ParseSample(IndoorDto dto)
    {
        var (r, g, b) = ReadRgb(dto.AmbientColor, 1f, 0.88f, 0.72f);
        return new LightingSample(
            r,
            g,
            b,
            dto.Intensity ?? 0.92f,
            dto.Daylight ?? 0.35f,
            ParseGrade(dto.Grade));
    }

    private static GradeParams ParseGrade(GradeDto? dto)
    {
        if (dto is null)
            return GradeParams.Neutral;
        return new GradeParams(
            dto.Temperature ?? 0f,
            dto.Saturation ?? 1f,
            dto.Contrast ?? 1f);
    }

    private static (float r, float g, float b) ReadRgb(float[]? rgb, float dr, float dg, float db)
    {
        if (rgb is { Length: >= 3 })
            return (rgb[0], rgb[1], rgb[2]);
        return (dr, dg, db);
    }

    private sealed class LightingFileDto
    {
        public List<KeyframeDto>? Keyframes { get; set; }
        public IndoorDto? Indoor { get; set; }
        public float? HoursPerRealSecond { get; set; }
    }

    private sealed class KeyframeDto
    {
        public float Hour { get; set; }
        public float[]? AmbientColor { get; set; }
        public float? Intensity { get; set; }
        public float? Daylight { get; set; }
        public GradeDto? Grade { get; set; }
    }

    private sealed class IndoorDto
    {
        public float[]? AmbientColor { get; set; }
        public float? Intensity { get; set; }
        public float? Daylight { get; set; }
        public GradeDto? Grade { get; set; }
    }

    private sealed class GradeDto
    {
        public float? Temperature { get; set; }
        public float? Saturation { get; set; }
        public float? Contrast { get; set; }
    }
}
