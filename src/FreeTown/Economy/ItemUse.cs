using FreeTown.Combat;

namespace FreeTown.Economy;

public enum ItemUseResult
{
    /// <summary>Empty slot or an item with no use (weapons fire instead).</summary>
    None,
    Healed,
    AlreadyFull
}

/// <summary>Use the selected hotbar item (eat food). Pure C#.</summary>
public static class ItemUse
{
    public static ItemUseResult TryUseSelected(Inventory inventory, ItemCatalog items, Health health, out ItemDef? used)
    {
        used = null;
        if (inventory.SelectedStack is not { } stack || !items.TryGet(stack.Id, out var def) || !def.IsUsable)
            return ItemUseResult.None;

        used = def;
        if (health.Current >= health.Max)
            return ItemUseResult.AlreadyFull;

        inventory.TakeFromSlot(inventory.SelectedHotbar, 1);
        health.Heal(def.Heal);
        return ItemUseResult.Healed;
    }
}
