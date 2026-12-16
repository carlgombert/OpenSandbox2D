namespace OpenSandbox2D.Art;

/// <summary>
/// Custom autotile match: per-side condition → tile def.
/// Side values: <c>same</c>, <c>other</c>, <c>any</c>, or a terrain key (e.g. <c>water</c>).
/// </summary>
public sealed class AutotileNeighborRule
{
    public AutotileNeighborRule(string n, string e, string s, string w, string tile)
    {
        N = NormalizeSide(n);
        E = NormalizeSide(e);
        S = NormalizeSide(s);
        W = NormalizeSide(w);
        Tile = (tile ?? "").Trim();
        if (string.IsNullOrEmpty(Tile))
            throw new ArgumentException("Rule tile id required.", nameof(tile));
    }

    public string N { get; }
    public string E { get; }
    public string S { get; }
    public string W { get; }
    public string Tile { get; }

    public string Summary =>
        $"N={N} E={E} S={S} W={W} → {Tile}";

    public bool Matches(
        int selfTerrainId,
        int? nId, string? nKey,
        int? eId, string? eKey,
        int? sId, string? sKey,
        int? wId, string? wKey) =>
        SideMatches(N, selfTerrainId, nId, nKey) &&
        SideMatches(E, selfTerrainId, eId, eKey) &&
        SideMatches(S, selfTerrainId, sId, sKey) &&
        SideMatches(W, selfTerrainId, wId, wKey);

    /// <summary>
    /// <paramref name="neighborId"/> null = out of bounds; id &lt;= 0 = empty cell.
    /// <c>same</c> does not treat OOB as same (use <c>nothing</c> for edges).
    /// </summary>
    public static bool SideMatches(string condition, int selfTerrainId, int? neighborId, string? neighborKey)
    {
        var c = NormalizeSide(condition);
        if (c is "any" or "*")
            return true;
        // Map edge (null) or empty/unpainted cell (id <= 0).
        if (c is "nothing" or "empty" or "void" or "oob")
            return neighborId is null || neighborId.Value <= 0;
        // Not this terrain: OOB, empty, or a different painted tile.
        if (c is "open" or "gap")
            return neighborId is null ||
                   neighborId.Value <= 0 ||
                   neighborId.Value != selfTerrainId;
        // same requires an in-bounds neighbor of this terrain — OOB is not same
        // (use nothing/open for edges). Otherwise edge rules steal corner cells.
        if (c == "same")
            return neighborId is not null && neighborId.Value == selfTerrainId;
        if (c is "other" or "diff" or "edge")
            return neighborId is not null &&
                   neighborId.Value > 0 &&
                   neighborId.Value != selfTerrainId;
        return neighborKey is not null &&
               string.Equals(neighborKey, c, StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeSide(string? raw)
    {
        var s = (raw ?? "any").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(s))
            return "any";
        if (s is "*" or "wildcard")
            return "any";
        if (s is "diff" or "edge")
            return "other";
        if (s is "not_same" or "not-same" or "gap")
            return "open";
        if (s is "empty" or "void" or "oob" or "none" or "null")
            return "nothing";
        return s;
    }

    public static IReadOnlyList<string> BuiltinSideChoices { get; } =
        new[] { "same", "other", "any", "nothing", "open" };
}
