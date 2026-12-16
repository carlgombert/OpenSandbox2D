namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Per-map tile reservation registry so fighting or socializing NPCs don't stack on the exact
/// same cover crate, flank corner, or POI slot. Pure C#.
/// </summary>
public sealed class TacticalReservations
{
    private readonly Dictionary<(string MapId, int X, int Y), string> _claims = new();

    public void Clear() => _claims.Clear();

    public bool IsClaimedByOther(string mapId, int tx, int ty, string npcId)
    {
        var key = (mapId.ToLowerInvariant(), tx, ty);
        return _claims.TryGetValue(key, out var owner) &&
               !string.Equals(owner, npcId, StringComparison.OrdinalIgnoreCase);
    }

    public void Claim(string mapId, int tx, int ty, string npcId)
    {
        _claims[(mapId.ToLowerInvariant(), tx, ty)] = npcId;
    }

    public void ReleaseAllFor(string npcId)
    {
        List<(string, int, int)>? remove = null;
        foreach (var (k, v) in _claims)
        {
            if (string.Equals(v, npcId, StringComparison.OrdinalIgnoreCase))
            {
                remove ??= new List<(string, int, int)>(2);
                remove.Add(k);
            }
        }

        if (remove is not null)
        {
            for (var i = 0; i < remove.Count; i++)
                _claims.Remove(remove[i]);
        }
    }
}
