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
