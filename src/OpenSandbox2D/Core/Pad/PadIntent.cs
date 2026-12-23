namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// One frame of gamepad input already translated into intent fields. <see cref="PlayerInput"/> merges it
/// with keyboard and mouse; the host reads <see cref="Pause"/>, the cursor and aim sticks itself.
/// A default instance means "no pad input".
/// </summary>
public struct PadIntent
{
    public int MoveX;
    public int MoveY;
    public bool Confirm;
    public bool Cancel;
    /// <summary>Start: behaves like Esc (may open the pause menu). <see cref="Cancel"/> never does.</summary>
    public bool Pause;
    public bool Fire;
    public bool Click;
    public bool Undo;
    public bool Hold;
    public bool Reload;
    public bool InventoryToggle;
    public bool MapToggle;
    public bool JournalToggle;
    public bool MenuTab;
    public int HotbarScroll;
    public int NavX;
    public int NavY;
    public bool Sprint;
    public bool Surrender;
    public bool InteractHeld;
    public bool QuickMelee;
    public bool Scoreboard;
    public bool DecorToggle;
    public bool DecorRotate;
    public bool DecorRemove;
    public bool Drop;
    public bool LoadoutSwap;
    public bool ActivateStreak;
    public bool QuickMove;
    public bool Hit;
    public bool Double;

    /// <summary>Shaped menu-cursor stick (cursor mode), -1..1.</summary>
    public float CursorX;
    public float CursorY;
    /// <summary>Shaped aim stick (play mode), -1..1.</summary>
    public float AimX;
    public float AimY;
    /// <summary>Shaped walking stick (play mode), -1..1, for aim-follows-move.</summary>
    public float WalkX;
    public float WalkY;

    /// <summary>The player touched the pad this frame (button down or stick pushed).</summary>
    public bool Activity;
}
