namespace OpenSandbox2D.Economy;

/// <summary>
/// The stack "in hand" while the inventory screen is open, and the click rules
/// for moving stacks between slots. Pure C#.
/// </summary>
public sealed class InventoryCursor
{
    private int _origin = -1;

    public ItemStack? Held { get; private set; }

    public bool IsHolding => Held is not null;

    /// <summary>Pick up a whole stack, put the held stack down, merge, or swap.</summary>
    public void LeftClick(Inventory inv, int slot)
    {
        if (!Inventory.InRange(slot))
            return;

        var target = inv[slot];
        if (Held is not { } held)
        {
            if (target is null)
                return;
            Held = target;
            _origin = slot;
            inv.Set(slot, null);
            return;
        }

        if (target is null)
        {
            inv.Set(slot, held);
            Held = null;
            return;
        }

        var t = target.Value;
        if (Inventory.Same(t.Id, held.Id))
        {
            var max = inv.MaxStackOf(t.Id);
            var move = Math.Min(held.Count, max - t.Count);
            if (move <= 0)
            {
                // Full stack: swap counts so a click still does something.
                inv.Set(slot, held);
                Held = t;
                return;
            }

            inv.Set(slot, t with { Count = t.Count + move });
            Held = Leftover(held, move);
            return;
        }

        inv.Set(slot, held);
        Held = t;
    }

    /// <summary>Empty hand: pick up half. Holding: drop one into an empty or matching slot.</summary>
    public void RightClick(Inventory inv, int slot)
    {
        if (!Inventory.InRange(slot))
            return;

        var target = inv[slot];
        if (Held is not { } held)
        {
            if (target is not { } t)
                return;
            var half = (t.Count + 1) / 2;
            Held = new ItemStack(t.Id, half);
            _origin = slot;
            inv.Set(slot, t with { Count = t.Count - half });
            return;
        }

        if (target is null)
        {
            inv.Set(slot, new ItemStack(held.Id, 1));
            Held = Leftover(held, 1);
            return;
        }

        var tt = target.Value;
        if (Inventory.Same(tt.Id, held.Id) && tt.Count < inv.MaxStackOf(tt.Id))
        {
            inv.Set(slot, tt with { Count = tt.Count + 1 });
            Held = Leftover(held, 1);
            return;
        }

        LeftClick(inv, slot);
    }

    /// <summary>Shift-click: send a stack from the hotbar to the bag or back.</summary>
    public static void QuickMove(Inventory inv, int slot)
    {
        if (inv[slot] is not { } s)
            return;

        var (from, to) = Inventory.IsHotbar(slot)
            ? (Inventory.HotbarSize, Inventory.Size)
            : (0, Inventory.HotbarSize);
        var max = inv.MaxStackOf(s.Id);
        var left = s.Count;

        for (var i = from; i < to && left > 0; i++)
        {
            if (inv[i] is { } o && Inventory.Same(o.Id, s.Id) && o.Count < max)
            {
                var add = Math.Min(left, max - o.Count);
                inv.Set(i, o with { Count = o.Count + add });
                left -= add;
            }
        }

        for (var i = from; i < to && left > 0; i++)
        {
            if (inv[i] is null)
            {
                inv.Set(i, new ItemStack(s.Id, left));
                left = 0;
            }
        }

        inv.Set(slot, s with { Count = left });
    }

    /// <summary>
    /// Put the held stack back (its origin slot first, then anywhere).
    /// Returns what did not fit, for the caller to drop on the ground.
    /// </summary>
    public ItemStack? Return(Inventory inv)
    {
        if (Held is not { } held)
            return null;

        Held = null;
        var left = held.Count;
        if (Inventory.InRange(_origin))
        {
            var o = inv[_origin];
            if (o is null)
            {
                var put = Math.Min(left, inv.MaxStackOf(held.Id));
                inv.Set(_origin, new ItemStack(held.Id, put));
                left -= put;
            }
        }

        _origin = -1;
        if (left > 0)
            left = inv.GiveSilently(held.Id, left);
        return left > 0 ? new ItemStack(held.Id, left) : null;
    }

    /// <summary>Let go of the held stack without returning it (dropped in the world).</summary>
    public ItemStack? Release()
    {
        var h = Held;
        Held = null;
        _origin = -1;
        return h;
    }

    private static ItemStack? Leftover(ItemStack held, int used) =>
        held.Count - used > 0 ? held with { Count = held.Count - used } : null;
}
