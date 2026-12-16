using FreeTown.Arena;
using FreeTown.Combat;
using FreeTown.Core;
using FreeTown.Entities;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Scenes;

/// <summary>
/// Malaya Sportivnaya Arena hooks on <see cref="WorldScene"/>: interactive lobby spots,
/// active match bots, team chevrons, mortar warning rings, Killer Camera Pan, and combat relay.
/// </summary>
public partial class WorldScene
{
    private WorldSpot? _nearbyArenaSpot;
    private readonly List<Npc> _arenaNpcs = new();
    private float _arenaPulse;

    /// <summary>Interactive spots in the Arena lobby (Armory Loadouts, Match Control Desk).</summary>
    public Func<IReadOnlyList<WorldSpot>>? ArenaSpots { get; set; }

    /// <summary>Active Arena match running on this battleground map (null outside matches).</summary>
    public ArenaMatchState? ArenaMatch { get; set; }

    /// <summary>Callback invoked for every <see cref="CombatEvent"/> emitted during an Arena match.</summary>
    public Action<CombatEvent>? OnArenaCombatEvent { get; set; }

    /// <summary>Callback invoked when the local player activates a killstreak ([X]) or loadout swap ([L]).</summary>
    public Action<float, float>? OnArenaStreakRequested { get; set; }
    public Action? OnArenaLoadoutRequested { get; set; }

    /// <summary>True while holding Tab in an Arena match.</summary>
    public bool ArenaScoreboardHeld { get; private set; }

    public bool IsArenaMatchActive => ArenaMatch is not null;
    public bool IsArenaLocalPlayerDead => ArenaMatch is not null && (ArenaMatch.FindPlayer(ArenaMatch.LocalViewerSimId) is { Alive: false } || _player.Health.IsDead);
    public CombatSystem ArenaCombat => _combat.System;
    public IReadOnlyList<Npc> ArenaSceneNpcs => _arenaNpcs;

    public void SetArenaNpcs(IEnumerable<Npc> bots)
    {
        _arenaNpcs.Clear();
        _arenaNpcs.AddRange(bots);
        RefreshVisibleNpcs();
    }

    public void ClearArenaNpcs()
    {
        _arenaNpcs.Clear();
        RefreshVisibleNpcs();
    }

    public void AddOrReplaceArenaBotNpc(Npc bot)
    {
        var idx = _arenaNpcs.FindIndex(n => string.Equals(n.Id, bot.Id, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0) _arenaNpcs[idx] = bot;
        else _arenaNpcs.Add(bot);
        RefreshVisibleNpcs();
    }

    private void AppendArenaNpcs()
    {
        if (_arenaNpcs.Count == 0)
            return;
        foreach (var bot in _arenaNpcs)
            _npcs.Add(bot);
    }

    public void TeleportPlayerFeet(float footX, float footY) =>
        _player.SetPosition(footX - Player.BodyWidth * 0.5f, footY - Player.BodyHeight);

    public void EquipArenaWeapon(string weaponId)
    {
        if (_weapons.TryGetValue(weaponId, out var w))
            _combat.Equip(HandsFor(w));
    }

    public void RefillArenaWeapons() => _combat.System.Reset();

    public void TriggerArenaMortarExplosion(
        float x,
        float y,
        float radius,
        int damage,
        int ownerSimId,
        string? ownerBotId,
        int teamId)
    {
        _combat.System.ResolveExplosion(
            x, y, radius, damage, selfDamageScale: 0.55f,
            weaponId: "mortar",
            ownerPlayerId: ownerSimId,
            isRemote: false,
            fromAlly: false,
            map: _map,
            npcs: _npcs,
            player: _player,
            ownerNpcId: ownerBotId,
            attackerTeam: teamId);
    }

    private WorldSpot? FindNearbyArenaSpot()
    {
        if (ArenaSpots?.Invoke() is not { Count: > 0 } spots)
            return null;
        var px = (_player.X + Player.BodyWidth * 0.5f) / _map.TileSize;
        var py = (_player.Y + Player.BodyHeight) / _map.TileSize;
        WorldSpot? best = null;
        var bestDist = float.MaxValue;
        foreach (var s in spots)
        {
            var dx = px - s.TileX;
            var dy = py - s.TileY;
            var d = MathF.Sqrt(dx * dx + dy * dy);
            if (d <= s.Radius && d < bestDist)
            {
                bestDist = d;
                best = s;
            }
        }
        return best;
    }

    private float ArenaMoveSpeedScale()
    {
        if (ArenaMatch is null)
            return 1f;
        var local = ArenaMatch.FindPlayer(ArenaMatch.LocalViewerSimId);
        return local is null ? 1f : local.Perk.MoveSpeedScale;
    }

    private bool HandleArenaPreCombat(in PlayerIntent intent, float dt)
    {
        _arenaPulse += dt;
        ArenaScoreboardHeld = ArenaMatch is not null && intent.Scoreboard;

        if (ArenaMatch is null)
        {
            _combat.KeepGunDrawn = false;
            return false;
        }

        if (intent.LoadoutSwap)
            OnArenaLoadoutRequested?.Invoke();

        var local = ArenaMatch.FindPlayer(ArenaMatch.LocalViewerSimId);
        // Always keep the local player's active Arena weapon equipped & visible (including during warmup!)
        if (local is not null && local.Alive)
        {
            if (ArenaMatch.Phase == ArenaMatchPhase.Playing && ArenaMatch.Config.Mode != ArenaModeKind.GunGame)
            {
                if (intent.WeaponSlot == 1 && !local.ActivePrimary) local.ActivePrimary = true;
                else if (intent.WeaponSlot == 2 && local.ActivePrimary) local.ActivePrimary = false;
                else if (intent.HotbarScroll != 0) local.ActivePrimary = !local.ActivePrimary;
            }

            string wantedWeaponId = ArenaMatch.ActiveWeaponIdFor(local);
            if (_combat.System.Gun is null || !string.Equals(_combat.System.Gun.Weapon.Id, wantedWeaponId, StringComparison.OrdinalIgnoreCase))
                EquipArenaWeapon(wantedWeaponId);

            _combat.System.ReloadSpeedScale = local.Perk.ReloadSpeedScale;
            _combat.KeepGunDrawn = ArenaMatch.Phase != ArenaMatchPhase.PostMatch;
        }
        else
        {
            _combat.KeepGunDrawn = false;
        }

        if (ArenaMatch.Phase == ArenaMatchPhase.Playing)
        {
            if (intent.QuickMelee && !_player.Health.IsDead)
                _combat.System.QuickMelee(_player, _map, intent.AimX, intent.AimY);
            if (intent.ActivateStreak && !_player.Health.IsDead)
                OnArenaStreakRequested?.Invoke(intent.AimX, intent.AimY);
        }

        // During Warmup, PostMatch, or while dead waiting to respawn: freeze local player shooting & movement
        if (ArenaMatch.Phase != ArenaMatchPhase.Playing || _player.Health.IsDead || (local is not null && !local.Alive))
        {
            _combat.UpdatePointer(intent);
            // Still step existing projectiles/explosions/FX so bots & battlefield stay live during Killer Cam!
            _combat.System.Step(dt, _map, _npcs, _player);
            HandleCombatEvents();
            _combat.FinishFrame(dt, _player);
            return true;
        }

        return false;
    }

    private bool TryFollowArenaKillerCam()
    {
        if (ArenaMatch is null)
            return false;
        var local = ArenaMatch.FindPlayer(ArenaMatch.LocalViewerSimId);
        if (local is null || local.Alive || ArenaMatch.Phase != ArenaMatchPhase.Playing)
            return false;

        // Smooth Killer Camera Pan toward the killer's live (or last known) coordinates
        float tx = local.KillerCamX;
        float ty = local.KillerCamY;
        if (!string.IsNullOrWhiteSpace(local.LastKillerKey) &&
            ArenaMatch.Find(local.LastKillerKey) is { Alive: true } killer)
        {
            tx = killer.X;
            ty = killer.Y;
        }

        _camera.Follow(
            tx,
            ty,
            Game1.VirtualWidth,
            Game1.VirtualHeight,
            _map.PixelWidth,
            _map.PixelHeight);
        return true;
    }

    /// <summary>Draws Mortar Strike warning rings on the ground and team chevrons over Arena fighters.</summary>
    private void DrawArenaWorldOverlays(SpriteBatch sb)
    {
        if (ArenaMatch is null)
            return;

        var px = _sprites.WhitePixel;
        var camX = PixelSnap.SnapCamera(_camera.X);
        var camY = PixelSnap.SnapCamera(_camera.Y);

        // Pulsing ground danger rings for active Mortar Strikes
        foreach (var mortar in ArenaMatch.Streaks.ActiveMortars)
        {
            float sx = mortar.CenterX - camX;
            float sy = mortar.CenterY - camY;
            float r = mortar.Radius;
            float pulse = 0.45f + 0.45f * MathF.Sin(_arenaPulse * 14f);
            var col = Palette.Named("coral") * pulse;

            const int segs = 28;
            for (int i = 0; i < segs; i++)
            {
                float a = (float)(i * Math.PI * 2.0 / segs);
                int dx = (int)MathF.Round(sx + MathF.Cos(a) * r);
                int dy = (int)MathF.Round(sy + MathF.Sin(a) * r * 0.72f); // 3/4 foreshortened ellipse
                sb.Draw(px, new Rectangle(dx - 1, dy - 1, 3, 2), col);
            }

            // Center crosshair target
            int cx = (int)MathF.Round(sx);
            int cy = (int)MathF.Round(sy);
            sb.Draw(px, new Rectangle(cx - 5, cy, 11, 1), col);
            sb.Draw(px, new Rectangle(cx, cy - 4, 1, 9), col);
        }

        // Team chevrons above living Arena bots
        var local = ArenaMatch.FindPlayer(ArenaMatch.LocalViewerSimId);
        foreach (var npc in _npcs)
        {
            if (!npc.IsArenaBot || npc.IsDead)
                continue;
            var bot = ArenaMatch.FindBot(npc.Id);
            if (bot is null || !bot.Alive)
                continue;

            bool isAlly = ArenaMatch.Config.IsTeamMode && local is not null && bot.Team == local.Team;
            Color badge = isAlly ? Palette.Named("sky") : Palette.Named("coral");
            int bx = PixelSnap.ToScreen(npc.X + Npc.BodyWidth * 0.5f, _camera.X);
            int by = PixelSnap.ToScreen(npc.Y - 12f, _camera.Y);
            DrawChevron(sb, px, bx, by, badge, isAlly);
        }
    }

    private static void DrawChevron(SpriteBatch sb, Texture2D px, int cx, int cy, Color col, bool pointingUp)
    {
        sb.Draw(px, new Rectangle(cx - 3, cy - 1, 7, 3), Palette.Black * 0.55f);
        if (pointingUp)
        {
            sb.Draw(px, new Rectangle(cx, cy - 1, 1, 1), col);
            sb.Draw(px, new Rectangle(cx - 1, cy, 3, 1), col);
            sb.Draw(px, new Rectangle(cx - 2, cy + 1, 5, 1), col);
        }
        else
        {
            sb.Draw(px, new Rectangle(cx - 2, cy - 1, 5, 1), col);
            sb.Draw(px, new Rectangle(cx - 1, cy, 3, 1), col);
            sb.Draw(px, new Rectangle(cx, cy + 1, 1, 1), col);
        }
    }
}
