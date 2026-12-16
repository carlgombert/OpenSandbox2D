using OpenSandbox2D.Entities;
using OpenSandbox2D.Looks;
using OpenSandbox2D.NpcAi;

namespace OpenSandbox2D.Economy;

public static class ShopHours
{
    public static bool HourInRange(float hour, float open, float close)
    {
        hour = Normalize(hour);
        open = Normalize(open);
        close = Normalize(close);
        if (open == close)
            return true;
        if (open < close)
            return hour >= open && hour < close;
        return hour >= open || hour < close;
    }

    public static bool IsOpen(ShopDef shop, float hour, Npc? owner) =>
        IsOpen(shop.HasHours ? shop.OpenHour : null, shop.HasHours ? shop.CloseHour : null, shop.OwnerId, shop.MapId, hour, owner);

    /// <summary>The barber or clothes shop: open hours, and its owner alive and at work in the shop.</summary>
    public static bool IsOpen(LookShopDef shop, float hour, Npc? owner) =>
        IsOpen(shop.OpenHour, shop.CloseHour, shop.OwnerId, shop.MapId, hour, owner);

    private static bool IsOpen(float? open, float? close, string? ownerId, string mapId, float hour, Npc? owner)
    {
        if (open is { } o && close is { } c && !HourInRange(hour, o, c))
            return false;

        if (string.IsNullOrWhiteSpace(ownerId))
            return true;

        if (owner is null || owner.IsDead)
            return false;
        if (owner.Activity != NpcActivity.Work)
            return false;
        if (!string.Equals(owner.MapId, mapId, StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    private static float Normalize(float hour)
    {
        hour %= 24f;
        if (hour < 0f)
            hour += 24f;
        return hour;
    }
}
