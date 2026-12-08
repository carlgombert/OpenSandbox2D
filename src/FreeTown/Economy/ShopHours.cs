using FreeTown.Entities;
using FreeTown.NpcAi;

namespace FreeTown.Economy;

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

    public static bool IsOpen(ShopDef shop, float hour, Npc? owner)
    {
        if (shop.HasHours && !HourInRange(hour, shop.OpenHour, shop.CloseHour))
            return false;

        if (string.IsNullOrWhiteSpace(shop.OwnerId))
            return true;

        if (owner is null || owner.IsDead)
            return false;
        if (owner.Activity != NpcActivity.Work)
            return false;
        if (!string.Equals(owner.MapId, shop.MapId, StringComparison.OrdinalIgnoreCase))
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
