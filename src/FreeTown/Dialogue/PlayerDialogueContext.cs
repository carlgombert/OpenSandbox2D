using FreeTown.Economy;

namespace FreeTown.Dialogue;

public sealed class PlayerDialogueContext : IDialogueContext
{
    private readonly Inventory _inventory;
    private readonly HashSet<string> _flags = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _stats = new(StringComparer.OrdinalIgnoreCase);

    public PlayerDialogueContext(Inventory inventory)
    {
        _inventory = inventory;
    }

    public bool HasItem(string itemId, int minCount = 1) => _inventory.Has(itemId, minCount);

    public bool HasFlag(string flag) => _flags.Contains(flag);

    public int GetStat(string statId) =>
        _stats.TryGetValue(statId, out var v) ? v : 0;

    public void GiveItem(string itemId, int amount = 1) => _inventory.Give(itemId, amount);

    public bool TryTakeItem(string itemId, int amount = 1) => _inventory.TryTake(itemId, amount);

    public void SetFlag(string flag) => _flags.Add(flag);

    public void SetStat(string statId, int value) => _stats[statId] = value;
}
