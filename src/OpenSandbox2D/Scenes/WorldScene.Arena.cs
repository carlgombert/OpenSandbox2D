using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Malaya Sportivnaya Arena hooks on <see cref="WorldScene"/>: interactive lobby spots,
/// active match bots, team chevrons, mortar warning rings, Killer Camera Pan, and combat relay.
/// </summary>
public partial class WorldScene
{
    private WorldSpot? _nearbyArenaSpot;
    private readonly List<Npc> _arenaNpcs = new();
    private float _arenaPulse;
    private NavGrid? _flashlightNav;
    private float _flashlightOriginX;
    private float _flashlightOriginY;
    private float _flashlightAimAngle;
    private bool _flashlightBeamActive;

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
    public bool IsArenaFlashlightActive =>
        ArenaMatch is { } m && (m.Config.IsFlashlight || (m.Config.IsManhunt && !m.IsLocalViewerHunter));
    public bool IsArenaManhuntHunterView =>
        ArenaMatch is { Config.IsManhunt: true } m && m.IsLocalViewerHunter;
    public bool IsArenaLocalPlayerDead => ArenaMatch is not null && (ArenaMatch.FindPlayer(ArenaMatch.LocalViewerSimId) is { Alive: false } || _player.Health.IsDead);
    public CombatSystem ArenaCombat => _combat.System;
    public IReadOnlyList<Npc> ArenaSceneNpcs => _arenaNpcs;
    public NavGrid FlashlightNavGrid => _flashlightNav ??= new NavGrid(_map);
    private string LocalPlayerSpriteId =>
        ArenaMatch is { IsLocalViewerHunter: true } ? ArenaMatchState.ManhuntHunterSpriteId : "player";

    public void SyncArenaPlayerSprite() => _combat.Fx.PlayerSpriteId = LocalPlayerSpriteId;

    /// <summary>
    /// Collects ground-plane sight origins and aim angles for every living Hunted combatant (bots and
    /// remote LAN players) so Manhunt's Hunter view renders their sweeping flashlight beams and prey halos.
    /// </summary>
    public void CollectManhuntHuntedBeams(List<(float X, float Y, float AimAngle)> into)
    {
        into.Clear();
        if (ArenaMatch is { Config.IsManhunt: true })
            CollectFlashlightBeams(into, _ => true);
    }

    /// <summary>
    /// The other flashlights in a dark match that the local viewer sees: only teammates' (Flashlight TDM, and
    /// the other Hunted in Manhunt). An enemy's beam would give away where they are, so it stays dark; in
    /// free-for-all no other beam shows at all.
    /// </summary>
    public void CollectOtherFlashlightBeams(List<(float X, float Y, float AimAngle)> into)
    {
        into.Clear();
        if (IsArenaFlashlightActive)
            CollectFlashlightBeams(into, IsViewerTeammate);
    }

    /// <summary>A fighter on the local viewer's team (never in free-for-all modes).</summary>
    private bool IsViewerTeammate(ArenaCombatant? c)
    {
        if (ArenaMatch is not { } m || c is null || !m.Config.HasTeams)
            return false;
        var me = m.FindPlayer(m.LocalViewerSimId);
        return me is not null && c.Team != ArenaTeam.None && c.Team == me.Team &&
               !string.Equals(c.Key, me.Key, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether an Arena bot is drawn this frame: always outside the dark modes; in them, teammates always and
    /// anyone else only inside the viewer's own cone.
    /// </summary>
    internal bool IsArenaNpcShown(Npc npc)
    {
        if (!IsArenaFlashlightActive)
            return true;
        if (npc.IsArenaBot && ArenaMatch?.FindBot(npc.Id) is { } bot && IsViewerTeammate(bot))
            return true;
        return IsFlashlightEntityVisible(npc.X + Npc.BodyWidth * 0.5f, npc.Y + Npc.BodyHeight);
    }

    /// <summary>The same rule for a LAN player.</summary>
    internal bool IsArenaRemoteShown(OpenSandbox2D.Net.RemotePlayer rp)
    {
        if (!IsArenaFlashlightActive)
            return true;
        if (ArenaMatch?.FindPlayer(rp.NetId) is { } c && IsViewerTeammate(c))   // arena ids are net ids
            return true;
        return IsFlashlightEntityVisible(rp.X + Player.BodyWidth * 0.5f, rp.Y + Player.BodyHeight);
    }

    private void CollectFlashlightBeams(List<(float X, float Y, float AimAngle)> into, Func<ArenaCombatant, bool> include)
    {
        if (ArenaMatch is not { } m)
            return;

        foreach (var c in m.Combatants)
        {
            if (c.IsManhuntHunter || !c.Alive || !include(c))
                continue;

            if (c.IsBot)
            {
                for (int i = 0; i < _npcs.Count; i++)
                {
                    var npc = _npcs[i];
                    if (!npc.IsArenaBot || npc.IsDead || !string.Equals(npc.Id, c.BotId, StringComparison.OrdinalIgnoreCase))
                        continue;
                    float hx = npc.X + Npc.BodyWidth * 0.5f;
                    float hy = npc.Y + Npc.BodyHeight - ArenaFlashlight.SightOffsetAboveFeet;
                    float aim = npc.AimTargetX is { } ax && npc.AimTargetY is { } ay
                        ? MathF.Atan2(ay - (npc.Y + Npc.BodyHeight), ax - hx)
                        : c.AimAngle;
                    into.Add((hx, hy, aim));
                    break;
                }
            }
            else if (c.SimId != m.LocalViewerSimId)
            {
                foreach (var rp in RemotePlayers)
                {
                    // Arena ids are LAN net ids; rp.SimId is the world id (100 + net id).
                    if (rp.NetId != c.SimId || !OnThisMap(rp) || rp.State is not { Health: > 0 } s)
                        continue;
                    float hx = rp.X + Player.BodyWidth * 0.5f;
                    float hy = rp.Y + Player.BodyHeight - ArenaFlashlight.SightOffsetAboveFeet;
                    float dx = s.AimX - hx;
                    float dy = s.AimY - hy;
                    var facing = Enum.IsDefined(typeof(Facing), (int)s.Facing) ? (Facing)s.Facing : Facing.South;
                    float aim = dx * dx + dy * dy > 1f ? MathF.Atan2(dy, dx) : AngleFromFacing(facing);
                    into.Add((hx, hy, aim));
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Computes and caches the local viewer's flashlight origin, aim angle, and active state for this frame.
    /// Must be called before <see cref="DrawWorld"/> when <see cref="IsArenaFlashlightActive"/> is true.
    /// </summary>
    public void SyncFlashlightPose(out float originX, out float originY, out float aimAngle, out bool beamActive)
    {
        float footX = _player.X + Player.BodyWidth * 0.5f;
        float footY = _player.Y + Player.BodyHeight;
        originX = footX;
        originY = footY - ArenaFlashlight.SightOffsetAboveFeet;

        if (_combat.HasAim)
        {
            float dx = _combat.AimX - footX;
            float dy = _combat.AimY - (footY - _combat.Config.BulletHeight);
            aimAngle = dx * dx + dy * dy > 0.25f ? MathF.Atan2(dy, dx) : AngleFromFacing(_player.Facing);
        }
        else
        {
            aimAngle = AngleFromFacing(_player.Facing);
        }

        beamActive = !IsArenaLocalPlayerDead && ArenaMatch is { Phase: not ArenaMatchPhase.PostMatch };
        _flashlightOriginX = originX;
        _flashlightOriginY = originY;
        _flashlightAimAngle = aimAngle;
        _flashlightBeamActive = beamActive;

        if (ArenaMatch?.FindPlayer(ArenaMatch.LocalViewerSimId) is { } local)
            local.AimAngle = aimAngle;
    }

    internal bool IsFlashlightEntityVisible(float footX, float footY)
    {
        if (!IsArenaFlashlightActive)
            return true;
        if (!_flashlightBeamActive)
            return false;
        return ArenaFlashlight.CanSeeEntity(
            FlashlightNavGrid, _flashlightOriginX, _flashlightOriginY, _flashlightAimAngle, footX, footY);
    }

    internal bool IsFlashlightPointVisible(float wx, float wy)
    {
        if (!IsArenaFlashlightActive)
            return true;
        if (!_flashlightBeamActive)
            return false;
        return ArenaFlashlight.CanSeePointCandidate(
            FlashlightNavGrid, _flashlightOriginX, _flashlightOriginY, _flashlightAimAngle, wx, wy);
    }

    private static float AngleFromFacing(Facing f) => f switch
    {
        Facing.East => 0f,
        Facing.South => MathF.PI * 0.5f,
        Facing.West => MathF.PI,
        Facing.North => -MathF.PI * 0.5f,
        _ => 0f
    };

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

    /// <summary>LAN guest: a Mortar Strike shell the host already resolved lands here. Flash and sound only.</summary>
    public void ShowArenaExplosion(float x, float y, float radius) =>
        _combat.System.ShowExplosion(x, y, radius, "mortar");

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
        if (ArenaMatch.Config.IsManhunt)
            return local is { IsManhuntHunter: true } ? 1.18f : 1.0f;
        return local is null ? 1f : local.Perk.MoveSpeedScale;
    }

    private bool HandleArenaPreCombat(in PlayerIntent intent, float dt)
    {
        _arenaPulse += dt;
        ArenaScoreboardHeld = ArenaMatch is not null && intent.Scoreboard;

        if (ArenaMatch is null)
        {
            _combat.KeepGunDrawn = false;
            _combat.Fx.PlayerSpriteId = "player";
            return false;
        }

        _combat.Fx.PlayerSpriteId = LocalPlayerSpriteId;

        if (intent.LoadoutSwap && !ArenaMatch.Config.IsManhunt)
            OnArenaLoadoutRequested?.Invoke();

        var local = ArenaMatch.FindPlayer(ArenaMatch.LocalViewerSimId);
        // Always keep the local player's active Arena weapon equipped & visible (including during warmup!)
        if (local is not null && local.Alive)
        {
            // Battle Royale: the hotbar picks the weapon (Game1.Royale); 1-9 and the wheel are hotbar keys there.
            if (ArenaMatch.Phase == ArenaMatchPhase.Playing && !ArenaMatch.Config.IsBattleRoyale &&
                ArenaMatch.Config.Mode is not (ArenaModeKind.GunGame or ArenaModeKind.Manhunt))
            {
                // 1 swaps between primary and secondary; 2 still picks the secondary directly.
                if (intent.WeaponSlot == 1 || intent.HotbarScroll != 0) local.ActivePrimary = !local.ActivePrimary;
                else if (intent.WeaponSlot == 2 && local.ActivePrimary) local.ActivePrimary = false;
            }

            string wantedWeaponId = ArenaMatch.ActiveWeaponIdFor(local);
            if (wantedWeaponId.Length == 0)
                _combat.Equip(null);   // a heal in hand
            else if (_combat.System.Gun is null || !string.Equals(_combat.System.Gun.Weapon.Id, wantedWeaponId, StringComparison.OrdinalIgnoreCase))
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
            if (intent.QuickMelee && !_player.Health.IsDead && !ArenaMatch.Config.IsManhunt && _combat.System.Gun is not null)
                _combat.System.QuickMelee(_player, _map, intent.AimX, intent.AimY);
            if (intent.ActivateStreak && !_player.Health.IsDead && ArenaMatch.Config.AllowsKillstreaks)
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
        if (ArenaMatch is null || ArenaMatch.Config.UsesBlackoutDarkness)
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
            if (IsArenaFlashlightActive &&
                !IsFlashlightPointVisible(mortar.CenterX, mortar.CenterY) &&
                !IsFlashlightPointVisible(mortar.CenterX + mortar.Radius * 0.5f, mortar.CenterY) &&
                !IsFlashlightPointVisible(mortar.CenterX - mortar.Radius * 0.5f, mortar.CenterY) &&
                !IsFlashlightPointVisible(mortar.CenterX, mortar.CenterY + mortar.Radius * 0.5f) &&
                !IsFlashlightPointVisible(mortar.CenterX, mortar.CenterY - mortar.Radius * 0.5f))
                continue;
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
            if (!IsArenaNpcShown(npc))
                continue;

            bool isAlly = ArenaMatch.Config.HasTeams && local is not null && bot.Team == local.Team;
            Color badge = isAlly
                ? Palette.Named("sky")
                : bot.IsManhuntHunter ? Palette.Named("signalred") : Palette.Named("coral");
            int bx = PixelSnap.ToScreen(npc.X + Npc.BodyWidth * 0.5f, _camera.X);
            int by = PixelSnap.ToScreen(npc.Y - 12f, _camera.Y);
            DrawChevron(sb, px, bx, by, badge, isAlly);
        }

        // In Manhunt Hunter view, also mark living remote LAN Hunted players clearly in the dark
        if (IsArenaManhuntHunterView)
        {
            foreach (var rp in RemotePlayers)
            {
                if (!OnThisMap(rp) || rp.State is not { Health: > 0 })
                    continue;
                var c = ArenaMatch.FindPlayer(rp.NetId);
                if (c is null || !c.Alive || c.IsManhuntHunter)
                    continue;
                int bx = PixelSnap.ToScreen(rp.X + Player.BodyWidth * 0.5f, _camera.X);
                int by = PixelSnap.ToScreen(rp.Y - 12f, _camera.Y);
                DrawChevron(sb, px, bx, by, Palette.Named("coral"), pointingUp: false);
            }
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
