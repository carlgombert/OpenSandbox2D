using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Battle Royale ammo, carried apart from the inventory (pure): it takes no slot. Each ammo type holds up to its
/// cap (the type's stack size in royale.json).
/// </summary>
public sealed class RoyaleAmmoPouch
{
    private readonly Dictionary<string, int> _counts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<string, int> _cap;

    public RoyaleAmmoPouch(Func<string, int> cap) => _cap = cap;

    public int Get(string itemId) => _counts.TryGetValue(itemId, out int n) ? n : 0;

    public int Cap(string itemId) => Math.Max(1, _cap(itemId));

    public int Room(string itemId) => Math.Max(0, Cap(itemId) - Get(itemId));

    /// <summary>Adds up to the cap; returns how many went in.</summary>
    public int Add(string itemId, int amount)
    {
        int add = Math.Min(Math.Max(0, amount), Room(itemId));
        if (add > 0)
            _counts[itemId] = Get(itemId) + add;
        return add;
    }

    /// <summary>Takes up to <paramref name="amount"/>; returns how many came out.</summary>
    public int Take(string itemId, int amount)
    {
        int take = Math.Min(Math.Max(0, amount), Get(itemId));
        if (take > 0)
        {
            int left = Get(itemId) - take;
            if (left > 0) _counts[itemId] = left;
            else _counts.Remove(itemId);
        }
        return take;
    }

    /// <summary>Everything carried, one stack per type (for the spill when eliminated), and the pouch empties.</summary>
    public List<ItemStack> TakeAll()
    {
        var list = _counts.Where(kv => kv.Value > 0).Select(kv => new ItemStack(kv.Key, kv.Value)).ToList();
        _counts.Clear();
        return list;
    }

    public IReadOnlyDictionary<string, int> Counts => _counts;
}
