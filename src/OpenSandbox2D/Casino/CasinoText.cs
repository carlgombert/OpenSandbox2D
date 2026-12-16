using System.Text.Json;

namespace OpenSandbox2D.Casino;

/// <summary>Table labels from casino.json "text". English is required; legacy "ru" fields are ignored.</summary>
public sealed class CasinoText
{
    private readonly Dictionary<string, string> _entries;

    public CasinoText(Dictionary<string, string> entries)
    {
        _entries = new Dictionary<string, string>(entries, StringComparer.OrdinalIgnoreCase);
    }

    public int Count => _entries.Count;

    public bool Has(string id) => _entries.ContainsKey(id);

    public string En(string id) => _entries.TryGetValue(id, out var en) ? en : id;

    public string EnFormat(string id, params object[] args) => string.Format(En(id), args);

    public static CasinoText LoadFromFile(string path)
    {
        var json = File.ReadAllText(path);
        return Parse(json, Path.GetFileName(path));
    }

    public static CasinoText Parse(string json, string sourceName = "casino.json")
    {
        using var doc = JsonDocument.Parse(json);
        var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!doc.RootElement.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.Object)
            return new CasinoText(entries);

        foreach (var prop in text.EnumerateObject())
        {
            var en = prop.Value.TryGetProperty("en", out var e) ? e.GetString() : null;
            if (string.IsNullOrWhiteSpace(en))
                throw new InvalidDataException($"{sourceName}: text.{prop.Name} needs en.");
            entries[prop.Name] = en!;
        }

        return new CasinoText(entries);
    }
}
