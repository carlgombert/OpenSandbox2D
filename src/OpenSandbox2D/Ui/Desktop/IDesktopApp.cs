using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Core;

namespace OpenSandbox2D.Ui.Desktop;

/// <summary>
/// Contract for any application running inside <see cref="Scenes.DesktopScene"/>.
/// New apps (email, directory, utilities, games) implement this interface and register with the desktop.
/// </summary>
public interface IDesktopApp
{
    string Id { get; }
    string TitleEn { get; }
    string ShortLabelEn { get; }
    string IconKind { get; }
    Rectangle DefaultBounds { get; }

    void OnOpen();
    void Update(in PlayerIntent intent, Rectangle client, float dt);
    void DrawPixels(SpriteBatch sb, OsChrome chrome, Rectangle client);
    void DrawText(in UiText text, OsChrome chrome, Rectangle client);
}

/// <summary>Window wrapper state managed by <see cref="Scenes.DesktopScene"/>.</summary>
public sealed class DesktopWindow
{
    public IDesktopApp App { get; }
    public Rectangle Bounds { get; set; }
    public bool IsOpen { get; set; }
    public bool IsMinimized { get; set; }

    public DesktopWindow(IDesktopApp app)
    {
        App = app;
        Bounds = app.DefaultBounds;
    }
}

/// <summary>
/// An app that takes over the whole screen while it is the top window: it draws its own look instead of the
/// desktop's window frame and taskbar (the owner's office software). It asks the desktop to close it or to log off.
/// </summary>
public interface IFullScreenDesktopApp : IDesktopApp
{
    /// <summary>Set by the app to go back to the desktop; the desktop clears it after closing the window.</summary>
    bool WantsClose { get; set; }

    /// <summary>Set by the app to log off the computer altogether (back to the world).</summary>
    bool WantsLogOff { get; set; }
}
