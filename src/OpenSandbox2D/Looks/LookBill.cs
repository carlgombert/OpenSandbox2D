namespace OpenSandbox2D.Looks;

/// <summary>What a visit to the barber or the clothes shop costs: the price of every option changed in a slot the shop sells.</summary>
public static class LookBill
{
    /// <summary><paramref name="wanted"/> in the slots the shop sells; every other slot stays as <paramref name="current"/>.</summary>
    public static PlayerAppearance Restrict(PlayerAppearance current, PlayerAppearance wanted, IReadOnlyCollection<LookSlot> slots)
    {
        var result = current;
        foreach (var slot in slots)
            result = result.With(slot, wanted.Get(slot));
        return result;
    }

    /// <summary>The price of each sold slot that differs between the two looks. Keeping what you have is free.</summary>
    public static int Total(LookCatalog catalog, PlayerAppearance current, PlayerAppearance wanted, IReadOnlyCollection<LookSlot> slots)
    {
        var total = 0;
        foreach (var slot in slots)
        {
            if (!string.Equals(catalog.Selected(current, slot).Id, catalog.Selected(wanted, slot).Id, StringComparison.OrdinalIgnoreCase))
                total += catalog.Selected(wanted, slot).Price;
        }

        return total;
    }
}
