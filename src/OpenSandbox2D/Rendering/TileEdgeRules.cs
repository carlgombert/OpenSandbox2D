using System.Text.Json;

namespace OpenSandbox2D.Rendering;

public readonly record struct TileEdgeRule(string SelfKey, string NeighborKey, string OverlayPrefix);

/// <summary>
/// Adjacency blend rules: when a cell of <see cref="TileEdgeRule.SelfKey"/> sits next to
/// <see cref="TileEdgeRule.NeighborKey"/>, draw overlays with the given prefix + _n/_e/_s/_w.
/// </summary>
public sealed class TileEdgeRules
{
    private readonly List<TileEdgeRule> _rules;

    public IReadOnlyList<TileEdgeRule> Rules => _rules;

    public TileEdgeRules(IEnumerable<TileEdgeRule> rules)
    {
        _rules = rules.ToList();
    }

    public bool TryFind(string selfKey, string neighborKey, out string overlayPrefix)
    {
        foreach (var rule in _rules)
        {
            if (string.Equals(rule.SelfKey, selfKey, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(rule.NeighborKey, neighborKey, StringComparison.OrdinalIgnoreCase))
            {
                overlayPrefix = rule.OverlayPrefix;
                return true;
            }
        }

        overlayPrefix = "";
        return false;
    }

    public static TileEdgeRules LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return new TileEdgeRules(Array.Empty<TileEdgeRule>());

        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<EdgeRulesDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("tile_edges.json deserialized to null.");

        var list = new List<TileEdgeRule>();
        if (dto.Rules is not null)
        {
            foreach (var r in dto.Rules)
            {
                if (string.IsNullOrWhiteSpace(r.Self) || string.IsNullOrWhiteSpace(r.Neighbor) ||
                    string.IsNullOrWhiteSpace(r.Overlay))
                    throw new InvalidDataException("tile_edges rule requires self, neighbor, overlay.");
                list.Add(new TileEdgeRule(r.Self.Trim(), r.Neighbor.Trim(), r.Overlay.Trim()));
            }
        }

        return new TileEdgeRules(list);
    }

    private sealed class EdgeRulesDto
    {
        public List<EdgeRuleDto>? Rules { get; set; }
    }

    private sealed class EdgeRuleDto
    {
        public string Self { get; set; } = "";
        public string Neighbor { get; set; } = "";
        public string Overlay { get; set; } = "";
    }
}

public static class TileEdgeResolver
{
    public static readonly string[] SideSuffixes = { "_n", "_e", "_s", "_w" };
    public static readonly string[] CornerSuffixes = { "_ne", "_nw", "_se", "_sw" };

    /// <summary>
    /// Returns overlay ids to draw on (tx,ty), sides first then corners.
    /// </summary>
    public static List<string> CollectOverlayIds(
        TileEdgeRules rules,
        Func<int, string?> keyForId,
        Func<int, int, int> tileAt,
        int width,
        int height,
        int tx,
        int ty,
        int selfTerrainId,
        Func<int, bool> skipTerrain)
    {
        var result = new List<string>(8);
        if (skipTerrain(selfTerrainId))
            return result;

        var selfKey = keyForId(selfTerrainId);
        if (string.IsNullOrEmpty(selfKey))
            return result;

        // Neighbors: N E S W
        var nId = NeighborId(tileAt, width, height, tx, ty - 1);
        var eId = NeighborId(tileAt, width, height, tx + 1, ty);
        var sId = NeighborId(tileAt, width, height, tx, ty + 1);
        var wId = NeighborId(tileAt, width, height, tx - 1, ty);

        string? nPrefix = null, ePrefix = null, sPrefix = null, wPrefix = null;
        TrySide(rules, keyForId, selfKey, nId, skipTerrain, out nPrefix);
        TrySide(rules, keyForId, selfKey, eId, skipTerrain, out ePrefix);
        TrySide(rules, keyForId, selfKey, sId, skipTerrain, out sPrefix);
        TrySide(rules, keyForId, selfKey, wId, skipTerrain, out wPrefix);

        if (nPrefix is not null) result.Add(nPrefix + "_n");
        if (ePrefix is not null) result.Add(ePrefix + "_e");
        if (sPrefix is not null) result.Add(sPrefix + "_s");
        if (wPrefix is not null) result.Add(wPrefix + "_w");

        // Corners when both adjacent sides share the same overlay prefix.
        if (nPrefix is not null && ePrefix is not null &&
            string.Equals(nPrefix, ePrefix, StringComparison.OrdinalIgnoreCase))
            result.Add(nPrefix + "_ne");
        if (nPrefix is not null && wPrefix is not null &&
            string.Equals(nPrefix, wPrefix, StringComparison.OrdinalIgnoreCase))
            result.Add(nPrefix + "_nw");
        if (sPrefix is not null && ePrefix is not null &&
            string.Equals(sPrefix, ePrefix, StringComparison.OrdinalIgnoreCase))
            result.Add(sPrefix + "_se");
        if (sPrefix is not null && wPrefix is not null &&
            string.Equals(sPrefix, wPrefix, StringComparison.OrdinalIgnoreCase))
            result.Add(sPrefix + "_sw");

        return result;
    }

    private static void TrySide(
        TileEdgeRules rules,
        Func<int, string?> keyForId,
        string selfKey,
        int neighborId,
        Func<int, bool> skipTerrain,
        out string? prefix)
    {
        prefix = null;
        if (neighborId <= 0 || skipTerrain(neighborId))
            return;
        var nKey = keyForId(neighborId);
        if (string.IsNullOrEmpty(nKey) ||
            string.Equals(nKey, selfKey, StringComparison.OrdinalIgnoreCase))
            return;
        if (rules.TryFind(selfKey, nKey, out var overlay))
            prefix = overlay;
    }

    private static int NeighborId(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        if (tx < 0 || ty < 0 || tx >= width || ty >= height)
            return 0;
        return tileAt(tx, ty);
    }
}
