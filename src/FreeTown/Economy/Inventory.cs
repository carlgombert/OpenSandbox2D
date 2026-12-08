namespace FreeTown.Economy;

public sealed class Inventory
{
    private readonly Dictionary<string, int> _items = new(StringComparer.OrdinalIgnoreCase);

    public int GetCount(string itemId) =>
        _items.TryGetValue(itemId, out var n) ? n : 0;

    public bool Has(string itemId, int min = 1) => GetCount(itemId) >= min;

    public void Give(string itemId, int amount = 1)
    {
        if (amount <= 0)
            return;
        _items[itemId] = GetCount(itemId) + amount;
    }

    public bool TryTake(string itemId, int amount = 1)
    {
        if (amount <= 0)
            return true;
        var have = GetCount(itemId);
        if (have < amount)
            return false;
        var left = have - amount;
        if (left == 0)
            _items.Remove(itemId);
        else
            _items[itemId] = left;
        return true;
    }

    /// <summary>Owned stacks sorted by id (case-insensitive).</summary>
    public IReadOnlyList<(string Id, int Count)> Entries =>
        _items
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv => (kv.Key, kv.Value))
            .ToList();
}
