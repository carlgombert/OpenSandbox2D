namespace OpenSandbox2D.Core;

/// <summary>
/// Pure-C# coordinate mapping between SDL window client coordinates, the backbuffer letterbox
/// rectangle, and virtual 480×270 pixels, plus OS cursor visibility policy. No MonoGame types.
/// </summary>
public static class PointerMap
{
    public readonly record struct Rect(int X, int Y, int Width, int Height);

    /// <summary>Pixel-perfect integer-scaled letterbox destination inside the backbuffer.</summary>
    public static Rect Letterbox(int backWidth, int backHeight, int virtualWidth, int virtualHeight)
    {
        var scale = Math.Max(1, Math.Min(backWidth / virtualWidth, backHeight / virtualHeight));
        var w = virtualWidth * scale;
        var h = virtualHeight * scale;
        var x = (backWidth - w) / 2;
        var y = (backHeight - h) / 2;
        return new Rect(x, y, w, h);
    }

    /// <summary>
    /// Converts a mouse position in window client space (<paramref name="clientWidth"/>×<paramref name="clientHeight"/>)
    /// into virtual render-target pixels (<paramref name="virtualWidth"/>×<paramref name="virtualHeight"/>).
    /// Handles Retina/HiDPI scaling, macOS fullscreen/notch bounds, and window resizes where client
    /// dimensions differ from backbuffer dimensions.
    /// Returns true when the pointer lies inside the letterboxed game image.
    /// </summary>
    public static bool TryClientToVirtual(
        int mouseX,
        int mouseY,
        int clientWidth,
        int clientHeight,
        int backWidth,
        int backHeight,
        int virtualWidth,
        int virtualHeight,
        out float vx,
        out float vy,
        out bool insideDest)
    {
        var dest = Letterbox(backWidth, backHeight, virtualWidth, virtualHeight);
        if (dest.Width <= 0 || dest.Height <= 0)
        {
            vx = 0f;
            vy = 0f;
            insideDest = false;
            return false;
        }

        // MouseState.X/Y are in Window.ClientBounds coordinates; BackBuffer/dest are in drawable pixels.
        var bx = clientWidth > 0 ? mouseX * (backWidth / (float)clientWidth) : mouseX;
        var by = clientHeight > 0 ? mouseY * (backHeight / (float)clientHeight) : mouseY;

        insideDest = bx >= dest.X && bx < dest.X + dest.Width &&
                     by >= dest.Y && by < dest.Y + dest.Height;

        vx = (bx - dest.X) * (virtualWidth / (float)dest.Width);
        vy = (by - dest.Y) * (virtualHeight / (float)dest.Height);
        return insideDest;
    }

    /// <summary>
    /// True only when the OS mouse pointer should be visible: unfocused window, or any clickable
    /// menu/UI/overlay is open. Hidden during active free-roam gameplay, fishing, sleeping, and
    /// non-dialogue cutscenes where the in-game crosshair functions as the pointer.
    /// </summary>
    public static bool ShouldShowOsCursor(
        bool windowActive,
        bool frontEndOpen,
        bool consoleOpen,
        bool dialogueActive,
        bool bagOpen,
        bool wardrobeOpen,
        bool inWorld,
        bool worldClickableUiOpen)
    {
        if (!windowActive)
            return true;
        if (frontEndOpen || consoleOpen || dialogueActive || bagOpen || wardrobeOpen)
            return true;
        if (!inWorld)
            return true;
        return worldClickableUiOpen;
    }
}
