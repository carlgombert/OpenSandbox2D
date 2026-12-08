using System.Text.Json;

namespace FreeTown.Casino;

/// <summary>Bilingual table labels from casino.json "text". Both languages are required.</summary>
public sealed class CasinoText
{
    private readonly Dictionary<string, (string Ru, string En)> _entries;

    public CasinoText(Dictionary<string, (string Ru, string En)> entries)
    {
        _entries = new Dictionary<string, (string Ru, string En)>(entries, StringComparer.OrdinalIgnoreCase);
    }

    public int Count => _entries.Count;

    public bool Has(string id) => _entries.ContainsKey(id);

    public string Ru(string id) => _entries.TryGetValue(id, out var e) ? e.Ru : id;

    public string En(string id) => _entries.TryGetValue(id, out var e) ? e.En : id;

    /// <summary>"Русский / English" in one line.</summary>
    public string Both(string id) => _entries.TryGetValue(id, out var e) ? $"{e.Ru} / {e.En}" : id;

    /// <summary>Formats both languages with the same arguments.</summary>
    public string BothFormat(string id, params object[] args) =>
        _entries.TryGetValue(id, out var e)
            ? $"{string.Format(e.Ru, args)} / {string.Format(e.En, args)}"
            : id;

    public string RuFormat(string id, params object[] args) => string.Format(Ru(id), args);

    public string EnFormat(string id, params object[] args) => string.Format(En(id), args);

    public static CasinoText LoadFromFile(string path)
    {
        var json = File.ReadAllText(path);
        return Parse(json, Path.GetFileName(path));
    }

    public static CasinoText Parse(string json, string sourceName = "casino.json")
    {
        using var doc = JsonDocument.Parse(json);
        var entries = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
        if (!doc.RootElement.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.Object)
            return new CasinoText(entries);

        foreach (var prop in text.EnumerateObject())
        {
            var ru = prop.Value.TryGetProperty("ru", out var r) ? r.GetString() : null;
            var en = prop.Value.TryGetProperty("en", out var e) ? e.GetString() : null;
            if (string.IsNullOrWhiteSpace(ru) || string.IsNullOrWhiteSpace(en))
                throw new InvalidDataException($"{sourceName}: text.{prop.Name} needs both ru and en.");
            entries[prop.Name] = (ru!, en!);
        }

        return new CasinoText(entries);
    }
}
