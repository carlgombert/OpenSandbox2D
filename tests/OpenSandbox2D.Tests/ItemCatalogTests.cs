using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Tests;

public class ItemCatalogTests
{
    [Fact]
    public void Inventory_Entries_SortedById()
    {
        var inv = new Inventory();
        inv.Give("crate", 2);
        inv.Give("bread", 1);
        var entries = inv.Entries;
        Assert.Equal(2, entries.Count);
        Assert.Equal("bread", entries[0].Id);
        Assert.Equal(1, entries[0].Count);
        Assert.Equal("crate", entries[1].Id);
        Assert.Equal(2, entries[1].Count);
    }

    [Fact]
    public void LoadFromFile_ReadsBreadAndFurniture()
    {
        var repo = FindRepoRoot();
        var catalog = ItemCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "items.json"));
        Assert.True(catalog.TryGet("bread", out var bread));
        Assert.Equal("Хлеб", bread.NameRu);
        Assert.Equal("Bread", bread.NameEn);
        Assert.Equal(ItemCategory.Consumable, bread.Category);
        // Furniture items come from furniture.json.
        catalog.AddFurniture(OpenSandbox2D.Decor.FurnitureCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "furniture.json")));
        Assert.True(catalog.TryGet("bed", out var bed));
        Assert.Equal(ItemCategory.Furniture, bed.Category);
    }

    [Fact]
    public void GetOrFallback_UnknownId_UsesIdAsNames()
    {
        var catalog = new ItemCatalog(Array.Empty<ItemDef>());
        var def = catalog.GetOrFallback("mystery");
        Assert.Equal("mystery", def.Id);
        Assert.Equal("mystery", def.NameEn);
        Assert.False(def.Droppable);
    }

    [Fact]
    public void LoadFromFile_OnlyEasilyReacquiredItemsAreDroppable()
    {
        var repo = FindRepoRoot();
        var catalog = ItemCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "items.json"));
        catalog.AddFurniture(OpenSandbox2D.Decor.FurnitureCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "furniture.json")));

        var expectedDroppable = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "bread", "kvass",
            "spring_bun", "berry_compote", "apple_pie", "hot_tea",
            "sprat", "herring", "flounder", "mullet", "mackerel", "sea_bass", "eel", "sturgeon",
            "old_boot", "seaweed",
            "burrito_bowl"                      // Zoya sells them at Chipotle
        };

        foreach (var item in catalog.Items)
        {
            if (expectedDroppable.Contains(item.Id))
                Assert.True(item.Droppable, $"Expected easily reacquired item '{item.Id}' to be droppable.");
            else
                Assert.False(item.Droppable, $"Expected weapon/mission/furniture item '{item.Id}' not to be droppable.");
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "items.json")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root with items.json not found.");
    }
}
