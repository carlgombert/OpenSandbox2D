namespace OpenSandbox2D.Economy;

public enum ItemDropResult
{
    /// <summary>Nothing in the slot or cursor to drop.</summary>
    None,
    /// <summary>Removed from the slot/cursor and ready to place on the ground.</summary>
    Dropped,
    /// <summary>Blocked because this item cannot be easily reacquired (weapons, mission items, furniture).</summary>
    NotDroppable
}

/// <summary>Rules for dropping items from a slot or inventory cursor. Pure C#.</summary>
public static class ItemDrop
{
    public static bool CanDrop(ItemCatalog items, string itemId) =>
        items.GetOrFallback(itemId).Droppable;

    public static ItemDropResult TryDropFromSlot(
        Inventory inventory,
        ItemCatalog items,
        int slot,
        int amount,
        out ItemStack dropped,
        out ItemDef? def,
        bool anyItem = false)
    {
        dropped = default;
        def = null;
        if (inventory[slot] is not { } stack || amount <= 0)
            return ItemDropResult.None;

        def = items.GetOrFallback(stack.Id);
        if (!def.Droppable && !anyItem)
            return ItemDropResult.NotDroppable;

        if (inventory.TakeFromSlot(slot, amount) is not { } taken)
            return ItemDropResult.None;

        dropped = taken;
        return ItemDropResult.Dropped;
    }

    public static ItemDropResult TryReleaseCursor(
        InventoryCursor cursor,
        ItemCatalog items,
        out ItemStack dropped,
        out ItemDef? def,
        bool anyItem = false)
    {
        dropped = default;
        def = null;
        if (cursor.Held is not { } held)
            return ItemDropResult.None;

        def = items.GetOrFallback(held.Id);
        if (!def.Droppable && !anyItem)
            return ItemDropResult.NotDroppable;

        dropped = cursor.Release()!.Value;
        return ItemDropResult.Dropped;
    }
}
