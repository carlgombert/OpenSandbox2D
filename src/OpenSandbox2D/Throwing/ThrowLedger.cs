namespace OpenSandbox2D.Throwing;

/// <summary>
/// Host side of LAN grab-and-throw: who holds what right now. A thing is named by its claim key (the prop's spot,
/// the body's NPC id, or a loose object's net id) on its map, so two players reaching for the same chair are told
/// apart: the first claim wins and the second is refused. A claim ends when the thing settles, or when its holder
/// leaves the map or the game. Pure.
/// </summary>
public sealed class ThrowLedger
{
    /// <summary>One held thing.</summary>
    public readonly record struct Claim(string MapId, string ClaimKey, string ObjectId, int HolderNetId);

    private readonly Dictionary<string, Claim> _byKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _keyByObject = new(StringComparer.OrdinalIgnoreCase);

    public int Count => _byKey.Count;
    public IEnumerable<Claim> Claims => _byKey.Values;

    private static string Slot(string mapId, string claimKey) => mapId + "|" + claimKey;

    /// <summary>
    /// Claims <paramref name="claimKey"/> on <paramref name="mapId"/> for <paramref name="holderNetId"/>. True when it
    /// was free (or already this holder's); false when someone else holds it.
    /// </summary>
    public bool TryClaim(string mapId, string claimKey, string objectId, int holderNetId)
    {
        var slot = Slot(mapId, claimKey);
        if (_byKey.TryGetValue(slot, out var held) && held.HolderNetId != holderNetId)
            return false;

        // Re-lifting a loose object names it by its object id; drop any older claim that object still had.
        if (_keyByObject.TryGetValue(objectId, out var oldSlot) && !string.Equals(oldSlot, slot, StringComparison.OrdinalIgnoreCase))
            _byKey.Remove(oldSlot);
        _byKey[slot] = new Claim(mapId, claimKey, objectId, holderNetId);
        _keyByObject[objectId] = slot;
        return true;
    }

    /// <summary>Who holds <paramref name="claimKey"/> on the map, if anyone.</summary>
    public int? HolderOf(string mapId, string claimKey) =>
        _byKey.TryGetValue(Slot(mapId, claimKey), out var c) ? c.HolderNetId : null;

    /// <summary>The claim on an object, by its net id.</summary>
    public Claim? ForObject(string objectId) =>
        _keyByObject.TryGetValue(objectId, out var slot) && _byKey.TryGetValue(slot, out var c) ? c : null;

    /// <summary>The object settled, was set down or was refused: it is free again.</summary>
    public void Release(string objectId)
    {
        if (!_keyByObject.Remove(objectId, out var slot))
            return;
        if (_byKey.TryGetValue(slot, out var c) && string.Equals(c.ObjectId, objectId, StringComparison.OrdinalIgnoreCase))
            _byKey.Remove(slot);
    }

    /// <summary>
    /// Ends every claim whose holder is no longer on that map: <paramref name="holderMap"/> gives a holder's current
    /// map, or null once they left the game. Returns what was let go, for the host to put down.
    /// </summary>
    public List<Claim> ReleaseAbsent(Func<int, string?> holderMap)
    {
        var gone = new List<Claim>();
        foreach (var c in _byKey.Values)
        {
            var map = holderMap(c.HolderNetId);
            if (map is null || !string.Equals(map, c.MapId, StringComparison.OrdinalIgnoreCase))
                gone.Add(c);
        }
        foreach (var c in gone)
            Release(c.ObjectId);
        return gone;
    }

    public void Clear()
    {
        _byKey.Clear();
        _keyByObject.Clear();
    }
}
