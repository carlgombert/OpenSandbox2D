namespace FreeTown.Combat;

public sealed class Health
{
    public int Max { get; }
    public int Current { get; private set; }
    public bool IsDead => Current <= 0;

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

    public void ReviveFull() => Current = Max;
}
