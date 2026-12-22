namespace OpenSandbox2D.Economy;

/// <summary>Per-player cash. Pure C# — no MonoGame types.</summary>
public sealed class Wallet
{
    public int Balance { get; private set; }

    /// <summary>Raised with the signed amount after <see cref="Add"/> or <see cref="TrySpend"/> moves the balance (not on <see cref="Set"/>).</summary>
    public event Action<int>? Changed;

    public Wallet(int startingBalance = 0)
    {
        if (startingBalance < 0)
            throw new ArgumentOutOfRangeException(nameof(startingBalance));
        Balance = startingBalance;
    }

    public void Add(int amount)
    {
        if (amount <= 0)
            return;
        Balance = checked(Balance + amount);
        Changed?.Invoke(amount);
    }

    /// <summary>Replace the balance (new game, loading a save).</summary>
    public void Set(int balance) => Balance = Math.Max(0, balance);

    public bool CanAfford(int amount) => amount <= 0 || Balance >= amount;

    public bool TrySpend(int amount)
    {
        if (amount <= 0)
            return true;
        if (Balance < amount)
            return false;
        Balance -= amount;
        Changed?.Invoke(-amount);
        return true;
    }
}
