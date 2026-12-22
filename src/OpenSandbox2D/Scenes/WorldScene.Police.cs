using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Wanted-level and Militsiya integration for <see cref="WorldScene"/>:
/// crime forwarding, surrender, detention fade, red/blue siren lights &amp; screen edge glow, and HUD capture.
/// </summary>
public sealed partial class WorldScene
{
    private PoliceSystem? _police;
    private Func<string, TileMap?>? _mapLookup;
    private readonly DetentionTransition _detention = new();
    private int _detainStars;
    private int _detainFine;
    private bool _detainSurrendered;
    private float _sirenAnimTime;

    public static bool IsArenaMap(string mapId) =>
        mapId.StartsWith("arena_", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(mapId, "interior_arena_lobby", StringComparison.OrdinalIgnoreCase);

    public bool IsDetained => _detention.Active;

    public void BindPolice(PoliceSystem police, Func<string, TileMap?> mapLookup)
    {
        _police = police;
        _mapLookup = mapLookup;
    }

    public void StartDetention(int stars, int fine, bool surrendered)
    {
        var paid = Math.Min(_wallet.Balance, Math.Max(0, fine));
        var headline = surrendered ? "SURRENDERED TO MILITIA" : "DETAINED BY MILITIA";
        var detail = paid > 0
            ? $"Fine: ${paid:N0} · Filing Form 14-B at the precinct..."
            : "No cash on hand · Administrative warning filed...";

        if (!_detention.TryStart(headline, detail))
            return;

        _detainStars = stars;
        _detainFine = fine;
        _detainSurrendered = surrendered;

        _readMode = false;
        _ticketMode = false;
        _slotsMode = false;
        _rouletteMode = false;
        _blackjackMode = false;
        _shopMode = false;
        _vendorMode = false;
        _fishBuyerMode = false;
        _activeFishDesk = null;
        _decorateMode = false;
        _factoryMode = false;
        _aquariumMode = false;
        if (_fishing.Active)
            _fishing.Stop();
    }

    private bool UpdateDetention(float dt)
    {
        if (!_detention.Active)
            return false;

        if (_detention.Update(dt))
        {
            _player.Health.ReviveFull();
            _meleeSim.ResetActor(PlayerMeleeId);
            _combat.Reset();
            _footsteps.Reset();
            _events.Publish(new DetentionRequest(_player.PlayerId, _detainStars, _detainFine, _map.Id, _detainSurrendered));
        }

        FollowCamera();
        ClearNearbyPrompts();
        return true;
    }

    private bool TrySurrenderToPolice()
    {
        if (_police is null || !_police.Enabled)
            return false;
        if (_netGuest)
            return RequestGuestSurrender();
        return _police.TrySurrender(_player.PlayerId, _npcWorld, out _);
    }

    private void ReportCombatCrime(in CombatEvent e, float px, float py)
    {
        if (_police is null || !_police.Enabled || _mapLookup is null)
            return;
        if (IsAquariumDefenseActive || IsEncounterActive || IsArenaMap(_map.Id) || e.Npc is { IsMissionEnemy: true } or { IsMissionAlly: true })
            return;

        switch (e.Kind)
        {
            case CombatEventKind.Shot when e.FromPlayer:
            {
                var state = _police.GetState(_player.PlayerId);
                var kind = state.IsWanted && (!state.LethalAuthorized || state.ArrestProgress > 0.05f)
                    ? CrimeKind.ResistingArrest
                    : CrimeKind.PublicGunshot;
                _police.ReportCrime(_player.PlayerId, kind, _map.Id, px, py, _npcWorld, _mapLookup);
                break;
            }
            case CombatEventKind.NpcHit when e.FromPlayer && !e.PostMortem && e.Npc is { } hitNpc:
            {
                var kind = _police.IsLawEnforcement(hitNpc)
                    ? CrimeKind.AssaultOfficer
                    : CrimeKind.AssaultCivilian;
                var cx = hitNpc.X + Npc.BodyWidth * 0.5f;
                var cy = hitNpc.Y + Npc.BodyHeight * 0.5f;
                _police.ReportCrime(_player.PlayerId, kind, _map.Id, cx, cy, _npcWorld, _mapLookup,
                    victimNpcId: hitNpc.Id);
                break;
            }
            case CombatEventKind.NpcKilled when e.FromPlayer && e.Npc is { } deadNpc:
            {
                var kind = _police.IsLawEnforcement(deadNpc)
                    ? CrimeKind.MurderOfficer
                    : CrimeKind.MurderCivilian;
                var cx = deadNpc.X + Npc.BodyWidth * 0.5f;
                var cy = deadNpc.Y + Npc.BodyHeight * 0.5f;
                _police.ReportCrime(_player.PlayerId, kind, _map.Id, cx, cy, _npcWorld, _mapLookup,
                    victimNpcId: deadNpc.Id);
                break;
            }
        }
    }

    private void NotifyPoliceDoorUsed(Door door)
    {
        if (!_netGuest)
        {
            var ts = _map.TileSize;
            _npcWorld.PushStimulus(new WorldStimulus(
                WorldStimulusKind.DoorUsed, _map.Id,
                door.X * ts + ts * 0.5f, door.Y * ts + ts * 0.5f,
                Radius: 120f, SourcePlayerId: _player.PlayerId));
            _npcWorld.PushStimulus(new WorldStimulus(
                WorldStimulusKind.DoorUsed, door.Target,
                door.SpawnX * ts + ts * 0.5f, door.SpawnY * ts + ts * 0.5f,
                Radius: 135f, SourcePlayerId: _player.PlayerId));
        }

        if (_police is null || !_police.Enabled)
            return;
        if (_netGuest)
        {
            ReportGuestDoor(door);
            return;
        }

        _police.NotifyPlayerUsedDoor(
            _player.PlayerId,
            _map.Id,
            door.X,
            door.Y,
            door.Target,
            door.SpawnX,
            door.SpawnY,
            _npcWorld);
    }

    private bool CheckSleepBlockedByPolice(out string notice)
    {
        notice = "";
        if (_police is null || !_police.Enabled)
            return false;
        var st = _police.GetState(_player.PlayerId);
        if (!st.IsWanted)
            return false;
        if (st.Phase == WantedPhase.Active || st.AnyOfficerHasLos)
        {
            notice = "Too hot to sleep — lose the militia first!";
            return true;
        }

        // Evading unseen inside your own flat? Sleeping clears heat overnight!
        return false;
    }

    private bool CheckTrainBlockedByPolice(out string notice)
    {
        notice = "";
        if (_police is null || !_police.Enabled)
            return false;
        var st = _police.GetState(_player.PlayerId);
        if (!st.IsWanted)
            return false;
        if (st.Phase == WantedPhase.Active && st.Stars >= 2)
        {
            notice = "Station locked down — lose the militia before boarding!";
            return true;
        }

        return false;
    }

    private void OnPlayerDeathPolicePenalty()
    {
        if (_police is null || !_police.Enabled)
            return;
        var st = _police.GetState(_player.PlayerId);
        if (!st.IsWanted)
            return;

        var fee = Math.Min(_police.Config.MaxHospitalFee, (int)MathF.Floor(_wallet.Balance * _police.Config.HospitalFeeRatio));
        if (fee > 0)
            _wallet.TrySpend(fee);

        if (_netGuest)
        {
            ReportGuestDied(st);   // the host clears the real warrant; the town's NPCs are the host's to calm
        }
        else
        {
            _police.ClearPlayer(_player.PlayerId, _npcWorld, removeUnitsImmediately: true);
            _npcWorld.CalmAll();
        }

        var msg = fee > 0
            ? $"Patched up · Paid ${fee} · Wanted cleared"
            : "Patched up · Wanted cleared";
        _events.Publish(new HudToast(msg, "ui_badge"));
    }

    private HudState WithPoliceHud(HudState state, List<HudHint>? hints = null)
    {
        if (_police is null || !_police.Enabled)
            return state;

        var st = _police.GetState(_player.PlayerId);
        if (hints is not null && st.CanSurrender)
            hints.Add(new HudHint("E", $"Surrender (${st.CurrentFine})", MenuVerb.Surrender));

        return state with
        {
            WantedStars = st.Stars,
            WantedPhase = st.Phase,
            WantedTitleEn = st.TitleEn,
            WantedEvadeProgress = st.EvadeProgress01,
            WantedStarFlash = st.StarFlashTimer,
            WantedLethal = st.LethalAuthorized,
            WitnessReporting = st.PendingWitnessCount > 0 && !st.IsWanted,
            WitnessProgress = st.WitnessProgress01,
            ArrestProgress = st.ArrestProgress,
            CanSurrender = st.CanSurrender,
            WantedArmedStandoff = st.ArmedStandoff,
            SurrenderFine = st.CurrentFine
        };
    }

    /// <summary>Dynamic flashing red/blue lights emitted by siren-equipped officers (3+ stars).</summary>
    private void CollectPoliceLights(List<LightDef> into)
    {
        if (_police is null || !_police.Enabled)
            return;

        foreach (var npc in _npcs)
        {
            if (npc.IsDead || !npc.IsPolice)
                continue;
            if (!TrySirenPhase(npc, out var phase))
                continue;

            var red = MathF.Sin(phase) >= 0f;
            var cx = npc.X + Npc.BodyWidth * 0.5f;
            var cy = npc.Y + 2f;
            into.Add(red
                ? new LightDef(cx, cy, 42f, 1.0f, 0.22f, 0.22f, 0.65f)
                : new LightDef(cx, cy, 42f, 0.22f, 0.50f, 1.0f, 0.65f));
        }
    }

    /// <summary>Subtle red/blue screen-edge siren pulse during high-heat active chases (3+ stars).</summary>
    private void DrawPoliceGlow(SpriteBatch sb)
    {
        if (_police is null || !_police.Enabled || OverviewPass)
            return;

        var px = _sprites.WhitePixel;

        // Flashing tiny red/blue shoulder/beacon pip over high-tier officers
        foreach (var npc in _npcs)
        {
            if (npc.IsDead || !npc.IsPolice)
                continue;
            if (!TrySirenPhase(npc, out var phase))
                continue;
            var red = MathF.Sin(phase) >= 0f;
            var sx = PixelSnap.ToScreen(npc.X + Npc.BodyWidth * 0.5f, _camera.X);
            var sy = PixelSnap.ToScreen(npc.Y - 4f, _camera.Y);
            var col = red ? Palette.Named("signalred") : Palette.Named("neonblue");
            sb.Draw(px, new Rectangle(sx - 1, sy - 1, 2, 2), col * 0.85f);
        }

        // Subtle red/blue corner edge pulse when 3+ stars & actively spotted
        var st = _police.GetState(_player.PlayerId);
        if (!st.IsWanted || st.Phase != WantedPhase.Active || st.Stars < 3)
            return;

        var strength = st.Stars switch
        {
            3 => 0.14f,
            4 => 0.22f,
            _ => 0.30f
        };
        var wave = 0.5f + 0.5f * MathF.Sin(_sirenAnimTime * 7.5f);
        var redAlpha = strength * wave;
        var blueAlpha = strength * (1f - wave);
        var redCol = Palette.Named("signalred");
        var blueCol = Palette.Named("neonblue");
        var halfW = Game1.VirtualWidth / 2;

        const int bands = 4;
        for (var i = 0; i < bands; i++)
        {
            var k = 1f - i / (float)bands;
            // Top-left red, top-right blue, bottom-left blue, bottom-right red
            sb.Draw(px, new Rectangle(i, i, halfW - i, 1), redCol * (redAlpha * k));
            sb.Draw(px, new Rectangle(halfW, i, halfW - i, 1), blueCol * (blueAlpha * k));
            sb.Draw(px, new Rectangle(i, Game1.VirtualHeight - 1 - i, halfW - i, 1), blueCol * (blueAlpha * k * 0.7f));
            sb.Draw(px, new Rectangle(halfW, Game1.VirtualHeight - 1 - i, halfW - i, 1), redCol * (redAlpha * k * 0.7f));
        }
    }

    public void DrawDetentionFade(SpriteBatch sb)
    {
        var alpha = _detention.Alpha;
        if (alpha <= 0.001f)
            return;
        sb.Draw(
            _sprites.WhitePixel,
            new Rectangle(0, 0, Game1.VirtualWidth, Game1.VirtualHeight),
            Palette.Black * alpha);
    }

    public void DrawDetentionText(in UiText text)
    {
        if (!_detention.Active || !_detention.ShowCaption)
            return;
        var alpha = Math.Clamp(_detention.Alpha, 0f, 1f);
        var cy = Game1.VirtualHeight * 0.44f;
        text.Draw(_detention.HeadlineEn, Game1.VirtualWidth * 0.5f, cy, 11f,
            Palette.Named("signalred") * alpha, TextAlign.Center);
        if (!string.IsNullOrWhiteSpace(_detention.DetailEn))
        {
            text.Draw(_detention.DetailEn, Game1.VirtualWidth * 0.5f, cy + 16f, HudLayout.Body,
                Palette.Paper * alpha, TextAlign.Center);
        }
    }
}
