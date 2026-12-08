namespace FreeTown.Core;

/// <summary>Per-player intent. Simulation never reads devices directly.</summary>
public readonly struct PlayerIntent
{
    public int PlayerId { get; }
    public int MoveX { get; }
    public int MoveY { get; }
    public bool Confirm { get; }
    public float AimX { get; }
    public float AimY { get; }
    public bool Fire { get; }
    /// <summary>1–9 selects weapon or furniture slot; 0 means no change.</summary>
    public int WeaponSlot { get; }
    public bool DecorToggle { get; }
    public bool DecorRotate { get; }
    public bool DecorRemove { get; }
    /// <summary>Hit / secondary action (blackjack).</summary>
    public bool Hit { get; }
    public bool InventoryToggle { get; }
    public int InventoryScroll { get; }
    /// <summary>Toggle roulette table (bar).</summary>
    public bool RouletteToggle { get; }
    /// <summary>Toggle slot machine (bar).</summary>
    public bool SlotsToggle { get; }

    public PlayerIntent(
        int playerId,
        int moveX,
        int moveY,
        bool confirm,
        float aimX = 0f,
        float aimY = 0f,
        bool fire = false,
        int weaponSlot = 0,
        bool decorToggle = false,
        bool decorRotate = false,
        bool decorRemove = false,
        bool hit = false,
        bool inventoryToggle = false,
        int inventoryScroll = 0,
        bool rouletteToggle = false,
        bool slotsToggle = false)
    {
        PlayerId = playerId;
        MoveX = moveX;
        MoveY = moveY;
        Confirm = confirm;
        AimX = aimX;
        AimY = aimY;
        Fire = fire;
        WeaponSlot = weaponSlot;
        DecorToggle = decorToggle;
        DecorRotate = decorRotate;
        DecorRemove = decorRemove;
        Hit = hit;
        InventoryToggle = inventoryToggle;
        InventoryScroll = inventoryScroll;
        RouletteToggle = rouletteToggle;
        SlotsToggle = slotsToggle;
    }

    public static PlayerIntent None(int playerId) => new(playerId, 0, 0, false);
}
