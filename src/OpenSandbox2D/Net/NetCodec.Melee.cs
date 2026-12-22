namespace OpenSandbox2D.Net;

public static partial class NetCodec
{
    private static bool TryWriteMelee(BinaryWriter w, NetMessage message)
    {
        switch (message)
        {
            case MeleePoseSnapshotMessage m:
                w.Write((byte)Tag.MeleePoseSnapshot);
                w.Write(m.SenderNetId);
                w.Write(m.MapId);
                w.Write(m.Entries.Count);
                foreach (var e in m.Entries)
                {
                    w.Write(e.ActorKey);
                    WriteMeleeState(w, e.State);
                }
                return true;

            case MeleeActionMessage m:
                w.Write((byte)Tag.MeleeAction);
                w.Write(m.SenderNetId);
                w.Write(m.MapId);
                w.Write((byte)m.Kind);
                w.Write(m.AttackerKey);
                w.Write(m.TargetKey);
                w.Write(m.Move);
                w.Write(m.X);
                w.Write(m.Y);
                w.Write(m.DirX);
                w.Write(m.DirY);
                w.Write(m.Daze);
                w.Write(m.Damage);
                w.Write(m.Knockback);
                w.Write(m.Stagger);
                w.Write(m.Knockdown);
                w.Write(m.HitStop);
                w.Write(m.Trauma);
                w.Write(m.Result);
                w.Write(m.RearHold);
                return true;

            default:
                return false;
        }
    }

    private static NetMessage? TryReadMelee(Tag tag, BinaryReader r)
    {
        switch (tag)
        {
            case Tag.MeleePoseSnapshot:
            {
                var sender = r.ReadInt32();
                var mapId = r.ReadString();
                var count = ReadCount(r);
                var list = new List<MeleePoseNet>(count);
                for (var i = 0; i < count; i++)
                    list.Add(new MeleePoseNet(r.ReadString(), ReadMeleeState(r)));
                return new MeleePoseSnapshotMessage(sender, mapId, list);
            }

            case Tag.MeleeAction:
                return new MeleeActionMessage(
                    SenderNetId: r.ReadInt32(),
                    MapId: r.ReadString(),
                    Kind: (MeleeActionKind)r.ReadByte(),
                    AttackerKey: r.ReadString(),
                    TargetKey: r.ReadString(),
                    Move: r.ReadByte(),
                    X: r.ReadSingle(),
                    Y: r.ReadSingle(),
                    DirX: r.ReadSingle(),
                    DirY: r.ReadSingle(),
                    Daze: r.ReadSingle(),
                    Damage: r.ReadInt32(),
                    Knockback: r.ReadSingle(),
                    Stagger: r.ReadSingle(),
                    Knockdown: r.ReadSingle(),
                    HitStop: r.ReadSingle(),
                    Trauma: r.ReadSingle(),
                    Result: r.ReadByte(),
                    RearHold: r.ReadBoolean());

            default:
                return null;
        }
    }

    private static void WriteMeleeState(BinaryWriter w, in NetMeleeState s)
    {
        w.Write(s.FighterState);
        w.Write(s.Move);
        w.Write(s.ProgressByte);
        w.Write(s.DirX);
        w.Write(s.DirY);
        w.Write(s.Z);
        w.Write(s.Angle);
        w.Write(s.DazeByte);
        w.Write(s.EscapeByte);
        w.Write(s.Flags);
    }

    private static NetMeleeState ReadMeleeState(BinaryReader r) => new(
        r.ReadByte(),
        r.ReadByte(),
        r.ReadByte(),
        r.ReadSByte(),
        r.ReadSByte(),
        r.ReadSingle(),
        r.ReadSingle(),
        r.ReadByte(),
        r.ReadByte(),
        r.ReadByte());
}
