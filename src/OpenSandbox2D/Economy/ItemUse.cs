using OpenSandbox2D.Combat;

namespace OpenSandbox2D.Economy;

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
    public static ItemUseResult TryUseSelected(
        Inventory inventory,
        ItemCatalog items,
        Health health,
        out ItemDef? used,
        BodyDamageState? body = null)
    {
        used = null;
        if (inventory.SelectedStack is not { } stack || !items.TryGet(stack.Id, out var def) || !def.IsUsable)
            return ItemUseResult.None;

        used = def;
        var canStopBleed = def.StopsBleed && body is { IsBleeding: true };
        var canRestore = def.RestoresLimbs && body is not null && body.SeveredLimbs != DismemberedParts.None;
        if (health.Current >= health.Max && !canStopBleed && !canRestore)
            return ItemUseResult.AlreadyFull;

        inventory.TakeFromSlot(inventory.SelectedHotbar, 1);
        health.Heal(def.Heal);
        if (body is not null)
        {
            if (def.StopsBleed)
                body.StopBleeding();
            else
                body.ReduceBleeding(0.45f);
            if (def.RestoresLimbs)
                body.RestoreLimbs();

            if (health.Current >= health.Max)
                body.ClearSuperficialWounds();
        }

        return ItemUseResult.Healed;
    }
}
