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

    public PlayerIntent(
        int playerId,
        int moveX,
        int moveY,
        bool confirm,
        float aimX = 0f,
        float aimY = 0f,
        bool fire = false)
    {
        PlayerId = playerId;
        MoveX = moveX;
        MoveY = moveY;
        Confirm = confirm;
        AimX = aimX;
        AimY = aimY;
        Fire = fire;
    }

    public static PlayerIntent None(int playerId) => new(playerId, 0, 0, false);
}
