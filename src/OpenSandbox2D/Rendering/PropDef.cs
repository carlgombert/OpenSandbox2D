using System.Text.Json;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Freestanding prop art with feet anchor for placement and Y-sort.
/// Optional shadow, attached lights (offsets from anchor), and emissive flag.
/// </summary>
public sealed class PropDef
{
    public string Id { get; }
    public int Width { get; }
    public int Height { get; }
    public int AnchorX { get; }
    public int AnchorY { get; }
    public Microsoft.Xna.Framework.Color[] Pixels { get; }
    public PropShadowSettings Shadow { get; }
    public IReadOnlyList<PropLightDef> Lights { get; }
    public bool Emissive { get; }
    public float EmissiveHourStart { get; }
    public float EmissiveHourEnd { get; }
    /// <summary>Authored solid box in sprite pixels; null means use <see cref="EffectiveHitbox"/> default.</summary>
    public PropHitbox? Hitbox { get; }
    /// <summary>
    /// Building art: the hitbox is the footprint; structure tiles under it are not drawn
    /// as tiles, and the ground shadow is swept with <see cref="CastHeight"/>.
    /// </summary>
    public bool Building { get; }
    /// <summary>Wall height in pixels used for the sun shadow sweep (buildings).</summary>
    public int CastHeight { get; }
    /// <summary>Fade when an actor stands behind it (tall trees, buildings).</summary>
    public bool FadeBehind { get; }

    public PropDef(
        string id,
        int width,
        int height,
        int anchorX,
        int anchorY,
        Microsoft.Xna.Framework.Color[] pixels,
        PropShadowSettings? shadow = null,
        IReadOnlyList<PropLightDef>? lights = null,
        bool emissive = false,
        float emissiveHourStart = 0f,
        float emissiveHourEnd = 24f,
        PropHitbox? hitbox = null,
        bool building = false,
        int castHeight = 0,
        bool fadeBehind = false)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Prop id required.", nameof(id));
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException("Prop size must be > 0.");
        if (pixels.Length != width * height)
            throw new ArgumentException($"Expected {width * height} pixels, got {pixels.Length}.");

        Id = id;
        Width = width;
        Height = height;
        AnchorX = anchorX;
        AnchorY = anchorY;
        Pixels = pixels;
        Shadow = shadow ?? PropShadowSettings.DefaultFor(id, height);
        Lights = lights ?? Array.Empty<PropLightDef>();
        Emissive = emissive;
        EmissiveHourStart = emissiveHourStart;
        EmissiveHourEnd = emissiveHourEnd;
        Hitbox = hitbox;
        Building = building;
        CastHeight = castHeight;
        FadeBehind = fadeBehind || building;
    }

    public PropHitbox EffectiveHitbox =>
        Hitbox ?? PropHitbox.DefaultFor(Width, Height, AnchorX, AnchorY);

    public bool IsEmissiveAt(float hour) =>
        Emissive && IsInHourWindow(hour, EmissiveHourStart, EmissiveHourEnd);

    public static bool IsInHourWindow(float hour, float start, float end)
    {
        hour = TimeOfDayLighting.NormalizeHour(hour);
        start = TimeOfDayLighting.NormalizeHour(start);
        end = TimeOfDayLighting.NormalizeHour(end);
        if (Math.Abs(start - end) < 0.0001f)
            return true;
        if (start < end)
            return hour >= start && hour < end;
        return hour >= start || hour < end;
    }

    public static PropDef LoadFromFile(string path)
    {
        var json = File.ReadAllText(path);
        return Parse(json, Path.GetFileName(path));
    }

    public static PropDef Parse(string json, string? sourceName = null)
    {
        var label = sourceName ?? "prop";
        var dto = JsonSerializer.Deserialize<PropDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException($"{label}: deserialized to null.");

        var sprite = SpriteDef.Parse(json, label);
        var anchorX = dto.AnchorX ?? sprite.Width / 2;
        var anchorY = dto.AnchorY ?? sprite.Height;
        var shadow = ParseShadow(dto.Shadow, sprite.Id, sprite.Height);
        var lights = ParseLights(dto.Lights);
        var emissive = dto.Emissive ?? false;
        float e0 = 0f, e1 = 24f;
        if (dto.EmissiveHours is { Length: >= 2 })
        {
            e0 = dto.EmissiveHours[0];
            e1 = dto.EmissiveHours[1];
        }

        PropHitbox? hitbox = null;
        if (dto.Hitbox is not null)
        {
            if (dto.Hitbox.W <= 0 || dto.Hitbox.H <= 0)
                throw new InvalidDataException($"{label}: hitbox w/h must be > 0.");
            hitbox = new PropHitbox(dto.Hitbox.X, dto.Hitbox.Y, dto.Hitbox.W, dto.Hitbox.H);
        }

        return new PropDef(
            sprite.Id,
            sprite.Width,
            sprite.Height,
            anchorX,
            anchorY,
            sprite.Pixels,
            shadow,
            lights,
            emissive,
            e0,
            e1,
            hitbox,
            dto.Building ?? false,
            dto.CastHeight ?? 0,
            dto.FadeBehind ?? false);
    }

    private static PropShadowSettings ParseShadow(ShadowDto? dto, string id, int height)
    {
        if (dto is null)
            return PropShadowSettings.DefaultFor(id, height);

        PropShadowMode mode;
        if (!string.IsNullOrWhiteSpace(dto.Mode))
        {
            mode = dto.Mode.Trim().ToLowerInvariant() switch
            {
                "silhouette" => PropShadowMode.Silhouette,
                "blob" => PropShadowMode.Blob,
                "none" => PropShadowMode.None,
                _ => throw new InvalidDataException($"Unknown shadow mode '{dto.Mode}'.")
            };
        }
        else
        {
            mode = PropShadowSettings.DefaultFor(id, height).Mode;
        }

        float ox = 0, oy = 0;
        if (dto.Offset is { Length: >= 2 })
        {
            ox = dto.Offset[0];
            oy = dto.Offset[1];
        }

        var scale = dto.Scale is > 0 ? dto.Scale.Value : 1f;
        return new PropShadowSettings(mode, ox, oy, scale);
    }

    private static List<PropLightDef> ParseLights(List<PropLightDto>? list)
    {
        var result = new List<PropLightDef>();
        if (list is null)
            return result;

        foreach (var l in list)
        {
            float ox = 0, oy = 0;
            if (l.Offset is { Length: >= 2 })
            {
                ox = l.Offset[0];
                oy = l.Offset[1];
            }

            float cr = 1f, cg = 0.85f, cb = 0.55f;
            if (l.Color is { Length: >= 3 })
            {
                cr = l.Color[0];
                cg = l.Color[1];
                cb = l.Color[2];
            }

            LightFlicker? flicker = null;
            if (l.Flicker is not null)
                flicker = new LightFlicker { Amp = l.Flicker.Amp, Speed = l.Flicker.Speed };

            result.Add(new PropLightDef(
                ox,
                oy,
                l.Radius <= 0 ? 48f : l.Radius,
                cr,
                cg,
                cb,
                l.Intensity <= 0 ? 1f : l.Intensity,
                flicker,
                l.NightOnly));
        }

        return result;
    }

    private sealed class PropDto
    {
        public int? AnchorX { get; set; }
        public int? AnchorY { get; set; }
        public ShadowDto? Shadow { get; set; }
        public List<PropLightDto>? Lights { get; set; }
        public bool? Emissive { get; set; }
        public float[]? EmissiveHours { get; set; }
        public HitboxDto? Hitbox { get; set; }
        public bool? Building { get; set; }
        public int? CastHeight { get; set; }
        public bool? FadeBehind { get; set; }
    }

    private sealed class HitboxDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
    }

    private sealed class ShadowDto
    {
        public string? Mode { get; set; }
        public float[]? Offset { get; set; }
        public float? Scale { get; set; }
    }

    private sealed class PropLightDto
    {
        public float[]? Offset { get; set; }
        public float Radius { get; set; }
        public float[]? Color { get; set; }
        public float Intensity { get; set; }
        public FlickerDto? Flicker { get; set; }
        public bool NightOnly { get; set; }
    }

    private sealed class FlickerDto
    {
        public float Amp { get; set; }
        public float Speed { get; set; }
    }
}

public sealed class PropLightDef
{
    public float OffsetX { get; }
    public float OffsetY { get; }
    public float Radius { get; }
    public float ColorR { get; }
    public float ColorG { get; }
    public float ColorB { get; }
    public float Intensity { get; }
    public LightFlicker? Flicker { get; }
    public bool NightOnly { get; }

    public PropLightDef(
        float offsetX,
        float offsetY,
        float radius,
        float colorR,
        float colorG,
        float colorB,
        float intensity,
        LightFlicker? flicker,
        bool nightOnly)
    {
        OffsetX = offsetX;
        OffsetY = offsetY;
        Radius = radius;
        ColorR = colorR;
        ColorG = colorG;
        ColorB = colorB;
        Intensity = intensity;
        Flicker = flicker;
        NightOnly = nightOnly;
    }
}
