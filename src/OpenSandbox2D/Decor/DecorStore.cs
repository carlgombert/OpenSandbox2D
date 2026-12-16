using System.Text.Json;

namespace OpenSandbox2D.Decor;

public static class DecorStore
{
    public static string PathFor(string savesDir, string mapId) =>
        System.IO.Path.Combine(savesDir, $"decor_{Sanitize(mapId)}.json");

    public static bool TryLoad(string path, out IReadOnlyList<PlacedFurniture> placements)
    {
        placements = Array.Empty<PlacedFurniture>();
        if (!File.Exists(path))
            return false;

        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<SaveDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        if (dto?.Placements is null)
            return false;

        var list = new List<PlacedFurniture>(dto.Placements.Count);
        foreach (var p in dto.Placements)
        {
            if (string.IsNullOrWhiteSpace(p.Id))
                continue;
            list.Add(new PlacedFurniture(p.Id, p.X, p.Y, p.R));
        }

        placements = list;
        return true;
    }

    public static void Save(string path, DecorLayout layout)
    {
        var dir = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var dto = new SaveDto
        {
            MapId = layout.MapId,
            Placements = layout.Placed.Select(p => new PlacementDto
            {
                Id = p.FurnitureId,
                X = p.TileX,
                Y = p.TileY,
                R = p.Rotation
            }).ToList()
        };

        var json = JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }

    private static string Sanitize(string mapId)
    {
        var chars = mapId.Select(c => char.IsLetterOrDigit(c) || c is '_' or '-' ? c : '_').ToArray();
        return new string(chars);
    }

    private sealed class SaveDto
    {
        public string MapId { get; set; } = "";
        public List<PlacementDto>? Placements { get; set; }
    }

    private sealed class PlacementDto
    {
        public string Id { get; set; } = "";
        public int X { get; set; }
        public int Y { get; set; }
        public int R { get; set; }
    }
}
