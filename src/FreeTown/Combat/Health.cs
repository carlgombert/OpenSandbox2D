namespace FreeTown.Combat;

public sealed class Health
{
    public int Max { get; }
    public int Current { get; private set; }
    public bool IsDead => Current <= 0;

    /// <summary>Raised when <see cref="ReviveFull"/> restores the entity to full health.</summary>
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
        Current = Max;
        Revived?.Invoke();
    }

    /// <summary>Overwrite from an authority (a LAN host's snapshot). Clamped to 0..Max.</summary>
    public void Set(int current) => Current = Math.Clamp(current, 0, Max);
}
