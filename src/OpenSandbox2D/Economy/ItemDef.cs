namespace OpenSandbox2D.Economy;

public enum ItemCategory
{
    Misc,
    Consumable,
    Furniture,
    Weapon
}

public sealed class ItemDef
{
    public const int DefaultMaxStack = 99;

    public string Id { get; }
    public string NameRu { get; }
    public string NameEn { get; }
    public ItemCategory Category { get; }
    /// <summary>Sprite id of the 16×16 icon (defaults to <c>icon_&lt;id&gt;</c>).</summary>
    public string Icon { get; }
    public string DescriptionEn { get; }
    public int MaxStack { get; }
    /// <summary>weapons.json id when this item is a gun.</summary>
    public string? WeaponId { get; }
    /// <summary>HP restored when used (consumables).</summary>
    public int Heal { get; }
    /// <summary>True when using this item immediately stops active bleeding (bandages/dressings).</summary>
    public bool StopsBleed { get; }
    /// <summary>True when using this item puts severed arms and legs back (the field dressing).</summary>
    public bool RestoresLimbs { get; }
    /// <summary>
    /// Speed multiplier per unit carried (a crate of whistles, a suitcase, a bag of cash). 0 = light.
    /// Heavy loads also stop the player sprinting; see <see cref="CarryLoad"/>.
    /// </summary>
    public float Heavy { get; }
    /// <summary>True only for easily reacquired items (food, fish, fishing junk) that players may drop.</summary>
    public bool Droppable { get; }

    public ItemDef(
        string id,
        string nameRu,
        string nameEn,
        ItemCategory category,
        string? icon = null,
        string? descriptionEn = null,
        int maxStack = 0,
        string? weaponId = null,
        int heal = 0,
        float heavy = 0f,
        bool? droppable = null,
        bool stopsBleed = false,
        bool restoresLimbs = false)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Item id required.", nameof(id));
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Item needs an English name.");

        Id = id;
        NameRu = nameRu ?? "";
        NameEn = nameEn;
        Category = category;
        Icon = string.IsNullOrWhiteSpace(icon) ? $"icon_{id}" : icon;
        DescriptionEn = descriptionEn ?? "";
        WeaponId = string.IsNullOrWhiteSpace(weaponId) ? null : weaponId;
        MaxStack = maxStack > 0 ? maxStack : category switch
        {
            ItemCategory.Weapon => 1,
            ItemCategory.Furniture => 9,
            ItemCategory.Consumable => 20,
            _ => DefaultMaxStack
        };
        Heal = Math.Max(0, heal);
        StopsBleed = stopsBleed;
        RestoresLimbs = restoresLimbs;
        Heavy = Math.Clamp(heavy, 0f, 1f);
        Droppable = droppable ?? (category == ItemCategory.Consumable);
    }

    public bool IsUsable => Category == ItemCategory.Consumable && (Heal > 0 || StopsBleed || RestoresLimbs);

    public string CategoryLabelEn => Category switch
    {
        ItemCategory.Weapon => "Weapon",
        ItemCategory.Consumable => "Food",
        ItemCategory.Furniture => "Furniture",
        _ => "Item"
    };
}
