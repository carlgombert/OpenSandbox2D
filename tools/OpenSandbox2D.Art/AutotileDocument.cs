using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSandbox2D.Art;

/// <summary>Editable content/tiles/sets/*.autotile.json — masks + optional neighbor rules.</summary>
public sealed class AutotileDocument
{
    private readonly Dictionary<int, string> _masks = new();
    private readonly List<AutotileNeighborRule> _rules = new();

    public AutotileDocument(
        string key,
        int tileId,
        string fallback,
        IEnumerable<KeyValuePair<int, string>>? masks = null,
        IEnumerable<AutotileNeighborRule>? rules = null)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Autotile key required.", nameof(key));
        if (tileId <= 0)
            throw new ArgumentOutOfRangeException(nameof(tileId));
        if (string.IsNullOrWhiteSpace(fallback))
            throw new ArgumentException("Fallback tile id required.", nameof(fallback));

        Key = key.Trim();
        TileId = tileId;
        Fallback = fallback.Trim();
        if (masks is not null)
        {
            foreach (var (mask, id) in masks)
            {
                if (mask is < 0 or > 15 || string.IsNullOrWhiteSpace(id))
                    continue;
                _masks[mask] = id.Trim();
            }
        }

        if (rules is not null)
            _rules.AddRange(rules);
    }

    public string Key { get; }
    public int TileId { get; }
    public string Fallback { get; set; }
    public string? SourcePath { get; set; }
    public IReadOnlyDictionary<int, string> Masks => _masks;
    public IReadOnlyList<AutotileNeighborRule> Rules => _rules;
    public bool HasRules => _rules.Count > 0;

    public string Resolve(int mask)
    {
        mask &= 0xF;
        return _masks.TryGetValue(mask, out var id) && !string.IsNullOrWhiteSpace(id) ? id : Fallback;
    }

    /// <summary>First matching custom rule, else classic same-terrain mask, else fallback.</summary>
    public string ResolveAt(
        int selfTerrainId,
        int? nId, string? nKey,
        int? eId, string? eKey,
        int? sId, string? sKey,
        int? wId, string? wKey,
        int sameMask)
    {
        foreach (var rule in _rules)
        {
            if (rule.Matches(selfTerrainId, nId, nKey, eId, eKey, sId, sKey, wId, wKey))
                return rule.Tile;
        }

        return Resolve(sameMask);
    }

    public bool HasExplicitMask(int mask) => _masks.ContainsKey(mask & 0xF);

    public void SetMask(int mask, string tileId)
    {
        mask &= 0xF;
        if (string.IsNullOrWhiteSpace(tileId))
            throw new ArgumentException("Tile id required.", nameof(tileId));
        _masks[mask] = tileId.Trim();
    }

    public void ClearMask(int mask) => _masks.Remove(mask & 0xF);

    public void FillUnsetMasks(string tileId)
    {
        if (string.IsNullOrWhiteSpace(tileId))
            throw new ArgumentException("Tile id required.", nameof(tileId));
        var id = tileId.Trim();
        for (var mask = 0; mask < 16; mask++)
        {
            if (!_masks.ContainsKey(mask))
                _masks[mask] = id;
        }
    }

    public void AddRule(AutotileNeighborRule rule) => _rules.Add(rule);

    public void RemoveRuleAt(int index)
    {
        if (index < 0 || index >= _rules.Count)
            return;
        _rules.RemoveAt(index);
    }

    public void ReplaceRuleAt(int index, AutotileNeighborRule rule)
    {
        if (index < 0 || index >= _rules.Count)
            throw new ArgumentOutOfRangeException(nameof(index));
        _rules[index] = rule;
    }

    public void MoveRule(int index, int delta)
    {
        var dest = index + delta;
        if (index < 0 || index >= _rules.Count || dest < 0 || dest >= _rules.Count)
            return;
        var item = _rules[index];
        _rules.RemoveAt(index);
        _rules.Insert(dest, item);
    }

    public AutotileSetData ToSetData() =>
        new(Key, TileId, Fallback, new Dictionary<int, string>(_masks), _rules.ToList());

    public static AutotileDocument Load(string path)
    {
        var dto = JsonSerializer.Deserialize<Dto>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("autotile null");

        if (string.IsNullOrWhiteSpace(dto.Key))
            throw new InvalidDataException("autotile key required");
        if (dto.TileId <= 0)
            throw new InvalidDataException("autotile tileId must be > 0");
        if (string.IsNullOrWhiteSpace(dto.Fallback))
            throw new InvalidDataException("autotile fallback required");

        var masks = new List<KeyValuePair<int, string>>();
        if (dto.Masks is not null)
        {
            foreach (var (k, v) in dto.Masks)
            {
                if (!int.TryParse(k, out var mask) || mask is < 0 or > 15)
                    continue;
                if (string.IsNullOrWhiteSpace(v))
                    continue;
                masks.Add(new KeyValuePair<int, string>(mask, v.Trim()));
            }
        }

        var rules = ParseRules(dto.Rules);
        return new AutotileDocument(dto.Key.Trim(), dto.TileId, dto.Fallback.Trim(), masks, rules)
        {
            SourcePath = path
        };
    }

    public void Save(string? path = null)
    {
        var target = path ?? SourcePath
            ?? throw new InvalidOperationException("No path to save autotile set.");
        if (string.IsNullOrWhiteSpace(Fallback))
            throw new InvalidOperationException("Fallback tile id required.");

        var masks = new Dictionary<string, string>();
        foreach (var (mask, id) in _masks.OrderBy(kv => kv.Key))
            masks[mask.ToString()] = id;

        List<RuleDto>? rules = null;
        if (_rules.Count > 0)
        {
            rules = _rules.Select(r => new RuleDto
            {
                N = r.N,
                E = r.E,
                S = r.S,
                W = r.W,
                Tile = r.Tile
            }).ToList();
        }

        var dto = new Dto
        {
            Key = Key,
            TileId = TileId,
            Fallback = Fallback.Trim(),
            Masks = masks,
            Rules = rules
        };
        File.WriteAllText(target, JsonSerializer.Serialize(dto, CharGrid.JsonWrite) + Environment.NewLine);
        SourcePath = target;
    }

    public static IReadOnlyList<AutotileListItem> ListSets(string contentRoot)
    {
        var dir = Path.Combine(contentRoot, "tiles", "sets");
        if (!Directory.Exists(dir))
            return Array.Empty<AutotileListItem>();

        var items = new List<AutotileListItem>();
        foreach (var path in Directory.EnumerateFiles(dir, "*.autotile.json")
                     .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var doc = Load(path);
                var extra = doc.HasRules ? $" · {doc.Rules.Count} rules" : "";
                items.Add(new AutotileListItem(doc.Key, doc.TileId, path, $"{doc.Key} (id {doc.TileId}){extra}"));
            }
            catch
            {
                items.Add(new AutotileListItem(
                    Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(path)),
                    0,
                    path,
                    Path.GetFileName(path)));
            }
        }

        return items;
    }

    public static string DescribeMask(int mask)
    {
        mask &= 0xF;
        if (mask == 0)
            return "0 · alone";
        if (mask == 15)
            return "15 · surrounded";

        var parts = new List<string>(4);
        if ((mask & AutotileMask.North) != 0) parts.Add("N");
        if ((mask & AutotileMask.East) != 0) parts.Add("E");
        if ((mask & AutotileMask.South) != 0) parts.Add("S");
        if ((mask & AutotileMask.West) != 0) parts.Add("W");
        return $"{mask} · {string.Join("+", parts)} same";
    }

    internal static List<AutotileNeighborRule> ParseRules(List<RuleDto>? dtos)
    {
        var rules = new List<AutotileNeighborRule>();
        if (dtos is null)
            return rules;
        foreach (var r in dtos)
        {
            if (string.IsNullOrWhiteSpace(r.Tile))
                continue;
            rules.Add(new AutotileNeighborRule(r.N, r.E, r.S, r.W, r.Tile));
        }

        return rules;
    }

    private sealed class Dto
    {
        public string Key { get; set; } = "";
        public int TileId { get; set; }
        public string Fallback { get; set; } = "";
        public Dictionary<string, string>? Masks { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<RuleDto>? Rules { get; set; }
    }

    public sealed class RuleDto
    {
        public string N { get; set; } = "any";
        public string E { get; set; } = "any";
        public string S { get; set; } = "any";
        public string W { get; set; } = "any";
        public string Tile { get; set; } = "";
    }
}

public sealed record AutotileListItem(string Key, int TileId, string FullPath, string Display);
