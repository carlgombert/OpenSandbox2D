namespace OpenSandbox2D.Net;

/// <summary>Battle Royale messages (tags 28–33).</summary>
public static partial class NetCodec
{
    private static bool TryWriteRoyale(BinaryWriter w, NetMessage message)
    {
        switch (message)
        {
            case RoyaleLandingMessage m:
                w.Write((byte)Tag.RoyaleLanding);
                w.Write(m.NetId);
                w.Write(m.X);
                w.Write(m.Y);
                return true;
            case RoyaleRequestMessage m:
                w.Write((byte)Tag.RoyaleRequest);
                w.Write(m.NetId);
                w.Write((byte)m.Kind);
                w.Write(m.Id);
                w.Write(m.Text);
                return true;
            case RoyaleGrantMessage m:
                w.Write((byte)Tag.RoyaleGrant);
                w.Write(m.LootId);
                w.Write(m.ItemId);
                w.Write(m.Count);
                w.Write(m.Loaded);
                return true;
            case RoyaleDropMessage m:
                w.Write((byte)Tag.RoyaleDrop);
                w.Write(m.NetId);
                w.Write(m.X);
                w.Write(m.Y);
                w.Write(m.DirX);
                w.Write(m.DirY);
                w.Write(m.Spill);
                w.Write(m.Items.Count);
                foreach (var i in m.Items)
                {
                    w.Write(i.ItemId);
                    w.Write(i.Count);
                    w.Write(i.Loaded);
                }
                return true;
            case RoyaleWorldOpMessage m:
                w.Write((byte)Tag.RoyaleWorldOp);
                w.Write((byte)m.Kind);
                w.Write(m.Id);
                w.Write(m.ItemId);
                w.Write(m.Count);
                w.Write(m.X);
                w.Write(m.Y);
                w.Write(m.Loaded);
                w.Write(m.Vx);
                w.Write(m.Vy);
                w.Write(m.Vz);
                return true;
            case RoyaleStormMessage m:
                w.Write((byte)Tag.RoyaleStorm);
                w.Write(m.Phase);
                w.Write(m.Shrinking);
                w.Write(m.Timer);
                w.Write(m.CenterX);
                w.Write(m.CenterY);
                w.Write(m.Radius);
                w.Write(m.NextX);
                w.Write(m.NextY);
                w.Write(m.NextRadius);
                return true;
        }
        return false;
    }

    private static NetMessage? TryReadRoyale(Tag tag, BinaryReader r)
    {
        switch (tag)
        {
            case Tag.RoyaleLanding:
                return new RoyaleLandingMessage(r.ReadInt32(), r.ReadSingle(), r.ReadSingle());
            case Tag.RoyaleRequest:
            {
                int netId = r.ReadInt32();
                byte kind = r.ReadByte();
                if (kind > (byte)RoyaleRequestKind.Consume)
                    throw new InvalidDataException($"Royale request kind {kind}");
                return new RoyaleRequestMessage(netId, (RoyaleRequestKind)kind, r.ReadInt32(), r.ReadString());
            }
            case Tag.RoyaleGrant:
                return new RoyaleGrantMessage(r.ReadInt32(), r.ReadString(), r.ReadInt32(), r.ReadInt32());
            case Tag.RoyaleDrop:
            {
                int netId = r.ReadInt32();
                float x = r.ReadSingle(), y = r.ReadSingle(), dx = r.ReadSingle(), dy = r.ReadSingle();
                bool spill = r.ReadBoolean();
                int n = ReadCount(r);
                var items = new List<RoyaleItemNet>(n);
                for (int i = 0; i < n; i++)
                    items.Add(new RoyaleItemNet(r.ReadString(), r.ReadInt32(), r.ReadInt32()));
                return new RoyaleDropMessage(netId, x, y, dx, dy, spill, items);
            }
            case Tag.RoyaleWorldOp:
            {
                byte kind = r.ReadByte();
                if (kind > (byte)RoyaleWorldOpKind.ChestAdd)
                    throw new InvalidDataException($"Royale world op {kind}");
                return new RoyaleWorldOpMessage((RoyaleWorldOpKind)kind, r.ReadInt32(), r.ReadString(), r.ReadInt32(),
                    r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            }
            case Tag.RoyaleStorm:
                return new RoyaleStormMessage(r.ReadByte(), r.ReadBoolean(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
                    r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        }
        return null;
    }
}
