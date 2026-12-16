using OpenSandbox2D.Core;

namespace OpenSandbox2D.Tests;

public class PointerMapTests
{
    [Fact]
    public void TryClientToVirtual_OneToOneWindow_MapsCornersAndCenter()
    {
        // Standard 3x window: 1440x810 matches 480x270 exactly with no letterbox.
        Assert.True(PointerMap.TryClientToVirtual(720, 405, 1440, 810, 1440, 810, 480, 270, out var cx, out var cy, out var inside));
        Assert.True(inside);
        Assert.Equal(240f, cx, 0.01f);
        Assert.Equal(135f, cy, 0.01f);

        Assert.True(PointerMap.TryClientToVirtual(0, 0, 1440, 810, 1440, 810, 480, 270, out var lx, out var ly, out _));
        Assert.Equal(0f, lx, 0.01f);
        Assert.Equal(0f, ly, 0.01f);
    }

    [Fact]
    public void TryClientToVirtual_RetinaOrResizedClientBounds_ScalesToBackBufferBeforeLetterbox()
    {
        // Window client bounds are 1512x982 (macOS Retina logical points), backbuffer is 3024x1964 (2x).
        // Letterbox inside 3024x1964: scale = min(3024/480=6, 1964/270=7) = 6 -> 2880x1620 at (72, 172).
        // Center of client bounds (756, 491) must still map to exact virtual center (240, 135).
        Assert.True(PointerMap.TryClientToVirtual(756, 491, 1512, 982, 3024, 1964, 480, 270, out var cx, out var cy, out var inside));
        Assert.True(inside);
        Assert.Equal(240f, cx, 0.01f);
        Assert.Equal(135f, cy, 0.01f);

        // Top-left of the letterbox in client coordinates: (72/2=36, 172/2=86) -> virtual (0, 0).
        Assert.True(PointerMap.TryClientToVirtual(36, 86, 1512, 982, 3024, 1964, 480, 270, out var tx, out var ty, out _));
        Assert.Equal(0f, tx, 0.01f);
        Assert.Equal(0f, ty, 0.01f);

        // Inside the black left letterbox bar (client x = 10 -> backbuffer x = 20 < 72).
        Assert.False(PointerMap.TryClientToVirtual(10, 491, 1512, 982, 3024, 1964, 480, 270, out _, out _, out var inBar));
        Assert.False(inBar);
    }

    [Fact]
    public void ShouldShowOsCursor_HiddenDuringActivePlay_ShownOnlyForClickableUiOrUnfocused()
    {
        // Normal free-roam gameplay (and fishing/sleeping/non-dialogue cutscenes): OS cursor hidden!
        Assert.False(PointerMap.ShouldShowOsCursor(
            windowActive: true, frontEndOpen: false, consoleOpen: false, dialogueActive: false,
            bagOpen: false, wardrobeOpen: false, inWorld: true, worldClickableUiOpen: false));

        // Clickable UIs show the OS cursor:
        Assert.True(PointerMap.ShouldShowOsCursor(true, true, false, false, false, false, true, false));   // Pause / Title
        Assert.True(PointerMap.ShouldShowOsCursor(true, false, true, false, false, false, true, false));   // Console
        Assert.True(PointerMap.ShouldShowOsCursor(true, false, false, true, false, false, true, false));   // Dialogue
        Assert.True(PointerMap.ShouldShowOsCursor(true, false, false, false, true, false, true, false));   // Bag
        Assert.True(PointerMap.ShouldShowOsCursor(true, false, false, false, false, true, true, false));   // Wardrobe
        Assert.True(PointerMap.ShouldShowOsCursor(true, false, false, false, false, false, true, true));   // Shop/Casino/Decor
        Assert.True(PointerMap.ShouldShowOsCursor(true, false, false, false, false, false, false, false)); // Non-world scene
        Assert.True(PointerMap.ShouldShowOsCursor(false, false, false, false, false, false, true, false)); // Unfocused window
    }
}
