using OpenSandbox2D.Core;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Ui;

/// <summary>One frame of pointer and menu keys, in virtual pixels, for hit-testing HUD widgets.</summary>
public readonly record struct UiInput(
    float X,
    float Y,
    bool Active,
    bool Click,
    bool RightClick,
    int Wheel,
    int NavX,
    int NavY,
    bool Confirm,
    bool Cancel,
    bool MouseDown = false)
{
    public static UiInput From(in PlayerIntent i) =>
        new(i.PointerX, i.PointerY, i.PointerActive, i.Click, i.Undo, i.HotbarScroll, i.NavX, i.NavY, i.Confirm, i.Cancel);

    public bool Over(Rectangle r) => Active && r.Contains((int)MathF.Floor(X), (int)MathF.Floor(Y));

    public bool Clicked(Rectangle r) => Click && Over(r);
}
