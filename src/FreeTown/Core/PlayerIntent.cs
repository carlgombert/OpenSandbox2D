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
    /// <summary>1–3 selects weapon slot; 0 means no change.</summary>
    public int WeaponSlot { get; }

    public PlayerIntent(
        int playerId,
        int moveX,
        int moveY,
        bool confirm,
        float aimX = 0f,
        float aimY = 0f,
        bool fire = false,
        int weaponSlot = 0)
    {
        PlayerId = playerId;
        MoveX = moveX;
        MoveY = moveY;
        Confirm = confirm;
        AimX = aimX;
        AimY = aimY;
        Fire = fire;
        WeaponSlot = weaponSlot;
    }

    public static PlayerIntent None(int playerId) => new(playerId, 0, 0, false);
}
