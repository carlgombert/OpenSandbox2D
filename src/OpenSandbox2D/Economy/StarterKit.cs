using System.Text.Json;

namespace OpenSandbox2D.Economy;

/// <summary>Items a new player starts with (content/data/starter_kit.json), in hotbar order.</summary>
public static class StarterKit
{
    public static IReadOnlyList<ItemStack> LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return Array.Empty<ItemStack>();
        var rows = JsonSerializer.Deserialize<List<Row>>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? new List<Row>();
        return rows.Where(r => !string.IsNullOrWhiteSpace(r.Id) && r.Count > 0)
            .Select(r => new ItemStack(r.Id, r.Count))
            .ToList();
    }

    public static void GiveTo(Inventory inventory, IEnumerable<ItemStack> kit)
    {
        foreach (var stack in kit)
            inventory.GiveSilently(stack.Id, stack.Count);
    }

    private sealed class Row
    {
        public string Id { get; set; } = "";
        public int Count { get; set; } = 1;
    }
}
