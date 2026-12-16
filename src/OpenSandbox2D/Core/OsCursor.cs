using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Core;

/// <summary>
/// Keeps OS cursor visibility synced with MonoGame and SDL2 on macOS DesktopGL, where Spaces /
/// fullscreen transitions can re-show the system cursor without updating Game.IsMouseVisible.
/// </summary>
public static class OsCursor
{
    private const string MacSdlLib = "libSDL2-2.0.0.dylib";
    private static bool _sdlUnavailable;

    [DllImport(MacSdlLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SDL_ShowCursor")]
    private static extern int SdlShowCursor(int toggle);

    public static void Apply(Game game, bool visible, bool forceSdl = false)
    {
        var changed = game.IsMouseVisible != visible;
        if (changed)
            game.IsMouseVisible = visible;

        if (!OperatingSystem.IsMacOS() || _sdlUnavailable)
            return;

        // Re-assert hide on macOS when changed, forced (e.g. fullscreen/activate), or when hidden.
        if (changed || forceSdl || !visible)
        {
            try
            {
                SdlShowCursor(visible ? 1 : 0);
            }
            catch (DllNotFoundException)
            {
                _sdlUnavailable = true;
            }
            catch (EntryPointNotFoundException)
            {
                _sdlUnavailable = true;
            }
        }
    }
}
