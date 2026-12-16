using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Dialogue;

public sealed class PlayerDialogueContext : IDialogueContext
{
    private readonly Inventory _inventory;
    private readonly Wallet? _wallet;
    private readonly Func<string>? _getMapId;
    private readonly HashSet<string> _flags = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _stats = new(StringComparer.OrdinalIgnoreCase);

    public PlayerDialogueContext(Inventory inventory, Wallet? wallet = null, Func<string>? getMapId = null)
    {
        _inventory = inventory;
        _wallet = wallet;
        _getMapId = getMapId;
    }

    public bool HasItem(string itemId, int minCount = 1) => _inventory.Has(itemId, minCount);

    public bool HasFlag(string flag) => _flags.Contains(flag);

    public int GetStat(string statId) =>
        _stats.TryGetValue(statId, out var v) ? v : 0;

    public void GiveItem(string itemId, int amount = 1) => _inventory.Give(itemId, amount);

    public bool TryTakeItem(string itemId, int amount = 1) => _inventory.TryTake(itemId, amount);

    public void SetFlag(string flag) => _flags.Add(flag);

    public void ClearFlag(string flag) => _flags.Remove(flag);

    public void SetStat(string statId, int value) => _stats[statId] = value;

    public int Cash => _wallet?.Balance ?? 0;

    public bool TrySpendCash(int amount) => _wallet is not null && _wallet.TrySpend(amount);

    public void AddCash(int amount) => _wallet?.Add(amount);

    public string CurrentMap => _getMapId?.Invoke() ?? "";

    public IReadOnlyCollection<string> Flags => _flags;

    public IReadOnlyDictionary<string, int> Stats => _stats;

    /// <summary>Replace all flags and stats (new game, loading a save).</summary>
    public void Restore(IEnumerable<string> flags, IReadOnlyDictionary<string, int> stats)
    {
        _flags.Clear();
        foreach (var f in flags)
            _flags.Add(f);
        _stats.Clear();
        foreach (var (k, v) in stats)
            _stats[k] = v;
    }
}
