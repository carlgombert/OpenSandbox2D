using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Core;

/// <summary>Game-day clock in hours [0, 24) plus a day counter from 1. Advances with scaled delta; console/harness can override.</summary>
public sealed class WorldClock
{
    private float _hour = 12f;
    private int _day = 1;
    private float? _hourOverride;
    private float? _daylightOverride;
    private float _hoursPerRealSecond = 0.02f;

    public float Hour => _hourOverride ?? _hour;

    /// <summary>Day number, starting at 1. Rolls over at midnight and when a sleep wakes on the next day.</summary>
    public int Day => _day;
    public bool HourOverrideActive => _hourOverride is not null;
    public float? DaylightOverride => _daylightOverride;

    public void Configure(float hoursPerRealSecond) =>
        _hoursPerRealSecond = Math.Max(0f, hoursPerRealSecond);

    public void Update(float deltaSeconds)
    {
        if (_hourOverride is not null)
            return;

        var next = _hour + deltaSeconds * _hoursPerRealSecond;
        if (next >= 24f)
            _day++;
        _hour = TimeOfDayLighting.NormalizeHour(next);
    }

    public void SetHour(float hour)
    {
        _hour = TimeOfDayLighting.NormalizeHour(hour);
        _hourOverride = _hour;
    }

    /// <summary>Jump the running clock forward (sleep). A pinned debug hour stays pinned, at the new value.</summary>
    public void AdvanceTo(float hour)
    {
        var next = TimeOfDayLighting.NormalizeHour(hour);
        if (next <= _hour)
            _day++;
        _hour = next;
        if (_hourOverride is not null)
            _hourOverride = _hour;
    }

    public void ClearHourOverride() => _hourOverride = null;

    /// <summary>Set day and hour from a save or a new game; clears a pinned debug hour.</summary>
    public void Restore(int day, float hour)
    {
        _day = Math.Max(1, day);
        _hour = TimeOfDayLighting.NormalizeHour(hour);
        _hourOverride = null;
    }

    public void SetDaylightOverride(float? value) =>
        _daylightOverride = value is null ? null : Math.Clamp(value.Value, 0f, 1f);

    public void ClearDaylightOverride() => _daylightOverride = null;
}
