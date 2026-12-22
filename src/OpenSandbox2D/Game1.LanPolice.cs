using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Police;
using OpenSandbox2D.Scenes;

namespace OpenSandbox2D;

/// <summary>
/// Wanted levels for LAN guests (docs/lan.md). The host's <see cref="PoliceSystem"/> keeps every player's warrant,
/// keyed by simulation id, and its officers hunt guests like anyone else. The host reports a guest's crimes from the
/// shots and hits the guest already sends, forwards police events to the guest they are about, and mirrors the
/// guest's wanted state to them. A guest keeps only that mirror, in its own player-0 slot, so the HUD reads it unchanged.
/// </summary>
public partial class Game1
{
    private float _lanWantedTimer;

    /// <summary>
    /// Sleep or detention: clear this player's warrant. Solo clears everything (the old behaviour); in a LAN game the
    /// guests' warrants are theirs, so only the local one goes.
    /// </summary>
    private void ResetLocalWarrant(int playerId)
    {
        if (LanActive)
            _police.ClearPlayer(playerId, _npcWorld);
        else
            _police.ResetAll(_npcWorld);
    }

    // ------------------------------------------------------------------ host
    /// <summary>Snapshot flag: this NPC is a militia unit with its red/blue lights on.</summary>
    private bool SirenOn(Npc npc) =>
        npc.IsPolice && _police.GetUnit(npc.Id) is { StandingDown: false, SirenLights: true };

    /// <summary>A guest fired: the same crime the host's own shot would be.</summary>
    private void ReportGuestShot(ShotMessage shot)
    {
        if (!_police.Enabled)
            return;
        var simId = NetProtocol.SimIdFor(shot.NetId);
        var state = _police.GetState(simId);
        var kind = state.IsWanted && (!state.LethalAuthorized || state.ArrestProgress > 0.05f)
            ? CrimeKind.ResistingArrest
            : CrimeKind.PublicGunshot;
        _police.ReportCrime(simId, kind, shot.MapId, shot.FootX, shot.FootY - Player.BodyHeight / 2f, _npcWorld, LookupMap);
    }

    /// <summary>A guest's hit was applied to <paramref name="npc"/>: assault, or murder if it died.</summary>
    private void ReportGuestNpcHit(int netId, Npc npc)
    {
        if (!_police.Enabled)
            return;
        var officer = _police.IsLawEnforcement(npc);
        var kind = npc.IsDead
            ? officer ? CrimeKind.MurderOfficer : CrimeKind.MurderCivilian
            : officer ? CrimeKind.AssaultOfficer : CrimeKind.AssaultCivilian;
        _police.ReportCrime(NetProtocol.SimIdFor(netId), kind, npc.MapId,
            npc.X + Npc.BodyWidth * 0.5f, npc.Y + Npc.BodyHeight * 0.5f, _npcWorld, LookupMap, victimNpcId: npc.Id);
    }

    /// <summary>A guest's unarmed melee hit/grab on <paramref name="npc"/>: non-lethal brawl response.</summary>
    private void ReportGuestMeleeHit(int netId, Npc npc)
    {
        if (!_police.Enabled || npc.IsSparring)
            return;
        var kind = _police.IsLawEnforcement(npc) ? CrimeKind.BrawlOfficer : CrimeKind.Brawl;
        _police.ReportCrime(NetProtocol.SimIdFor(netId), kind, npc.MapId,
            npc.X + Npc.BodyWidth * 0.5f, npc.Y + Npc.BodyHeight * 0.5f, _npcWorld, LookupMap, victimNpcId: npc.Id);
    }

    private void OnGuestPoliceRequest(int netId, PoliceRequestMessage req)
    {
        if (!_police.Enabled)
            return;
        var simId = NetProtocol.SimIdFor(netId);
        switch (req.Kind)
        {
            case PoliceRequestKind.Surrender:
                _police.TrySurrender(simId, _npcWorld, out _);   // the Surrendered event goes back to the guest
                break;
            case PoliceRequestKind.Died:
                _police.ClearPlayer(simId, _npcWorld, removeUnitsImmediately: true);
                break;
            case PoliceRequestKind.LookChanged:
                _police.NotifyAppearanceChanged(simId);
                break;
        }
    }

    private void OnGuestDoorUsed(int netId, DoorUsedMessage door)
    {
        var simId = NetProtocol.SimIdFor(netId);
        _npcWorld.PushStimulus(new WorldStimulus(
            WorldStimulusKind.DoorUsed, door.FromMapId,
            door.DoorX * 16f + 8f, door.DoorY * 16f + 8f,
            Radius: 120f, SourcePlayerId: simId));
        _npcWorld.PushStimulus(new WorldStimulus(
            WorldStimulusKind.DoorUsed, door.ToMapId,
            door.ArriveX * 16f + 8f, door.ArriveY * 16f + 8f,
            Radius: 135f, SourcePlayerId: simId));
        _police.NotifyPlayerUsedDoor(simId, door.FromMapId, door.DoorX, door.DoorY,
            door.ToMapId, door.ArriveX, door.ArriveY, _npcWorld);
    }

    /// <summary>A guest left: their chase ends and their officers go home.</summary>
    private void ClearGuestWarrant(int netId) =>
        _police.ClearPlayer(NetProtocol.SimIdFor(netId), _npcWorld, removeUnitsImmediately: true);

    /// <summary>Called from <see cref="TickPolice"/> for events about someone other than the host.</summary>
    private void ForwardPoliceEvent(PoliceEvent ev)
    {
        if (_netHost is null || !NetProtocol.IsRemoteSimId(ev.PlayerId))
            return;
        _netHost.Send(ev.PlayerId - NetProtocol.RemoteSimIdBase, new PoliceEventMessage(
            (byte)ev.Kind, ev.Stars, ev.MapId, ev.X, ev.Y, ev.Fine, ev.NpcId ?? "", ev.TextEn ?? ""));
    }

    private void SendGuestWarrants(float dt)
    {
        if (_netHost is null || !_police.Enabled || !Tick(ref _lanWantedTimer, dt, NetProtocol.WantedInterval))
            return;
        foreach (var netId in _netHost.GuestIds)
        {
            var s = _police.GetState(NetProtocol.SimIdFor(netId));
            _netHost.Send(netId, new WantedMessage(
                s.Stars, (byte)s.Phase, s.TitleEn, s.LethalAuthorized, s.StarFlashTimer, s.EvadeRemaining, s.EvadeDuration,
                s.PendingWitnessCount, s.WitnessProgress01, s.ArrestProgress, s.CanSurrender, s.CurrentFine,
                s.AnyOfficerHasLos, s.LastKnownMapId, s.LastKnownX, s.LastKnownY));
        }
    }

    /// <summary>Host toggled police in a live LAN session: tell all guests and flush cleared state right away.</summary>
    private void BroadcastPoliceRule()
    {
        if (_netHost is null)
            return;
        var enabled = PoliceEnabled;
        _netHost.Broadcast(new SessionRulesMessage(enabled));
        if (!enabled)
        {
            var clean = new WantedMessage(0, (byte)WantedPhase.Clean, "", false, 0f, 0f, 0f, 0, 0f, 0f, false, 0, false, "", 0f, 0f);
            _netHost.Broadcast(clean);
            _netHost.Broadcast(NpcSync.Capture(_npcWorld.All, SirenOn));
        }
    }

    // ------------------------------------------------------------------ guest
    /// <summary>The host's view of this guest's warrant, copied into the local player's slot.</summary>
    private void ApplyWantedMirror(WantedMessage m)
    {
        if (!_lanHostPolice && (m.Stars > 0 || m.WitnessCount > 0))
            return;
        var s = _police.GetState(0);
        s.Stars = m.Stars;
        s.Phase = Enum.IsDefined(typeof(WantedPhase), (int)m.Phase) ? (WantedPhase)m.Phase : WantedPhase.Clean;
        s.TitleEn = m.TitleEn;
        s.LethalAuthorized = m.Lethal;
        s.StarFlashTimer = m.StarFlash;
        s.EvadeRemaining = m.EvadeRemaining;
        s.EvadeDuration = m.EvadeDuration;
        s.PendingWitnessCount = m.WitnessCount;
        s.WitnessProgress01 = m.WitnessProgress;
        s.ArrestProgress = m.ArrestProgress;
        s.CanSurrender = m.CanSurrender;
        s.CurrentFine = m.Fine;
        s.AnyOfficerHasLos = m.AnyOfficerHasLos;
        s.LastKnownMapId = m.LastKnownMapId;
        s.LastKnownX = m.LastKnownX;
        s.LastKnownY = m.LastKnownY;
    }

    private void OnHostPoliceEvent(PoliceEventMessage m)
    {
        if (!_lanHostPolice || _scenes.Current is not WorldScene world || !Enum.IsDefined(typeof(PoliceEventKind), (int)m.Kind))
            return;
        var ev = new PoliceEvent((PoliceEventKind)m.Kind, 0, m.Stars, m.MapId, m.X, m.Y, m.Fine,
            string.IsNullOrEmpty(m.NpcId) ? null : m.NpcId, string.IsNullOrEmpty(m.TextEn) ? null : m.TextEn);
        HandlePoliceEvent(ev, world, _police.GetState(0));
    }

    private void ApplyHostPoliceRule(bool enabled)
    {
        var changed = _lanHostPolice != enabled;
        _lanHostPolice = enabled;
        SyncPoliceEnabled();
        if (changed)
            _gameHud.Toast(new Core.HudToast(enabled ? "Host enabled police" : "Host disabled police", "ui_badge"));
    }

    /// <summary>Guest: the sound cooldowns the host's police tick would otherwise run down.</summary>
    private void TickGuestPoliceTimers(float dt)
    {
        var s = _police.GetState(0);
        s.SirenTimer = MathF.Max(0f, s.SirenTimer - dt);
        s.RadioChatterTimer = MathF.Max(0f, s.RadioChatterTimer - dt);
    }
}
