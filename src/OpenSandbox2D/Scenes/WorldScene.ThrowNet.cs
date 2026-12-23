using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Throwing;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// LAN grab-and-throw. The machine that lifts a thing owns it: it announces the lift, the throw and where the thing
/// ends (<see cref="ThrowHoldMessage"/>, <see cref="ThrowLaunchMessage"/>, <see cref="ThrowSettleMessage"/>), and
/// every other machine keeps a copy (<see cref="ThrownObject.NetMirror"/>) over the holder's head and in the air.
/// The host's ledger settles races (<see cref="ThrowClaim"/>); a guest that loses one puts the thing back.
/// A copy strikes only the local player; what a throw does to town NPCs is the host's to apply, so a guest reports
/// its hits (<see cref="ThrowHitMessage"/>). Props and bodies are shared by every machine; a dropped item or a
/// chicken is not, so other machines see it fly and then let it go instead of making a second one.
/// </summary>
public sealed partial class WorldScene
{
    private static int s_netThrowSeq;
    private readonly Dictionary<string, MapProp> _netLiftedProps = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Host only: asks the ledger for (claim key, object id, held by an NPC); false when someone else holds the thing.
    /// </summary>
    public Func<string, string, bool, bool>? ThrowClaim { get; set; }

    /// <summary>How long a copy may sit in a host NPC's hands before this machine stops waiting for the throw.</summary>
    private const float MirrorNpcHoldSeconds = 3f;

    private ThrownObject? FindThrownByNetId(string netId)
    {
        if (string.IsNullOrEmpty(netId))
            return null;
        for (var i = 0; i < _thrown.Count; i++)
        {
            if (string.Equals(_thrown[i].NetId, netId, StringComparison.OrdinalIgnoreCase) && _thrown[i].Phase != ThrowPhase.Gone)
                return _thrown[i];
        }
        return null;
    }

    private bool AnyOtherWithClaim(ThrownObject self, string claimKey)
    {
        for (var i = 0; i < _thrown.Count; i++)
        {
            var o = _thrown[i];
            if (!ReferenceEquals(o, self) && o.Phase != ThrowPhase.Gone &&
                string.Equals(o.ClaimKey, claimKey, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static string PropClaimKey(string propId, float x, float y) => $"prop:{propId}@{MathF.Round(x)},{MathF.Round(y)}";

    /// <summary>
    /// Names the candidate for the ledger and, on the host, claims it. Guests lift at once and learn from the host
    /// if they lost the race.
    /// </summary>
    private bool TryClaimForLift(in GrabCandidate c, out string claimKey, out string objectId, bool npcHolder = false)
    {
        objectId = c.Thrown is { NetId.Length: > 0 } existing ? existing.NetId : $"{NetId}:{++s_netThrowSeq}";
        claimKey = c.Kind switch
        {
            CandidateKind.Prop when c.Prop is { } prop => PropClaimKey(EffectivePropId(prop.PropId), prop.X, prop.Y),
            CandidateKind.Body when c.Npc is { } npc => "body:" + npc.Id,
            _ => "obj:" + objectId
        };
        return ThrowClaim is null || ThrowClaim(claimKey, objectId, npcHolder);
    }

    /// <summary>After a local lift: tag the object and tell everyone (holder: the local player, or a host NPC).</summary>
    private void AnnounceThrowHold(ThrownObject obj, in GrabCandidate c, string claimKey, string objectId, string holderNpcId)
    {
        obj.NetId = objectId;
        obj.ClaimKey = claimKey;
        obj.NetMirror = false;
        if (!NetActive)
            return;
        float sx = obj.X, sy = obj.Y;
        if (c.Prop is { } prop)
        {
            sx = prop.X;
            sy = prop.Y;
            _netLiftedProps[objectId] = prop;
        }
        NetOutbox.Add(new ThrowHoldMessage(NetId, _map.Id, objectId, claimKey, (byte)obj.Source, obj.Key, obj.Def.Id,
            obj.Variant, obj.Count, sx, sy, holderNpcId));
    }

    private void AnnounceThrowLaunch(ThrownObject o)
    {
        if (!NetActive || o.NetMirror || o.NetId.Length == 0)
            return;
        NetOutbox.Add(new ThrowLaunchMessage(NetId, _map.Id, o.NetId, o.X, o.Y, o.Z, o.Vx, o.Vy, o.Vz, o.Spin));
    }

    /// <summary>An object this machine owns came to rest, broke, or was set down.</summary>
    private void AnnounceThrowSettle(ThrownObject o, ThrowSettleKind kind, float x, float y)
    {
        if (!NetActive || o.NetMirror || o.NetId.Length == 0)
            return;
        _netLiftedProps.Remove(o.NetId);
        NetOutbox.Add(new ThrowSettleMessage(NetId, _map.Id, o.NetId, kind, (byte)o.Source, o.Key, o.Def.Id, o.Variant, x, y));
    }

    /// <summary>What a set-down or landing turns into, as other machines should show it.</summary>
    private static ThrowSettleKind RestKindFor(ThrownObject o) =>
        o.Source is ThrowSource.Prop or ThrowSource.Body ? ThrowSettleKind.Rest : ThrowSettleKind.Gone;

    /// <summary>The remote player holding a copy, while they stand on this map.</summary>
    private RemotePlayer? RemoteHolder(int simId)
    {
        foreach (var rp in RemotePlayers)
        {
            if (rp.SimId == simId && OnThisMap(rp) && rp.State is { Health: > 0 })
                return rp;
        }
        return null;
    }

    /// <summary>
    /// Copies held by someone else: follow the holder, and let go where they are when the holder is no longer here
    /// (left the map or the game, went down) or a host NPC never threw. Returns true when the copy was let go.
    /// </summary>
    private bool SyncMirrorHeld(ThrownObject o)
    {
        if (o.HolderNpcId is not null)
        {
            if (o.Age <= MirrorNpcHoldSeconds)
                return false;
        }
        else if (RemoteHolder(o.HolderPlayerId) is { } rp)
        {
            var facing = rp.State is { } st && Enum.IsDefined(typeof(Facing), (int)st.Facing) ? (Facing)st.Facing : Facing.South;
            PositionHeldOverActor(o, rp.X + Player.BodyWidth * 0.5f, rp.Y + Player.BodyHeight, facing, 0f);
            return false;
        }

        o.SetDown();
        SettleRestingObject(o, wasThrown: false);
        return true;
    }

    // ------------------------------------------------------------------ incoming

    /// <summary>Someone else lifted a throwable on this map: take it from where it was and put it over their head.</summary>
    public void ApplyNetThrowHold(ThrowHoldMessage m)
    {
        if (!string.Equals(m.MapId, _map.Id, StringComparison.OrdinalIgnoreCase) || (m.SenderNetId == NetId && m.HolderNpcId.Length == 0))
            return;
        var holderSim = m.HolderNpcId.Length == 0 ? NetProtocol.SimIdFor(m.SenderNetId) : -1;
        var holderNpc = m.HolderNpcId.Length == 0 ? null : m.HolderNpcId;

        if (FindThrownByNetId(m.ObjectId) is { } existing)
        {
            // A loose object lifted again (and if this machine reached for it too, the host gave it to them).
            existing.Hold(holderSim, holderNpc);
            existing.NetMirror = true;
            existing.ClaimKey = m.ClaimKey;
            return;
        }

        if (_throwables.ById(m.DefId) is not { } def || m.Source > (byte)ThrowSource.Body)
            return;
        var source = (ThrowSource)m.Source;
        switch (source)
        {
            case ThrowSource.Prop:
                foreach (var prop in _map.Objects)
                {
                    if (_liftedProps.Contains(prop) || MathF.Abs(prop.X - m.X) > 1f || MathF.Abs(prop.Y - m.Y) > 1f ||
                        !string.Equals(EffectivePropId(prop.PropId), m.Key, StringComparison.OrdinalIgnoreCase))
                        continue;
                    _liftedProps.Add(prop);
                    RebuildMapObjectsAfterLift();
                    break;
                }
                break;
            case ThrowSource.Body when FindNpcForBody(m.Key) is { } npc:
                npc.BeingCarried = true;
                npc.ResetVelocity();
                break;
        }

        var obj = new ThrownObject(_nextThrownId++, def, source, m.Key)
        {
            X = m.X,
            Y = m.Y,
            Variant = m.Variant,
            Count = Math.Max(1, m.Count),
            NetId = m.ObjectId,
            ClaimKey = m.ClaimKey,
            NetMirror = true
        };
        obj.Hold(holderSim, holderNpc);
        _thrown.Add(obj);
    }

    /// <summary>The holder threw it: the copy flies from the same spot with the same velocity.</summary>
    public void ApplyNetThrowLaunch(ThrowLaunchMessage m)
    {
        if (!string.Equals(m.MapId, _map.Id, StringComparison.OrdinalIgnoreCase) ||
            FindThrownByNetId(m.ObjectId) is not { NetMirror: true } o)
            return;
        o.X = m.X;
        o.Y = m.Y;
        o.Z = m.Z;
        o.Release(new ThrowLaunch(m.Vx, m.Vy, m.Vz, 0f, 0f, m.X, m.Y), m.Spin);
        PlayThrowSfx(o.Def.ThrowSfx, m.X, 0.8f);
    }

    /// <summary>The owner says where the thing ended. A copy still flying snaps there.</summary>
    public void ApplyNetThrowSettle(ThrowSettleMessage m)
    {
        if (!string.Equals(m.MapId, _map.Id, StringComparison.OrdinalIgnoreCase))
            return;
        var o = FindThrownByNetId(m.ObjectId);
        var isBody = m.Source == (byte)ThrowSource.Body;

        if (o is null)
        {
            // The copy already ended here; a body still goes where its owner put it.
            if (isBody && m.Kind == ThrowSettleKind.Rest && FindNpcForBody(m.Key) is { } npc)
                PlaceSettledBody(npc, m.X, m.Y);
            return;
        }

        if (!o.NetMirror)
        {
            // The host let go of a body this machine carries (it woke up): put it down where the host says. Any other
            // late word about an object this machine now owns is stale.
            if (o.Phase == ThrowPhase.Held && isBody && m.SenderNetId == NetProtocol.HostNetId)
            {
                o.X = m.X;
                o.Y = m.Y;
                o.SetDown();
                SettleRestingObject(o, wasThrown: false);
            }
            return;
        }

        switch (m.Kind)
        {
            case ThrowSettleKind.Broke:
                ShatterObject(o, m.X, m.Y, 0f, 1f);
                o.Phase = ThrowPhase.Gone;
                break;
            case ThrowSettleKind.Gone:
                o.Phase = ThrowPhase.Gone;
                break;
            default:
                o.X = m.X;
                o.Y = m.Y;
                o.SetDown();
                SettleRestingObject(o, wasThrown: false);
                o.NetMirror = false;   // lies loose: anyone may lift it now
                break;
        }
    }

    /// <summary>Host to this guest: someone else got there first. Put it back as it was.</summary>
    public void ApplyNetThrowDenied(ThrowDeniedMessage m)
    {
        if (!string.Equals(m.MapId, _map.Id, StringComparison.OrdinalIgnoreCase) ||
            FindThrownByNetId(m.ObjectId) is not { NetMirror: false } o)
            return;
        var claimed = AnyOtherWithClaim(o, o.ClaimKey);
        if (o.Source == ThrowSource.Prop && _netLiftedProps.Remove(o.NetId, out var prop))
        {
            if (!claimed)
                RestoreNetLiftedProp(prop);
            o.Phase = ThrowPhase.Gone;
            return;
        }
        if (o.Source == ThrowSource.Body && claimed)
        {
            o.Phase = ThrowPhase.Gone;   // the other holder's copy carries the body now
            return;
        }
        o.SetDown();
        SettleRestingObject(o, wasThrown: false);
    }

    private void RestoreNetLiftedProp(MapProp prop)
    {
        if (!_liftedProps.Remove(prop))
            return;
        var objects = new List<MapProp>(_map.Objects) { prop };
        var boxes = new List<WorldSolidBox>(objects.Count);
        foreach (var o in objects)
        {
            if (o.Solid)
                boxes.Add(MapLoader.SolidBoxFor(o.PropId, o.X, o.Y, _props.Defs));
        }
        _map.ReplaceObjects(objects, boxes);
        _npcWorld.InvalidateMapNav(_map.Id);
    }

    private void PlaceSettledBody(Npc npc, float x, float y)
    {
        npc.BeingCarried = false;
        npc.X = x - Npc.BodyWidth * 0.5f;
        npc.Y = y - Npc.BodyHeight;
        npc.ResetVelocity();
        if (npc.IsDead)
            _combat.Fx.EnsureCorpse(npc.Id, x, y);
    }

    /// <summary>Host: a guest's throw struck <paramref name="npc"/> here; same blunt rules as a local throw.</summary>
    public void ApplyRemoteThrowHit(Npc npc, ThrowHitMessage m, int throwerSimId) =>
        _combat.System.ApplyBluntNpcHit(npc, m.Damage, m.Knockback, m.Knockdown, m.DirX, m.DirY, throwerSimId);

    /// <summary>Guest: a throw of ours struck a town NPC; the host applies it.</summary>
    private void ReportThrowHit(Npc npc, int damage, float knockback, float knockdown, float dirX, float dirY)
    {
        if (!NetActive || !_netGuest)
            return;
        NetOutbox.Add(new ThrowHitMessage(NetId, _map.Id, npc.Id, damage, knockback, knockdown, dirX, dirY));
    }
}
