namespace OpenSandbox2D.Economy;

/// <summary>One occupied inventory slot.</summary>
public readonly record struct ItemStack(string Id, int Count);

/// <summary>
/// Slot inventory: <see cref="HotbarSize"/> hotbar slots (0..8) followed by the bag.
/// Pure C#; stack limits come from the item catalog.
/// </summary>
public sealed class Inventory
{
    public const int HotbarSize = 9;
    public const int BagRows = 3;
    public const int Size = HotbarSize * (1 + BagRows);

    private readonly ItemStack?[] _slots = new ItemStack?[Size];
    private readonly Func<string, int> _maxStack;

    public Inventory(Func<string, int>? maxStack = null)
    {
        _maxStack = maxStack ?? (_ => ItemDef.DefaultMaxStack);
    }

    /// <summary>Raised after items were added (id, amount actually added).</summary>
    public event Action<string, int>? ItemAdded;

    public int SelectedHotbar { get; private set; }

    public ItemStack? this[int slot] => InRange(slot) ? _slots[slot] : null;

    public ItemStack? SelectedStack => _slots[SelectedHotbar];

    public static bool IsHotbar(int slot) => slot is >= 0 and < HotbarSize;

    public static bool InRange(int slot) => slot is >= 0 and < Size;

    public int MaxStackOf(string id) => Math.Max(1, _maxStack(id));

    /// <summary>Replace a slot; a count of zero or less empties it.</summary>
    public void Set(int slot, ItemStack? stack)
    {
        if (!InRange(slot))
            return;
        _slots[slot] = stack is { Count: > 0 } s ? s : null;
    }

    public void SelectHotbar(int index) => SelectedHotbar = Math.Clamp(index, 0, HotbarSize - 1);

    public void CycleHotbar(int delta)
    {
        if (delta == 0)
            return;
        SelectedHotbar = ((SelectedHotbar + delta) % HotbarSize + HotbarSize) % HotbarSize;
    }

    public int GetCount(string itemId)
    {
        var n = 0;
        foreach (var s in _slots)
        {
            if (s is { } st && Same(st.Id, itemId))
                n += st.Count;
        }

        return n;
    }

    public bool Has(string itemId, int min = 1) => GetCount(itemId) >= min;

    /// <summary>How many of <paramref name="itemId"/> would fit right now.</summary>
    public int Room(string itemId)
    {
        var max = MaxStackOf(itemId);
        var room = 0;
        foreach (var s in _slots)
        {
            if (s is null)
                room += max;
            else if (Same(s.Value.Id, itemId))
                room += Math.Max(0, max - s.Value.Count);
        }

        return room;
    }

    public bool CanFit(string itemId, int amount = 1) => Room(itemId) >= amount;

    /// <summary>
    /// Add items: top up existing stacks first, then fill empty slots (hotbar first).
    /// Returns how many did not fit.
    /// </summary>
    public int Give(string itemId, int amount = 1, bool notify = true)
    {
        if (amount <= 0 || string.IsNullOrWhiteSpace(itemId))
            return 0;

        var max = MaxStackOf(itemId);
        var left = amount;
        for (var i = 0; i < Size && left > 0; i++)
        {
            if (_slots[i] is { } s && Same(s.Id, itemId) && s.Count < max)
            {
                var add = Math.Min(left, max - s.Count);
                _slots[i] = s with { Count = s.Count + add };
                left -= add;
            }
        }

        for (var i = 0; i < Size && left > 0; i++)
        {
            if (_slots[i] is null)
            {
                var add = Math.Min(left, max);
                _slots[i] = new ItemStack(itemId, add);
                left -= add;
            }
        }

        if (notify && amount - left > 0)
            ItemAdded?.Invoke(itemId, amount - left);
        return left;
    }

    /// <summary><see cref="Give"/> without raising <see cref="ItemAdded"/> (moving, not gaining).</summary>
    public int GiveSilently(string itemId, int amount) => Give(itemId, amount, notify: false);

    /// <summary>Remove items, bag first (from the last slot back) so the hotbar stays stocked.</summary>
    public bool TryTake(string itemId, int amount = 1)
    {
        if (amount <= 0)
            return true;
        if (GetCount(itemId) < amount)
            return false;

        var left = amount;
        for (var i = Size - 1; i >= 0 && left > 0; i--)
        {
            if (_slots[i] is not { } s || !Same(s.Id, itemId))
                continue;
            var take = Math.Min(left, s.Count);
            Set(i, s with { Count = s.Count - take });
            left -= take;
        }

        return true;
    }

    /// <summary>Remove up to <paramref name="amount"/> from one slot; returns what was removed.</summary>
    public ItemStack? TakeFromSlot(int slot, int amount)
    {
        if (this[slot] is not { } s || amount <= 0)
            return null;
        var take = Math.Min(amount, s.Count);
        Set(slot, s with { Count = s.Count - take });
        return new ItemStack(s.Id, take);
    }

    /// <summary>Merge and sort the bag (hotbar untouched). <paramref name="order"/> ranks ids.</summary>
    public void SortBag(Func<string, int>? order = null)
    {
        var totals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = HotbarSize; i < Size; i++)
        {
            if (_slots[i] is { } s)
                totals[s.Id] = totals.GetValueOrDefault(s.Id) + s.Count;
            _slots[i] = null;
        }

        var ids = totals.Keys
            .OrderBy(id => order?.Invoke(id) ?? 0)
            .ThenBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var slot = HotbarSize;
        foreach (var id in ids)
        {
            var left = totals[id];
            var max = MaxStackOf(id);
            while (left > 0 && slot < Size)
            {
                var n = Math.Min(left, max);
                _slots[slot++] = new ItemStack(id, n);
                left -= n;
            }
        }
    }

    /// <summary>Owned items summed per id, sorted by id (case-insensitive).</summary>
    public IReadOnlyList<(string Id, int Count)> Entries
    {
        get
        {
            var totals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in _slots)
            {
                if (s is { } st)
                    totals[st.Id] = totals.GetValueOrDefault(st.Id) + st.Count;
            }

            return totals
                .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Select(kv => (kv.Key, kv.Value))
                .ToList();
        }
    }

    internal static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
