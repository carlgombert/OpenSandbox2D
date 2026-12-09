using FreeTown.Rendering;

namespace FreeTown.Core;

/// <summary>Game-day clock in hours [0, 24). Advances with scaled delta; console/harness can override.</summary>
public sealed class WorldClock
{
    private float _hour = 12f;
    private float? _hourOverride;
    private float? _daylightOverride;
    private float _hoursPerRealSecond = 0.02f;

    public float Hour => _hourOverride ?? _hour;
    public bool HourOverrideActive => _hourOverride is not null;
    public float? DaylightOverride => _daylightOverride;

    public void Configure(float hoursPerRealSecond) =>
        _hoursPerRealSecond = Math.Max(0f, hoursPerRealSecond);

    public void Update(float deltaSeconds)
    {
        if (_hourOverride is not null)
            return;

        _hour = TimeOfDayLighting.NormalizeHour(_hour + deltaSeconds * _hoursPerRealSecond);
    }

    public void SetHour(float hour)
    {
        _hour = TimeOfDayLighting.NormalizeHour(hour);
        _hourOverride = _hour;
    }

    /// <summary>Jump the running clock forward (sleep). A pinned debug hour stays pinned, at the new value.</summary>
    public void AdvanceTo(float hour)
    {
        _hour = TimeOfDayLighting.NormalizeHour(hour);
        if (_hourOverride is not null)
            _hourOverride = _hour;
    }

    public void ClearHourOverride() => _hourOverride = null;

    public void SetDaylightOverride(float? value) =>
        _daylightOverride = value is null ? null : Math.Clamp(value.Value, 0f, 1f);

    public void ClearDaylightOverride() => _daylightOverride = null;
}
