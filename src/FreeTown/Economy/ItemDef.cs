namespace FreeTown.Economy;

public enum ItemCategory
{
    Misc,
    Consumable,
    Furniture
}

public sealed class ItemDef
{
    public string Id { get; }
    public string NameRu { get; }
    public string NameEn { get; }
    public ItemCategory Category { get; }
    public string? Icon { get; }

    public ItemDef(
        string id,
        string nameRu,
        string nameEn,
        ItemCategory category,
        string? icon = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Item id required.", nameof(id));
        if (string.IsNullOrWhiteSpace(nameRu) || string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Item needs ru and en names.");

        Id = id;
        NameRu = nameRu;
        NameEn = nameEn;
        Category = category;
        Icon = icon;
    }
}
