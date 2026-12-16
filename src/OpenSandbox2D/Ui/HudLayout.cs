using OpenSandbox2D.Economy;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Ui;

/// <summary>Where HUD pieces sit on the 480×270 screen. Shared by the pixel and text passes.</summary>
public static class HudLayout
{
    public const int W = Game1.VirtualWidth;
    public const int H = Game1.VirtualHeight;

    public const int HotbarY = 244;
    public const int HotbarWidth = Inventory.HotbarSize * UiPainter.SlotPitch - 2;
    public const int HotbarX = (W - HotbarWidth) / 2;

    // text sizes in virtual pixels
    public const float Title = 9f;
    public const float Body = 7f;
    public const float Small = 6f;
    public const float Tiny = 5f;

    public static Rectangle HotbarSlot(int i) =>
        new(HotbarX + i * UiPainter.SlotPitch, HotbarY, UiPainter.Slot, UiPainter.Slot);

    public static Rectangle HotbarPlate => new(HotbarX - 5, HotbarY - 5, HotbarWidth + 10, UiPainter.Slot + 10);

    public static Rectangle StatusPlate => new(4, 4, 66, 30);

    /// <summary>Centre line for text above the hotbar (selected item name).</summary>
    public const int ItemNameY = HotbarY - 17;

    public const int PromptY = HotbarY - 36;
}

public static class HudFormat
{
    /// <summary>"14:30" style clock, minutes rounded down to tens.</summary>
    public static string Clock(float hour)
    {
        var h = (int)MathF.Floor(hour) % 24;
        var m = (int)((hour - MathF.Floor(hour)) * 60f) / 10 * 10;
        return $"{h:00}:{m:00}";
    }

    public static bool IsNight(float hour) => hour < 6f || hour >= 20f;

    public static string PromptVerb(HudPrompt prompt) => prompt switch
    {
        HudPrompt.Talk => "Talk to",
        HudPrompt.Enter => "Go to",
        HudPrompt.Read => "Read",
        HudPrompt.Play => "Play",
        HudPrompt.Train => "Tickets at",
        HudPrompt.Sleep => "Sleep in",
        HudPrompt.Buy => "Buy at",
        HudPrompt.Fish => "Fish",
        HudPrompt.Work => "Work at",
        HudPrompt.Watch => "Watch",
        HudPrompt.Sell => "Sell fish at",
        _ => ""
    };
}
