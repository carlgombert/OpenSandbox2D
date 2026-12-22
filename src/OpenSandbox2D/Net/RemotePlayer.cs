using OpenSandbox2D.Combat;
using OpenSandbox2D.Combat.Melee;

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
    /// <summary>Mirrored health for melee targeting (updated from <see cref="PlayerStateMessage"/>).</summary>
    public Health Health { get; } = new(Entities.Player.DefaultMaxHealth);
    /// <summary>Mirrored consciousness for melee targeting and police arrest checks.</summary>
    public Consciousness Consciousness { get; } = new();
    /// <summary>Latest replicated melee pose state sent by this player's owner.</summary>
    public NetMeleeState Melee { get; set; } = NetMeleeState.Empty;
    public bool IsUnconscious => Melee.IsUnconscious || Consciousness.IsUnconscious;
    public string BodyId => $"__remote{NetId}";
    public string MeleeKey => $"p:{NetId}";

    public void Apply(PlayerStateMessage state)
    {
        var jump = State is null ||
                   !string.Equals(State.MapId, state.MapId, StringComparison.OrdinalIgnoreCase) ||
                   MathF.Abs(state.X - X) > SnapDistance ||
                   MathF.Abs(state.Y - Y) > SnapDistance;
        State = state;
        Health.Set(state.Health);
        Damage.SetSeveredLimbs((DismemberedParts)state.Severed);
        if (state.Health <= 0)
        {
            Melee = NetMeleeState.Empty;
            Consciousness.Reset();
        }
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
