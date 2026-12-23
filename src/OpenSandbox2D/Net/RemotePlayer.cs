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
    /// <summary>Limbs their owner reported lost since <see cref="TakeBodyNews"/> last ran: they fly off here.</summary>
    public DismemberedParts PendingSevered { get; private set; }
    /// <summary>They died since <see cref="TakeBodyNews"/> last ran: their body falls here.</summary>
    public bool PendingDied { get; private set; }

    /// <summary>What happened to their body since the last call, cleared for the next.</summary>
    public (DismemberedParts Severed, bool Died) TakeBodyNews()
    {
        var news = (PendingSevered, PendingDied);
        PendingSevered = DismemberedParts.None;
        PendingDied = false;
        return news;
    }

    public void Apply(PlayerStateMessage state)
    {
        var jump = State is null ||
                   !string.Equals(State.MapId, state.MapId, StringComparison.OrdinalIgnoreCase) ||
                   MathF.Abs(state.X - X) > SnapDistance ||
                   MathF.Abs(state.Y - Y) > SnapDistance;
        var previous = State;
        State = state;
        Health.Set(state.Health);
        var severed = (DismemberedParts)state.Severed;
        if (previous is not null)
        {
            if (previous.Health <= 0 && state.Health > 0)
            {
                Damage.Reset();   // back up whole: the wounds seen on the last life go with it
                PendingSevered = DismemberedParts.None;
                PendingDied = false;
            }
            else
            {
                PendingSevered |= severed & ~Damage.Severed;
                if (previous.Health > 0 && state.Health <= 0)
                    PendingDied = true;
            }
        }
        Damage.SetSeveredAll(severed);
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
