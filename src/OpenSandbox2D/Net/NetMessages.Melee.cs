using OpenSandbox2D.Combat.Melee;

namespace OpenSandbox2D.Net;

/// <summary>Compact replicated snapshot of one fighter's melee pose and consciousness state. Pure.</summary>
public readonly record struct NetMeleeState(
    byte FighterState,
    byte Move,
    byte ProgressByte,
    sbyte DirX,
    sbyte DirY,
    float Z,
    float Angle,
    byte DazeByte,
    byte EscapeByte,
    byte Flags)
{
    public const byte FlagUnconscious = 1 << 0;
    public const byte FlagGroggy = 1 << 1;
    public const byte FlagRearHold = 1 << 2;
    public const byte FlagLieDirNeg = 1 << 3;

    public bool IsUnconscious => (Flags & FlagUnconscious) != 0;
    public bool IsGroggy => (Flags & FlagGroggy) != 0;
    public bool RearHold => (Flags & FlagRearHold) != 0;
    public int LieDir => (Flags & FlagLieDirNeg) != 0 ? -1 : 1;
    public float Progress => ProgressByte / 255f;
    public float UnitDirX => DirX / 127f;
    public float UnitDirY => DirY / 127f;
    public float DazeFraction => DazeByte / 255f;
    public float EscapeFraction => EscapeByte / 255f;
    public bool IsIdleAndClear => FighterState == (byte)Combat.Melee.FighterState.Idle &&
                                  DazeByte == 0 && !IsUnconscious && !IsGroggy;

    public static NetMeleeState Empty => new(0, 0, 0, 0, 127, 0f, 0f, 0, 0, 0);

    public static NetMeleeState Capture(MeleeFighter f, Consciousness mind, DazeRules rules)
    {
        byte flags = 0;
        if (mind.IsUnconscious) flags |= FlagUnconscious;
        if (mind.IsGroggy) flags |= FlagGroggy;
        if (f.RearHold) flags |= FlagRearHold;
        if (f.LieDir < 0) flags |= FlagLieDirNeg;

        return new NetMeleeState(
            FighterState: (byte)f.State,
            Move: (byte)f.Move,
            ProgressByte: (byte)Math.Clamp((int)MathF.Round(f.Progress * 255f), 0, 255),
            DirX: (sbyte)Math.Clamp((int)MathF.Round(f.DirX * 127f), -127, 127),
            DirY: (sbyte)Math.Clamp((int)MathF.Round(f.DirY * 127f), -127, 127),
            Z: f.Z,
            Angle: f.Angle,
            DazeByte: (byte)Math.Clamp((int)MathF.Round(mind.DazeFraction(rules) * 255f), 0, 255),
            EscapeByte: (byte)Math.Clamp((int)MathF.Round(f.Escape * 255f), 0, 255),
            Flags: flags);
    }
}

/// <summary>One fighter's melee state entry inside <see cref="MeleePoseSnapshotMessage"/>.</summary>
/// <param name="ActorKey"><c>"p:&lt;netId&gt;"</c> for a player or <c>"n:&lt;npcId&gt;"</c> for an NPC.</param>
public readonly record struct MeleePoseNet(string ActorKey, NetMeleeState State);

/// <summary>
/// Periodic melee pose/consciousness update for active fighters on one map (players and host NPCs).
/// </summary>
public sealed record MeleePoseSnapshotMessage(
    int SenderNetId,
    string MapId,
    IReadOnlyList<MeleePoseNet> Entries) : NetMessage;

/// <summary>Authoritative melee interaction sent over LAN (PvP, Guest → NPC, or Host NPC → Guest).</summary>
public enum MeleeActionKind : byte
{
    Hit = 1,
    Blocked = 2,
    Grabbed = 3,
    Thrown = 4,
    Released = 5,
    BreakFree = 6,
    Swing = 7
}

/// <summary>
/// One melee contact, grapple transition, throw launch, or escape sent across LAN.
/// Actor and target keys use <c>"p:&lt;netId&gt;"</c> for players and <c>"n:&lt;npcId&gt;"</c> for NPCs.
/// </summary>
public sealed record MeleeActionMessage(
    int SenderNetId,
    string MapId,
    MeleeActionKind Kind,
    string AttackerKey,
    string TargetKey,
    byte Move,
    float X,
    float Y,
    float DirX,
    float DirY,
    float Daze = 0f,
    int Damage = 0,
    float Knockback = 0f,
    float Stagger = 0f,
    float Knockdown = 0f,
    float HitStop = 0f,
    float Trauma = 0f,
    byte Result = 0,
    bool RearHold = false) : NetMessage;
