using System.Text.Json;

namespace FreeTown.Entities;

public static class NpcCatalog
{
    public static IReadOnlyList<Npc> LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"NPC data not found: {path}", path);

        var json = File.ReadAllText(path);
        var dtos = JsonSerializer.Deserialize<List<NpcDto>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("npcs.json deserialized to null.");

        var list = new List<Npc>();
        foreach (var d in dtos)
        {
            if (string.IsNullOrWhiteSpace(d.Id) || string.IsNullOrWhiteSpace(d.Dialogue))
                throw new InvalidDataException("NPC id and dialogue are required.");
            if (d.Name is null || string.IsNullOrWhiteSpace(d.Name.Ru) || string.IsNullOrWhiteSpace(d.Name.En))
                throw new InvalidDataException($"NPC {d.Id}: name.ru and name.en required.");

            list.Add(new Npc(
                d.Id,
                d.Name.Ru,
                d.Name.En,
                d.Map ?? "",
                d.X,
                d.Y,
                d.Dialogue,
                string.IsNullOrWhiteSpace(d.Color) ? "pink" : d.Color));
        }

        return list;
    }

    private sealed class NpcDto
    {
        public string Id { get; set; } = "";
        public NameDto? Name { get; set; }
        public string? Map { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public string Dialogue { get; set; } = "";
        public string? Color { get; set; }
    }

    private sealed class NameDto
    {
        public string Ru { get; set; } = "";
        public string En { get; set; } = "";
    }
}
