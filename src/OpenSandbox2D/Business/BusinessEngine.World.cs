using OpenSandbox2D.World;

namespace OpenSandbox2D.Business;

/// <summary>Owner-only office doors and project props on the live shop floor.</summary>
public sealed partial class BusinessEngine
{
    /// <summary>
    /// Executive office doors that physically exist right now on <paramref name="mapId"/>. They appear only while
    /// someone holds &gt;50% of the business (and to co-op friends only when the owner allows visitors).
    /// </summary>
    public IReadOnlyList<ActiveOfficeDoor> GetActiveOfficeDoors(string mapId, int viewerPlayerId)
    {
        if (string.IsNullOrWhiteSpace(mapId))
            return Array.Empty<ActiveOfficeDoor>();

        var result = new List<ActiveOfficeDoor>();

        foreach (var def in _config.Companies)
        {
            if (def.IsRegional || string.IsNullOrWhiteSpace(def.OfficeMapId))
                continue;
            if (!_ops.TryGetValue(def.Ticker, out var ops) || ops.OwnerPlayerId is not { } ownerId)
                continue;
            if (ownerId != viewerPlayerId && !ops.AllowCoopVisitors)
                continue;

            var label = $"{_market.Config.Stock(def.Ticker)?.DisplayShortName ?? def.Ticker} Office";

            if (def.SourceMapId is not null &&
                string.Equals(def.SourceMapId, mapId, StringComparison.OrdinalIgnoreCase) &&
                def.DoorTileX > 0 && def.DoorTileY > 0)
            {
                result.Add(new ActiveOfficeDoor(def.Ticker, def.SourceMapId, def.DoorTileX, def.DoorTileY,
                    def.OfficeMapId, def.OfficeSpawnX, def.OfficeSpawnY, label, IsRegionalHub: false));
            }

            if (def.SecondarySourceMapId is not null &&
                string.Equals(def.SecondarySourceMapId, mapId, StringComparison.OrdinalIgnoreCase) &&
                def.SecondaryDoorX > 0 && def.SecondaryDoorY > 0)
            {
                result.Add(new ActiveOfficeDoor(def.Ticker, def.SecondarySourceMapId, def.SecondaryDoorX, def.SecondaryDoorY,
                    def.OfficeMapId, def.OfficeSpawnX, def.OfficeSpawnY, label, IsRegionalHub: false));
            }
        }

        var regionalVisible = _ops.Values.Any(o =>
            o.OwnerPlayerId is { } owner && IsRegionalTicker(o.Ticker) && (owner == viewerPlayerId || o.AllowCoopVisitors));

        if (regionalVisible)
        {
            if (string.Equals(mapId, "interior_admin", StringComparison.OrdinalIgnoreCase))
                result.Add(new ActiveOfficeDoor("HOLDINGS", "interior_admin", 17, 2,
                    RegionalHoldingsMapId, 7, 8, "Regional Holdings Suite", IsRegionalHub: true));
            else if (string.Equals(mapId, "interior_moscow_registry", StringComparison.OrdinalIgnoreCase))
                result.Add(new ActiveOfficeDoor("HOLDINGS", "interior_moscow_registry", 35, 2,
                    RegionalHoldingsMapId, 7, 8, "Regional Holdings Suite", IsRegionalHub: true));
        }

        return result;
    }

    /// <summary>Changes whenever office doors or built projects change on <paramref name="mapId"/>.</summary>
    public string WorldPropsSignature(string mapId, int viewerPlayerId)
    {
        var parts = GetActiveOfficeDoors(mapId, viewerPlayerId)
            .Select(d => $"door:{d.Ticker}:{d.DoorX},{d.DoorY}")
            .ToList();
        foreach (var ops in _ops.Values)
        {
            foreach (var upId in ops.BoughtUpgradeIds)
            {
                if (_config.Upgrade(upId) is { } up &&
                    up.WorldProps.Any(p => string.Equals(p.MapId, mapId, StringComparison.OrdinalIgnoreCase)))
                    parts.Add($"up:{upId}");
            }
        }

        parts.Sort(StringComparer.Ordinal);
        return string.Join("|", parts);
    }

    /// <summary>Adds owner-only office doors and built project props to <paramref name="baseObjects"/>.</summary>
    public IReadOnlyList<MapProp> ApplyWorldProps(string mapId, IReadOnlyList<MapProp> baseObjects, int viewerPlayerId)
    {
        var doors = GetActiveOfficeDoors(mapId, viewerPlayerId);
        var activeProps = new List<BusinessWorldProp>();
        foreach (var ops in _ops.Values)
        {
            foreach (var upId in ops.BoughtUpgradeIds)
            {
                if (_config.Upgrade(upId) is not { } up)
                    continue;
                activeProps.AddRange(up.WorldProps.Where(wp => string.Equals(wp.MapId, mapId, StringComparison.OrdinalIgnoreCase)));
            }
        }

        if (doors.Count == 0 && activeProps.Count == 0)
            return baseObjects;

        var result = new List<MapProp>(baseObjects.Count + doors.Count + activeProps.Count);
        foreach (var p in baseObjects)
        {
            var swap = activeProps.FirstOrDefault(wp =>
                wp.SwapTarget is not null &&
                string.Equals(wp.SwapTarget, p.PropId, StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(p.X - (wp.X * 16f + 8f)) <= 12f &&
                Math.Abs(p.Y - (wp.Y * 16f + 15f)) <= 12f);

            result.Add(swap is null
                ? p
                : new MapProp(swap.PropId, p.X, p.Y, swap.Solid, p.Rotation, p.Readable, p.TextRu, p.TextEn)
                {
                    Flat = p.Flat,
                    FlipX = p.FlipX
                });
        }

        foreach (var d in doors)
            result.Add(new MapProp("office_exec_door", d.DoorX * 16f + 8f, d.DoorY * 16f + 15f, solid: false, readable: true, textEn: d.LabelEn));

        foreach (var wp in activeProps.Where(wp => wp.SwapTarget is null))
            result.Add(new MapProp(wp.PropId, wp.X * 16f + 8f, wp.Y * 16f + 15f, wp.Solid));

        return result;
    }
}
