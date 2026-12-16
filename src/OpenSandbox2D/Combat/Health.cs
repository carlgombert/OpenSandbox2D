namespace OpenSandbox2D.Combat;

public sealed class Health
{
    public int Max { get; private set; }
    public int Current { get; private set; }
    public bool IsDead => Current <= 0;

    /// <summary>
    /// Raised when a dead entity comes back (<see cref="ReviveFull"/> from death, or any <see cref="SetMaxAndRevive"/>):
    /// body damage resets and the body gets up. Healing a living entity to full does not raise it.
    /// </summary>
    public event Action? Revived;

    public Health(int max)
    {
        if (max <= 0)
            throw new ArgumentOutOfRangeException(nameof(max));
        Max = max;
        Current = max;
    }

    public void Damage(int amount, int minHealth = 0)
    {
        if (amount <= 0 || IsDead)
            return;
        var floor = Math.Clamp(minHealth, 0, Max);
        Current = Math.Max(floor, Current - amount);
    }

    public void Heal(int amount)
    {
        if (amount <= 0 || IsDead)
            return;
        Current = Math.Min(Max, Current + amount);
    }

    public void ReviveFull()
    {
        var wasDead = IsDead;
        Current = Max;
        if (wasDead)
            Revived?.Invoke();
    }

    public void SetMaxAndRevive(int max)
    {
        Max = Math.Max(1, max);
        Current = Max;
        Revived?.Invoke();
    }

    /// <summary>Overwrite from an authority (a LAN host's snapshot). Clamped to 0..Max.</summary>
    public void Set(int current) => Current = Math.Clamp(current, 0, Max);
}
