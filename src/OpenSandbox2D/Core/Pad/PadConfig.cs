using System.Text.Json;

namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// Gamepad tuning plus the binding table. Defaults live in content/data/gamepad.json; a player's remap
/// is written to saves/gamepad.json, which wins when present.
/// </summary>
public sealed class PadConfig
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public PadTuning Tuning { get; set; } = new();
    public PadBindings Bindings { get; set; } = PadBindings.Defaults();

    private sealed class Dto
    {
        public PadTuning? Tuning { get; set; }
        public Dictionary<string, string[]>? Bindings { get; set; }
    }

    public static PadConfig Parse(string json, List<string> errors)
    {
        Dto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<Dto>(json, Options);
        }
        catch (JsonException ex)
        {
            errors.Add(ex.Message);
            return new PadConfig();
        }

        return new PadConfig
        {
            Tuning = dto?.Tuning ?? new PadTuning(),
            Bindings = PadBindings.FromTable(dto?.Bindings, errors)
        };
    }

    /// <summary>Loads the first file that exists (user override, then content defaults).</summary>
    public static PadConfig Load(IEnumerable<string> paths, List<string> errors)
    {
        foreach (var path in paths)
        {
            try
            {
                if (File.Exists(path))
                    return Parse(File.ReadAllText(path), errors);
            }
            catch (IOException ex)
            {
                errors.Add($"{path}: {ex.Message}");
            }
        }

        return new PadConfig();
    }

    public string ToJson() =>
        JsonSerializer.Serialize(new Dto { Tuning = Tuning, Bindings = Bindings.ToTable() }, Options);

    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, ToJson());
    }
}
