namespace OpenSandbox2D.Core;

/// <summary>A player slept: the host advances the world clock to <paramref name="WakeHour"/>.</summary>
public readonly record struct SleepRequest(int PlayerId, float WakeHour);
