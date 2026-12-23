using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Throwing;

namespace OpenSandbox2D;

/// <summary>
/// LAN grab-and-throw routing (scene side: <see cref="WorldScene"/>.ThrowNet). The host keeps the
/// <see cref="ThrowLedger"/>: it claims for its own player and NPCs, refuses a guest's grab of something already held,
/// relays lifts, throws and landings to the other guests, frees a claim when its holder leaves the map or the game,
/// and applies a guest's thrown hits on town NPCs (charged to that guest).
/// </summary>
public partial class Game1
{
    private readonly ThrowLedger _throwLedger = new();

    /// <summary>Ledger holder id for the host's NPCs (they hold only on the host's own map).</summary>
    private const int NpcThrowHolder = -1;

    private void WireThrowNet(WorldScene world)
    {
        world.ThrowClaim = IsLanHost
            ? (key, objectId, npcHolder) => _throwLedger.TryClaim(world.Map.Id, key, objectId, npcHolder ? NpcThrowHolder : LocalNetId)
            : null;
        if (!LanActive)
            _throwLedger.Clear();
    }

    /// <summary>Host: its own landings free their claims too.</summary>
    private void NoteHostThrowOutgoing(NetMessage msg)
    {
        if (msg is ThrowSettleMessage s)
            _throwLedger.Release(s.ObjectId);
    }

    /// <summary>Host, each frame: claims whose holder left the map or the game end; the things are dropped where they are.</summary>
    private void TickThrowLedger()
    {
        if (_throwLedger.Count == 0)
            return;
        var hostMap = (_scenes.Current as WorldScene)?.Map.Id;
        var freed = _throwLedger.ReleaseAbsent(netId =>
            netId is NpcThrowHolder || netId == LocalNetId ? hostMap
            : _remotes.TryGetValue(netId, out var rp) && rp.HasState ? rp.MapId
            : null);
        foreach (var c in freed)
        {
            // A body somewhere the host isn't: stop treating it as carried (each machine on that map drops its copy).
            if (c.ClaimKey.StartsWith("body:", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(c.MapId, hostMap, StringComparison.OrdinalIgnoreCase) &&
                _npcWorld.Find(c.ClaimKey[5..]) is { } npc)
                npc.BeingCarried = false;
        }
    }

    private bool HandleHostThrowNetMessage(int netId, NetMessage message, WorldScene? world)
    {
        var host = _netHost!;
        var onMap = world is not null;
        switch (message)
        {
            case ThrowHoldMessage h:
            {
                h = h with { SenderNetId = netId, HolderNpcId = "" };
                if (!_throwLedger.TryClaim(h.MapId, h.ClaimKey, h.ObjectId, netId))
                {
                    host.Send(netId, new ThrowDeniedMessage(h.MapId, h.ObjectId));
                    return true;
                }
                if (onMap && string.Equals(world!.Map.Id, h.MapId, StringComparison.OrdinalIgnoreCase))
                    world.ApplyNetThrowHold(h);
                else if (h.Source == (byte)ThrowSource.Body && _npcWorld.Find(h.Key) is { } npc)
                    npc.BeingCarried = true;
                host.Broadcast(h, exceptNetId: netId);
                return true;
            }
            case ThrowLaunchMessage l:
                l = l with { SenderNetId = netId };
                world?.ApplyNetThrowLaunch(l);
                host.Broadcast(l, exceptNetId: netId);
                return true;
            case ThrowSettleMessage s:
            {
                s = s with { SenderNetId = netId };
                if (_throwLedger.ForObject(s.ObjectId) is not { } claim || claim.HolderNetId == netId)
                    _throwLedger.Release(s.ObjectId);
                if (onMap && string.Equals(world!.Map.Id, s.MapId, StringComparison.OrdinalIgnoreCase))
                    world.ApplyNetThrowSettle(s);
                else if (s.Source == (byte)ThrowSource.Body && s.Kind == ThrowSettleKind.Rest && _npcWorld.Find(s.Key) is { } npc)
                {
                    npc.BeingCarried = false;
                    npc.X = s.X - Npc.BodyWidth * 0.5f;
                    npc.Y = s.Y - Npc.BodyHeight;
                }
                host.Broadcast(s, exceptNetId: netId);
                return true;
            }
            case ThrowHitMessage hit:
                ApplyGuestThrowHit(netId, hit with { SenderNetId = netId }, world);
                return true;
            case ThrowDeniedMessage:
                return true;   // only the host refuses grabs
        }
        return false;
    }

    private bool HandleGuestThrowNetMessage(NetMessage message, WorldScene? world)
    {
        switch (message)
        {
            case ThrowHoldMessage h:
                world?.ApplyNetThrowHold(h);
                return true;
            case ThrowLaunchMessage l:
                world?.ApplyNetThrowLaunch(l);
                return true;
            case ThrowSettleMessage s:
                world?.ApplyNetThrowSettle(s);
                return true;
            case ThrowDeniedMessage d:
                world?.ApplyNetThrowDenied(d);
                return true;
            case ThrowHitMessage:
                return true;   // host only
        }
        return false;
    }

    /// <summary>Host: a guest's throw struck a town NPC. Clamped like a local throw, and charged to the guest.</summary>
    private void ApplyGuestThrowHit(int netId, ThrowHitMessage hit, WorldScene? world)
    {
        if (_npcWorld.Find(hit.NpcId) is not { IsDead: false } npc || npc.BeingCarried ||
            !string.Equals(npc.MapId, hit.MapId, StringComparison.OrdinalIgnoreCase) ||
            !_remotes.TryGetValue(netId, out var thrower) ||
            !string.Equals(thrower.MapId, hit.MapId, StringComparison.OrdinalIgnoreCase))
            return;
        var safe = ThrowNetRules.ClampHit(hit);
        var simId = NetProtocol.SimIdFor(netId);
        if (world is not null && string.Equals(world.Map.Id, npc.MapId, StringComparison.OrdinalIgnoreCase))
        {
            world.ApplyRemoteThrowHit(npc, safe, simId);   // knockback, knockdown and the usual NPC reaction
        }
        else
        {
            if (safe.Damage > 0)
                npc.Health.Damage(safe.Damage, minHealth: 1);
            if (safe.Knockdown > 0f)
                npc.KnockdownTimer = MathF.Max(npc.KnockdownTimer, safe.Knockdown);
            _npcWorld.NotifyMeleeHit(npc.Id, simId, thrower.X, thrower.Y, npc.MapId, attackerArmed: false);
        }
        if (safe.Damage > 0 && !npc.IsSparring)
            ReportGuestNpcHit(netId, npc);
    }
}
