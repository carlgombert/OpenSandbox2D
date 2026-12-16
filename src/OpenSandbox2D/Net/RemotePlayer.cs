using OpenSandbox2D.Combat;

namespace OpenSandbox2D.Net;

/// <summary>
/// Another player as this machine sees them: the last state their owner sent, plus a smoothed draw
/// position so 20 Hz updates read as walking, not hopping. Pure.
/// </summary>
public sealed class RemotePlayer
{
    /// <summary>Further than this in one update is a door or a respawn: jump, don't glide.</summary>
    private const float SnapDistance = 48f;
    private const float FollowRate = 18f;

    public RemotePlayer(int netId, NetLook look)
    {
        NetId = netId;
        Look = look;
    }

    public int NetId { get; }
    public int SimId => NetProtocol.SimIdFor(NetId);
    public NetLook Look { get; set; }
    public bool LookDirty { get; set; } = true;
    public PlayerStateMessage? State { get; private set; }
    public float X { get; private set; }
    public float Y { get; private set; }
    public string MapId => State?.MapId ?? "";
    public bool HasState => State is not null;
    /// <summary>The limbs their owner reports missing, for the damaged sheet and corpse.</summary>
    public BodyDamageState Damage { get; } = new();
    public string BodyId => $"__remote{NetId}";

    public void Apply(PlayerStateMessage state)
    {
        var jump = State is null ||
                   !string.Equals(State.MapId, state.MapId, StringComparison.OrdinalIgnoreCase) ||
                   MathF.Abs(state.X - X) > SnapDistance ||
                   MathF.Abs(state.Y - Y) > SnapDistance;
        State = state;
        Damage.SetSeveredLimbs((DismemberedParts)state.Severed);
        if (jump)
        {
            X = state.X;
            Y = state.Y;
        }
    }

    public void Update(float dt)
    {
        if (State is not { } s)
            return;
        var k = 1f - MathF.Exp(-FollowRate * dt);
        X += (s.X - X) * k;
        Y += (s.Y - Y) * k;
    }
}
