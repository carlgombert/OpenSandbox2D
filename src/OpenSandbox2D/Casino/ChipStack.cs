namespace OpenSandbox2D.Casino;

/// <summary>Breaks an amount into chip denominations for drawing stacks. Pure C#.</summary>
public static class ChipStack
{
    /// <summary>
    /// Greedy split, largest chip first, bottom of the stack first. Any remainder smaller than the
    /// smallest chip is ignored (stacks are cosmetic; amounts are always shown as text too).
    /// </summary>
    public static List<int> Split(int amount, IReadOnlyList<int> denominations, int maxChips = 12)
    {
        var result = new List<int>();
        if (amount <= 0 || denominations.Count == 0)
            return result;

        var sorted = denominations.Where(d => d > 0).OrderByDescending(d => d).ToArray();
        var left = amount;
        foreach (var d in sorted)
        {
            while (left >= d && result.Count < maxChips)
            {
                result.Add(d);
                left -= d;
            }
        }

        return result;
    }
}
