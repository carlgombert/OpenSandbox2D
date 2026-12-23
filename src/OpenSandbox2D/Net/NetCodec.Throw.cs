namespace OpenSandbox2D.Net;

/// <summary>Grab-and-throw LAN messages (tags 59–63).</summary>
public static partial class NetCodec
{
    private static bool TryWriteThrow(BinaryWriter w, NetMessage message)
    {
        switch (message)
        {
            case ThrowHoldMessage m:
                w.Write((byte)Tag.ThrowHold);
                w.Write(m.SenderNetId);
                w.Write(m.MapId);
                w.Write(m.ObjectId);
                w.Write(m.ClaimKey);
                w.Write(m.Source);
                w.Write(m.Key);
                w.Write(m.DefId);
                w.Write(m.Variant);
                w.Write(m.Count);
                w.Write(m.X);
                w.Write(m.Y);
                w.Write(m.HolderNpcId);
                return true;

            case ThrowLaunchMessage m:
                w.Write((byte)Tag.ThrowLaunch);
                w.Write(m.SenderNetId);
                w.Write(m.MapId);
                w.Write(m.ObjectId);
                w.Write(m.X);
                w.Write(m.Y);
                w.Write(m.Z);
                w.Write(m.Vx);
                w.Write(m.Vy);
                w.Write(m.Vz);
                w.Write(m.Spin);
                return true;

            case ThrowSettleMessage m:
                w.Write((byte)Tag.ThrowSettle);
                w.Write(m.SenderNetId);
                w.Write(m.MapId);
                w.Write(m.ObjectId);
                w.Write((byte)m.Kind);
                w.Write(m.Source);
                w.Write(m.Key);
                w.Write(m.DefId);
                w.Write(m.Variant);
                w.Write(m.X);
                w.Write(m.Y);
                return true;

            case ThrowDeniedMessage m:
                w.Write((byte)Tag.ThrowDenied);
                w.Write(m.MapId);
                w.Write(m.ObjectId);
                return true;

            case ThrowHitMessage m:
                w.Write((byte)Tag.ThrowHit);
                w.Write(m.SenderNetId);
                w.Write(m.MapId);
                w.Write(m.NpcId);
                w.Write(m.Damage);
                w.Write(m.Knockback);
                w.Write(m.Knockdown);
                w.Write(m.DirX);
                w.Write(m.DirY);
                return true;
        }
        return false;
    }

    private static NetMessage? TryReadThrow(Tag tag, BinaryReader r)
    {
        switch (tag)
        {
            case Tag.ThrowHold:
                return new ThrowHoldMessage(
                    r.ReadInt32(), r.ReadString(), r.ReadString(), r.ReadString(), r.ReadByte(), r.ReadString(),
                    r.ReadString(), r.ReadString(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadString());
            case Tag.ThrowLaunch:
                return new ThrowLaunchMessage(
                    r.ReadInt32(), r.ReadString(), r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
                    r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            case Tag.ThrowSettle:
            {
                var sender = r.ReadInt32();
                var map = r.ReadString();
                var obj = r.ReadString();
                var kindByte = r.ReadByte();
                if (kindByte > (byte)ThrowSettleKind.Broke)
                    throw new InvalidDataException($"Bad throw settle kind {kindByte}");
                return new ThrowSettleMessage(sender, map, obj, (ThrowSettleKind)kindByte, r.ReadByte(), r.ReadString(),
                    r.ReadString(), r.ReadString(), r.ReadSingle(), r.ReadSingle());
            }
            case Tag.ThrowDenied:
                return new ThrowDeniedMessage(r.ReadString(), r.ReadString());
            case Tag.ThrowHit:
                return new ThrowHitMessage(
                    r.ReadInt32(), r.ReadString(), r.ReadString(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(),
                    r.ReadSingle(), r.ReadSingle());
        }
        return null;
    }
}
