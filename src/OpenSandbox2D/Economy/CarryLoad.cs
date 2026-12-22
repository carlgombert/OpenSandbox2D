namespace OpenSandbox2D.Economy;

/// <summary>
/// How much the bag slows its carrier. Each heavy item multiplies walking speed by its
/// <see cref="ItemDef.Heavy"/> factor per unit; the result never drops below <see cref="Floor"/>.
/// Pure rule, no MonoGame types.
/// </summary>
public static class CarryLoad
{
    /// <summary>Slowest a full load can make you: still able to walk out of a bank.</summary>
    public const float Floor = 0.42f;

    public static float SpeedScale(IEnumerable<(string Id, int Count)> entries, Func<string, ItemDef?> lookup)
    {
        var scale = 1f;
        foreach (var (id, count) in entries)
        {
            if (lookup(id) is not { Heavy: > 0f } def)
                continue;
            scale *= MathF.Pow(def.Heavy, Math.Max(0, count));
        }

        return Math.Clamp(scale, Floor, 1f);
    }

    /// <summary>Walking speed multiplier for carrying a loose object or body of <paramref name="weightKg"/> kg in hand.</summary>
    public static float HeldScale(float weightKg)
    {
        if (weightKg <= 0f)
            return 1f;
        return Math.Clamp(1f / (1f + weightKg / 36f), Floor, 1f);
    }

    public static bool IsLoaded(float scale) => scale < 0.99f;
}
