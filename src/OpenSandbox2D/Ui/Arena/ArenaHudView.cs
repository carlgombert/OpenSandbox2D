using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Arena;

/// <summary>
/// Dedicated COD-style Tactical Combat HUD styled with OpenSandbox2D's bevelled PanelStyle.Plaque:
/// - Top-Center: Score / Match Clock / Gun Game Tier plaque
/// - Top-Right: Clean Kill Feed
/// - Bottom-Left: Tactical Vitals plaque (HP bar, Ballistic Armor, Active Perk &amp; Streak)
/// - Bottom-Right: 3-Slot Killstreak Ladder + Held Weapon Sprite, Mag/Reload &amp; Primary/Secondary Strip
/// </summary>
public sealed class ArenaHudView
{
    private static readonly Rectangle TopBar = new(HudLayout.W / 2 - 108, 6, 216, 22);
    private static readonly Rectangle VitalsBox = new(8, 222, 134, 40);
    private static readonly Rectangle WeaponBox = new(320, 214, 152, 48);
    private static readonly Rectangle StreakStrip = new(320, 195, 152, 16);
    private static readonly Rectangle ReturnBtn = new(HudLayout.W / 2 - 58, 236, 116, 16);

    private readonly UiPainter _paint;
    private readonly IReadOnlyDictionary<string, Weapon> _weapons;
    private readonly ArenaCatalog _catalog;
    private string? _hover;
    private float _pulse;

    public ArenaHudView(UiPainter paint, IReadOnlyDictionary<string, Weapon> weapons, ArenaCatalog catalog)
    {
        _paint = paint;
        _weapons = weapons;
        _catalog = catalog;
    }

    public void Tick(float dt) => _pulse += dt;

    public bool HandlePostMatchInput(in UiInput ui, ArenaMatchState match)
    {
        if (match.Phase != ArenaMatchPhase.PostMatch)
            return false;
        _hover = ui.Over(ReturnBtn) ? "return" : null;
        return ui.Confirm || ui.Cancel || (ui.Click && _hover == "return");
    }

    public void DrawPixels(SpriteBatch sb, ArenaMatchState match, int localSimId, GunState? activeGun, bool showScoreboard)
    {
        using var seeThrough = ArenaHudStyle.Translucent(_paint);
        DrawHudPixels(sb, match, localSimId, activeGun, showScoreboard);
    }

    private void DrawHudPixels(SpriteBatch sb, ArenaMatchState match, int localSimId, GunState? activeGun, bool showScoreboard)
    {
        if (match.Config.IsBattleRoyale)
        {
            // Battle Royale draws its own HUD; this view keeps the death banner, Tab scoreboard and results.
            if (match.Phase == ArenaMatchPhase.PostMatch)
            {
                using (ArenaHudStyle.Solid(_paint))
                    DrawPostMatchPixels(sb, match);
                return;
            }
            if (match.Phase == ArenaMatchPhase.Playing && match.FindPlayer(localSimId) is { Alive: false })
                DrawDeathBarPixels(sb, match, match.FindPlayer(localSimId)!);
            if (showScoreboard)
                using (ArenaHudStyle.Solid(_paint))
                    DrawScoreboardPixels(sb, match, localSimId);
            return;
        }

        DrawTopBarPixels(sb, match);
        DrawKillFeedPixels(sb, match);

        if (match.Phase == ArenaMatchPhase.Warmup)
        {
            var box = match.Config.IsManhunt
                ? new Rectangle(HudLayout.W / 2 - 104, HudLayout.H / 2 - 30, 208, 54)
                : new Rectangle(HudLayout.W / 2 - 84, HudLayout.H / 2 - 26, 168, 44);
            _paint.Panel(sb, box, PanelStyle.Plaque);
            Color topAccent = match.Config.IsManhunt && match.IsHunter(match.FindPlayer(localSimId))
                ? Palette.Named("signalred")
                : Palette.Gold;
            _paint.Rect(sb, box.X + 2, box.Y + 1, box.Width - 4, 2, topAccent);
        }
        else if (match.Phase == ArenaMatchPhase.RoundEnd)
        {
            var box = new Rectangle(HudLayout.W / 2 - 116, HudLayout.H / 2 - 30, 232, 54);
            _paint.Panel(sb, box, PanelStyle.Plaque);
            _paint.Rect(sb, box.X + 2, box.Y + 1, box.Width - 4, 2, Palette.Gold);
        }
        else if (match.Phase == ArenaMatchPhase.PostMatch)
        {
            using (ArenaHudStyle.Solid(_paint))
                DrawPostMatchPixels(sb, match);
            return;
        }

        var local = match.FindPlayer(localSimId);
        if (local is not null && local.Alive)
        {
            DrawVitalsPixels(sb, match, local);
            DrawWeaponAndStreaksPixels(sb, match, local, activeGun);
        }
        else if (match.Phase == ArenaMatchPhase.Playing && local is not null)
        {
            DrawDeathBarPixels(sb, match, local);
        }

        if (showScoreboard)
            using (ArenaHudStyle.Solid(_paint))
                DrawScoreboardPixels(sb, match, localSimId);
    }

    public void DrawText(in UiText t, ArenaMatchState match, int localSimId, GunState? activeGun, bool showScoreboard)
    {
        if (match.Config.IsBattleRoyale)
        {
            if (match.Phase == ArenaMatchPhase.PostMatch)
            {
                DrawPostMatchText(t, match, localSimId);
                return;
            }
            if (match.Phase == ArenaMatchPhase.Playing && match.FindPlayer(localSimId) is { Alive: false } dead)
                DrawDeathBarText(t, match, dead);
            if (showScoreboard)
                DrawScoreboardText(t, match, localSimId);
            return;
        }

        DrawTopBarText(t, match, localSimId);
        DrawKillFeedText(t, match);

        if (match.Phase == ArenaMatchPhase.Warmup)
        {
            int count = Math.Max(1, (int)MathF.Ceiling(match.PhaseTimer));
            if (match.Config.IsManhunt)
            {
                bool isPiggy = match.IsHunter(match.FindPlayer(localSimId));
                t.Draw($"MANHUNT  ·  ROUND {match.RoundNumber}  (BEST OF 3)",
                    HudLayout.W / 2, HudLayout.H / 2 - 23, HudLayout.Tiny, Palette.Gold, TextAlign.Center);
                string roleLine = isPiggy
                    ? "YOU ARE PIGGY  —  HUNT THEM ALL"
                    : "YOU ARE HUNTED  —  SURVIVE PIGGY";
                t.Draw(roleLine, HudLayout.W / 2, HudLayout.H / 2 - 12, HudLayout.Small,
                    isPiggy ? Palette.Named("coral") : Palette.Named("sky"), TextAlign.Center);
                t.Draw($"ROUND STARTS IN {count}", HudLayout.W / 2, HudLayout.H / 2 + 2, 9.5f, Palette.Paper, TextAlign.Center);
            }
            else
            {
                string modeHeader = match.Config.IsFlashlight && match.Config.Mode != ArenaModeKind.Flashlight
                    ? $"{ArenaMatchConfig.ModeName(match.Config.Mode).ToUpperInvariant()} · FLASHLIGHT"
                    : ArenaMatchConfig.ModeName(match.Config.Mode).ToUpperInvariant();
                t.Draw(modeHeader, HudLayout.W / 2, HudLayout.H / 2 - 19, HudLayout.Tiny, Palette.Gold, TextAlign.Center);
                t.Draw($"MATCH STARTS IN {count}", HudLayout.W / 2, HudLayout.H / 2 - 5, 9.5f, Palette.Paper, TextAlign.Center);
            }
        }
        else if (match.Phase == ArenaMatchPhase.RoundEnd)
        {
            int nextSecs = Math.Max(1, (int)MathF.Ceiling(match.PhaseTimer));
            t.Draw(match.RoundHeadline, HudLayout.W / 2, HudLayout.H / 2 - 22, HudLayout.Small, Palette.Gold, TextAlign.Center);
            t.Draw($"HUNTED {match.AlphaScore}  -  {match.BravoScore} PIGGY",
                HudLayout.W / 2, HudLayout.H / 2 - 7, HudLayout.Body, Palette.Paper, TextAlign.Center);
            t.Draw($"Next round in {nextSecs}s", HudLayout.W / 2, HudLayout.H / 2 + 10, HudLayout.Tiny, Palette.Named("fog"), TextAlign.Center);
        }
        else if (match.Phase == ArenaMatchPhase.PostMatch)
        {
            DrawPostMatchText(t, match, localSimId);
            return;
        }

        var local = match.FindPlayer(localSimId);
        if (local is not null && local.Alive)
        {
            DrawVitalsText(t, match, local);
            DrawWeaponAndStreaksText(t, match, local, activeGun);
        }
        else if (match.Phase == ArenaMatchPhase.Playing && local is not null)
        {
            DrawDeathBarText(t, match, local);
        }

        if (showScoreboard)
            DrawScoreboardText(t, match, localSimId);
    }

    // ------------------------------------------------------------------ Death banner (every mode)

    private static readonly Rectangle DeathBar = new(HudLayout.W / 2 - 130, HudLayout.H - 58, 260, 46);

    private void DrawDeathBarPixels(SpriteBatch sb, ArenaMatchState match, ArenaCombatant local)
    {
        _paint.Panel(sb, DeathBar, PanelStyle.Plaque);
        _paint.Rect(sb, DeathBar.X + 2, DeathBar.Y + 1, DeathBar.Width - 4, 2, Palette.Named("coral"));
        if (local.KillerHealthAtKill >= 0)
        {
            // The killer's health at the moment of the kill, as a small bar under the name.
            int max = Math.Max(1, local.KillerMaxHealthAtKill);
            var hb = new Rectangle(DeathBar.X + 60, DeathBar.Y + 19, DeathBar.Width - 120, 4);
            _paint.Rect(sb, hb, Palette.Named("night"));
            _paint.Rect(sb, hb.X, hb.Y, (int)(hb.Width * Math.Clamp(local.KillerHealthAtKill / (float)max, 0f, 1f)), hb.Height,
                Palette.Named("signalgreen"));
            if (local.KillerArmorAtKill > 0)
            {
                float a = Math.Clamp(local.KillerArmorAtKill / 100f, 0f, 1f);
                _paint.Rect(sb, hb.X, hb.Y - 2, (int)(hb.Width * a), 2,
                    match.Config.IsBattleRoyale ? Palette.Named("neonblue") : Palette.Named("silver"));
            }
        }
        if (!match.Config.IsManhunt && !match.Config.IsBattleRoyale)
        {
            float pct = 1f - Math.Clamp(local.RespawnTimer / ArenaMatchState.RespawnSeconds, 0f, 1f);
            _paint.Rect(sb, DeathBar.X + 10, DeathBar.Bottom - 6, (int)((DeathBar.Width - 20) * pct), 3, Palette.Gold);
        }
    }

    private void DrawDeathBarText(in UiText t, ArenaMatchState match, ArenaCombatant local)
    {
        int cx = DeathBar.Center.X;
        float cy = DeathBar.Y + 5;
        string by = string.IsNullOrWhiteSpace(local.KillerCamName) ? "ELIMINATED"
            : $"ELIMINATED BY {local.KillerCamName.ToUpperInvariant()}  ·  {local.KillerCamWeapon}";
        t.Draw(by, cx, cy, HudLayout.Small, Palette.Named("coral"), TextAlign.Center);
        if (local.KillerHealthAtKill >= 0)
        {
            string armorWord = match.Config.IsBattleRoyale ? "SHIELD" : "ARMOR";
            string left = $"{local.KillerHealthAtKill} HP";
            if (local.KillerArmorAtKill > 0)
                left += $"  ·  {local.KillerArmorAtKill} {armorWord}";
            t.Draw("THEY HAD", DeathBar.X + 56, cy + 12, HudLayout.Tiny, Palette.Named("tan"), TextAlign.Right);
            t.Draw(left, DeathBar.Right - 56, cy + 12, HudLayout.Tiny, Palette.Paper);
        }
        string sub = match.Config.IsBattleRoyale
            ? $"You placed #{Math.Max(1, local.Royale?.Placement ?? 0)} of {match.RoyaleFieldSize}  ·  Tab for standings"
            : match.Config.IsManhunt
                ? $"Waiting for round end  ·  {match.AliveHuntedCount}/{match.TotalHuntedCount} Hunted alive"
                : $"Respawning in {MathF.Ceiling(MathF.Max(0.1f, local.RespawnTimer)):0}s";
        t.Draw(sub, cx, cy + 25, HudLayout.Tiny, Palette.Paper, TextAlign.Center);
    }

    // ------------------------------------------------------------------ Bottom-Left Tactical Vitals

    private void DrawVitalsPixels(SpriteBatch sb, ArenaMatchState match, ArenaCombatant local)
    {
        Color teamCol = !match.Config.HasTeams ? Palette.Gold
            : local.IsManhuntHunter ? Palette.Named("signalred")
            : local.Team == ArenaTeam.Bravo ? Palette.Named("coral") : Palette.Named("sky");

        _paint.Panel(sb, VitalsBox, PanelStyle.Plaque);
        _paint.Rect(sb, VitalsBox.X + 1, VitalsBox.Y + 2, 3, VitalsBox.Height - 4, teamCol);

        float hpPct = Math.Clamp(local.Health / (float)Math.Max(1, local.MaxHealth), 0f, 1f);
        bool lowHp = hpPct <= 0.30f;
        bool regening = !match.Config.Hardcore && !(match.Config.IsManhunt && local.IsManhuntHunter) &&
            local.Health < local.MaxHealth &&
            local.TimeSinceDamaged >= ArenaMatchState.BaseRegenDelay * local.Perk.RegenDelayScale;

        var hpTrack = new Rectangle(VitalsBox.X + 9, VitalsBox.Y + 7, 88, 8);
        _paint.Rect(sb, hpTrack, Palette.Named("soot"));
        Color hpCol = lowHp
            ? (MathF.Sin(_pulse * 12f) > 0f ? Palette.Named("signalred") : Palette.Named("coral"))
            : hpPct <= 0.55f ? Palette.Named("amber")
            : Palette.Named("olive");
        int hpFill = Math.Max(hpPct > 0f ? 2 : 0, (int)MathF.Round(hpTrack.Width * hpPct));
        if (hpFill > 0)
        {
            _paint.Rect(sb, hpTrack.X, hpTrack.Y, hpFill, hpTrack.Height, hpCol);
            _paint.Rect(sb, hpTrack.X, hpTrack.Y, hpFill, 2, Palette.White * (regening ? 0.45f : 0.22f));
        }

        var arTrack = new Rectangle(VitalsBox.X + 9, VitalsBox.Y + 18, 88, 5);
        _paint.Rect(sb, arTrack, Palette.Named("soot") * 0.9f);
        if (local.ArmorHp > 0)
        {
            float arPct = Math.Clamp(local.ArmorHp / (float)Math.Max(1, local.MaxArmorHp), 0f, 1f);
            int arFill = Math.Max(2, (int)MathF.Round(arTrack.Width * arPct));
            _paint.Rect(sb, arTrack.X, arTrack.Y, arFill, arTrack.Height, Palette.Named("sky"));
            _paint.Rect(sb, arTrack.X, arTrack.Y, arFill, 1, Palette.White * 0.35f);
        }

        _paint.Rect(sb, VitalsBox.X + 6, VitalsBox.Y + 26, VitalsBox.Width - 12, 1, Palette.Named("coal"));
    }

    private void DrawVitalsText(in UiText t, ArenaMatchState match, ArenaCombatant local)
    {
        float hpPct = local.Health / (float)Math.Max(1, local.MaxHealth);
        Color hpTxt = hpPct <= 0.30f ? Palette.Named("coral") : Palette.Paper;
        t.Draw($"{local.Health}", VitalsBox.Right - 7, VitalsBox.Y + 6, HudLayout.Body, hpTxt, TextAlign.Right);

        if (local.ArmorHp > 0)
            t.Draw($"+{local.ArmorHp}", VitalsBox.Right - 7, VitalsBox.Y + 16.5f, HudLayout.Tiny, Palette.Named("sky"), TextAlign.Right);
        else if (match.Config.Hardcore)
            t.Draw("HC", VitalsBox.Right - 7, VitalsBox.Y + 16.5f, HudLayout.Tiny, Palette.Named("coral"), TextAlign.Right);

        if (match.Config.IsManhunt)
        {
            string roleTag = local.IsManhuntHunter ? "PIGGY · HUNTER" : "HUNTED";
            Color roleCol = local.IsManhuntHunter ? Palette.Named("coral") : Palette.Named("sky");
            t.Draw(roleTag, VitalsBox.X + 9, VitalsBox.Y + 29, HudLayout.Tiny, roleCol);
            t.Draw($"{match.AliveHuntedCount}/{match.TotalHuntedCount} ALIVE", VitalsBox.Right - 7, VitalsBox.Y + 29,
                HudLayout.Tiny, Palette.Gold, TextAlign.Right);
        }
        else
        {
            t.Draw(local.Perk.ShortTag, VitalsBox.X + 9, VitalsBox.Y + 29, HudLayout.Tiny, Palette.Gold);
            string streakTxt = local.CurrentStreak > 0 ? $"STREAK {local.CurrentStreak}"
                : (match.Config.IsTeamMode ? local.Team.ToString().ToUpperInvariant() : "SOLO");
            t.Draw(streakTxt, VitalsBox.Right - 7, VitalsBox.Y + 29, HudLayout.Tiny,
                local.CurrentStreak >= 3 ? Palette.Gold : Palette.Named("fog"), TextAlign.Right);
        }
    }

    // ------------------------------------------------------------------ Bottom-Right Weapon, Ammo & Streaks

    private void DrawWeaponAndStreaksPixels(SpriteBatch sb, ArenaMatchState match, ArenaCombatant local, GunState? activeGun)
    {
        if (match.Config.AllowsKillstreaks)
        {
            _paint.Panel(sb, StreakStrip, PanelStyle.Plaque);
            bool[] ready = { local.UavReady, local.FlakReady, local.MortarReady };
            int[] reqs = { 3, 5, 7 };
            for (int i = 0; i < 3; i++)
            {
                var cell = new Rectangle(StreakStrip.X + 3 + i * 49, StreakStrip.Y + 2, 47, 12);
                bool isReady = ready[i];
                bool near = !isReady && local.CurrentStreak > 0 && local.CurrentStreak < reqs[i];
                Color bg = isReady
                    ? Palette.Gold * (0.28f + 0.14f * MathF.Sin(_pulse * 8f))
                    : Palette.Named("soot") * 0.85f;
                _paint.Rect(sb, cell, bg);
                if (isReady)
                    _paint.Outline(sb, cell, Palette.Gold);
                else if (near)
                {
                    float frac = Math.Clamp(local.CurrentStreak / (float)reqs[i], 0f, 1f);
                    _paint.Rect(sb, cell.X, cell.Bottom - 2, (int)(cell.Width * frac), 2, Palette.Named("amber") * 0.85f);
                }
            }
        }

        _paint.Panel(sb, WeaponBox, PanelStyle.Plaque);

        // Held weapon sprite tucked cleanly into left showcase bay (max 68x16)
        string wid = activeGun?.Weapon.Id ?? match.ActiveWeaponIdFor(local);
        if (_weapons.TryGetValue(wid, out var w) && !string.IsNullOrEmpty(w.Sprite) &&
            _paint.Sprites.TryGet(w.Sprite, out var tex))
        {
            int scale = (tex.Width * 2 <= 68 && tex.Height * 2 <= 18) ? 2 : 1;
            int dw = tex.Width * scale;
            int dh = tex.Height * scale;
            int dx = WeaponBox.X + 8;
            int dy = WeaponBox.Y + 15 + (18 - dh) / 2;
            sb.Draw(tex, new Rectangle(dx, dy, dw, dh), Color.White * _paint.Alpha);
        }

        if (activeGun is { IsReloading: true })
        {
            var bar = new Rectangle(WeaponBox.X + 8, WeaponBox.Y + 32, WeaponBox.Width - 16, 3);
            _paint.Rect(sb, bar, Palette.Named("soot"));
            int fill = Math.Max(2, (int)(bar.Width * Math.Clamp(activeGun.ReloadProgress, 0f, 1f)));
            _paint.Rect(sb, bar.X, bar.Y, fill, bar.Height, Palette.Gold);
        }

        // Bottom divider + Primary/Secondary highlight
        _paint.Rect(sb, WeaponBox.X + 5, WeaponBox.Bottom - 13, WeaponBox.Width - 10, 1, Palette.Named("coal"));
        if (match.Config.Mode is not (ArenaModeKind.GunGame or ArenaModeKind.Manhunt))
        {
            var hl = local.ActivePrimary
                ? new Rectangle(WeaponBox.X + 5, WeaponBox.Bottom - 12, 70, 9)
                : new Rectangle(WeaponBox.X + 77, WeaponBox.Bottom - 12, 70, 9);
            _paint.Rect(sb, hl, Palette.Gold * 0.24f);
        }
    }

    private void DrawWeaponAndStreaksText(in UiText t, ArenaMatchState match, ArenaCombatant local, GunState? activeGun)
    {
        if (match.Config.AllowsKillstreaks)
        {
            string[] names = { "3 UAV", "5 FLAK", "7 MORTAR" };
            bool[] ready = { local.UavReady, local.FlakReady, local.MortarReady };
            for (int i = 0; i < 3; i++)
            {
                int cx = StreakStrip.X + 26 + i * 49;
                t.Draw(names[i], cx, StreakStrip.Y + 4.5f, HudLayout.Tiny,
                    ready[i] ? Palette.Gold : Palette.Named("fog") * 0.78f, TextAlign.Center);
            }
        }

        string wid = activeGun?.Weapon.Id ?? match.ActiveWeaponIdFor(local);
        _weapons.TryGetValue(wid, out var w);
        string wName = w?.Name ?? wid;
        if (wName.Length > 14) wName = wName[..14];

        // Top line: Weapon Name (left) + Ammo (right) — never overlaps!
        t.Draw(wName, WeaponBox.X + 8, WeaponBox.Y + 4.5f, HudLayout.Small, Palette.Gold);

        if (w is { IsMelee: true })
        {
            t.Draw("MELEE", WeaponBox.Right - 8, WeaponBox.Y + 4f, HudLayout.Small, Palette.Paper, TextAlign.Right);
        }
        else if (activeGun is { IsReloading: true })
        {
            t.Draw("RELOAD", WeaponBox.Right - 8, WeaponBox.Y + 4f, HudLayout.Small, Palette.Gold, TextAlign.Right);
        }
        else if (activeGun is not null)
        {
            bool low = activeGun.Ammo <= Math.Max(1, activeGun.Weapon.MagazineSize / 4);
            t.Draw($"{activeGun.Ammo}/{activeGun.Weapon.MagazineSize}", WeaponBox.Right - 8, WeaponBox.Y + 4f,
                HudLayout.Body, low ? Palette.Named("coral") : Palette.Paper, TextAlign.Right);
        }

        // Middle-right line: Fire Mode badge cleanly beside the weapon sprite
        if (w is not null)
            t.Draw(LoadoutCatalog.FireModeTag(w), WeaponBox.Right - 8, WeaponBox.Y + 19f, HudLayout.Tiny, Palette.Named("fog"), TextAlign.Right);

        // Bottom strip: Manhunt role gear / Gun Game next tier / Primary & Secondary
        if (match.Config.IsManhunt)
        {
            string gearTxt = local.IsManhuntHunter ? "BUTCHER KNIFE  ·  NIGHT SIGHT" : "PISTOL  ·  FLASHLIGHT CONE";
            Color gearCol = local.IsManhuntHunter ? Palette.Named("coral") : Palette.Gold;
            t.Draw(gearTxt, WeaponBox.Center.X, WeaponBox.Bottom - 10.5f, HudLayout.Tiny, gearCol, TextAlign.Center);
        }
        else if (match.Config.Mode == ArenaModeKind.GunGame)
        {
            int nextTier = local.GunGameTier + 1;
            string nextTxt = nextTier < _catalog.GunGameLadder.Count
                ? $"NEXT: {(_weapons.TryGetValue(_catalog.GunGameLadder[nextTier], out var nw) ? nw.Name : _catalog.GunGameLadder[nextTier])}"
                : "FINAL TIER — KNIFE WIN";
            t.Draw(nextTxt, WeaponBox.Center.X, WeaponBox.Bottom - 10.5f, HudLayout.Tiny, Palette.Gold, TextAlign.Center);
        }
        else
        {
            var (priId, secId) = match.EffectiveWeaponsFor(local);
            string priName = _weapons.TryGetValue(priId, out var pw) ? pw.Name : priId;
            string secName = _weapons.TryGetValue(secId, out var sw) ? sw.Name : secId;
            if (priName.Length > 13) priName = priName[..13];
            if (secName.Length > 13) secName = secName[..13];
            t.Draw(priName, WeaponBox.X + 40, WeaponBox.Bottom - 10.5f, HudLayout.Tiny,
                local.ActivePrimary ? Palette.Gold : Palette.Named("fog"), TextAlign.Center);
            t.Draw(secName, WeaponBox.X + 112, WeaponBox.Bottom - 10.5f, HudLayout.Tiny,
                !local.ActivePrimary ? Palette.Gold : Palette.Named("fog"), TextAlign.Center);
        }
    }

    // ------------------------------------------------------------------ Top Bar

    private void DrawTopBarPixels(SpriteBatch sb, ArenaMatchState match)
    {
        _paint.Panel(sb, TopBar, PanelStyle.Plaque);
        if (match.Config.HasTeams)
        {
            _paint.Rect(sb, TopBar.X + 3, TopBar.Y + 3, 66, TopBar.Height - 6, Palette.Named("sky") * 0.25f);
            _paint.Rect(sb, TopBar.Right - 69, TopBar.Y + 3, 66, TopBar.Height - 6, Palette.Named("coral") * 0.25f);
        }
    }

    private void DrawTopBarText(in UiText t, ArenaMatchState match, int localSimId)
    {
        int mins = (int)match.TimeRemaining / 60;
        int secs = (int)match.TimeRemaining % 60;
        string clock = $"{mins}:{secs:00}";
        int cx = TopBar.Center.X;

        if (match.Config.Mode == ArenaModeKind.Manhunt)
        {
            t.Draw($"HUNTED {match.AlphaScore}", TopBar.X + 36, 11.5f, HudLayout.Small, Palette.Named("sky"), TextAlign.Center);
            t.Draw($"R{match.RoundNumber} · {clock}", cx, 11.5f, HudLayout.Small, Palette.Paper, TextAlign.Center);
            t.Draw($"{match.BravoScore} PIGGY", TopBar.Right - 36, 11.5f, HudLayout.Small, Palette.Named("coral"), TextAlign.Center);
        }
        else if (match.Config.Mode == ArenaModeKind.TeamDeathmatch)
        {
            t.Draw($"ALPHA {match.AlphaScore}", TopBar.X + 36, 11.5f, HudLayout.Small, Palette.Named("sky"), TextAlign.Center);
            t.Draw(clock, cx, 11f, HudLayout.Body, Palette.Paper, TextAlign.Center);
            t.Draw($"{match.BravoScore} BRAVO", TopBar.Right - 36, 11.5f, HudLayout.Small, Palette.Named("coral"), TextAlign.Center);
        }
        else if (match.Config.Mode == ArenaModeKind.GunGame)
        {
            var local = match.FindPlayer(localSimId);
            int tier = (local?.GunGameTier ?? 0) + 1;
            string wid = local is not null ? match.ActiveWeaponIdFor(local) : "pistol";
            string wname = _weapons.TryGetValue(wid, out var w) ? w.Name : wid;
            if (wname.Length > 11) wname = wname[..11];
            t.Draw($"TIER {tier}/{_catalog.GunGameLadder.Count}", TopBar.X + 38, 12, HudLayout.Small, Palette.Gold, TextAlign.Center);
            t.Draw(clock, cx, 11.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
            t.Draw(wname, TopBar.Right - 38, 12.5f, HudLayout.Tiny, Palette.Paper, TextAlign.Center);
        }
        else
        {
            var local = match.FindPlayer(localSimId);
            var leader = match.RankedStandings().FirstOrDefault();
            t.Draw($"YOU {local?.Kills ?? 0}", TopBar.X + 36, 12, HudLayout.Small, Palette.Gold, TextAlign.Center);
            t.Draw(clock, cx, 11.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
            t.Draw($"TOP {leader?.Kills ?? 0}/{match.Config.ScoreLimit}", TopBar.Right - 36, 12, HudLayout.Small, Palette.Named("coral"), TextAlign.Center);
        }
    }

    // ------------------------------------------------------------------ Kill Feed

    private void DrawKillFeedPixels(SpriteBatch sb, ArenaMatchState match)
    {
        int y = 8;
        foreach (var e in match.KillFeed)
        {
            float alpha = Math.Clamp(e.Remaining / 1.0f, 0f, 1f);
            _paint.Rect(sb, HudLayout.W - 144, y, 138, 11, Palette.Named("night") * (0.78f * alpha));
            Color stripe = e.KillerTeam == ArenaTeam.Bravo ? Palette.Named("coral") : e.KillerTeam == ArenaTeam.Alpha ? Palette.Named("sky") : Palette.Gold;
            _paint.Rect(sb, HudLayout.W - 8, y, 2, 11, stripe * alpha);
            y += 13;
        }
    }

    private void DrawKillFeedText(in UiText t, ArenaMatchState match)
    {
        float y = 9.5f;
        foreach (var e in match.KillFeed)
        {
            float alpha = Math.Clamp(e.Remaining / 1.0f, 0f, 1f);
            string tag = e.Demoted ? " [DEMOTED]" : e.Headshot ? " [HS]" : e.Melee ? " [MELEE]" : "";
            string line = $"{e.KillerName} [{e.WeaponName}] {e.VictimName}{tag}";
            if (line.Length > 30) line = line[..30];
            Color col = e.Demoted ? Palette.Named("coral") : e.Headshot ? Palette.Gold : Palette.Paper;
            t.Draw(line, HudLayout.W - 11, y, HudLayout.Tiny, col * alpha, TextAlign.Right);
            y += 13;
        }
    }

    // ------------------------------------------------------------------ Scoreboard

    private void DrawScoreboardPixels(SpriteBatch sb, ArenaMatchState match, int localSimId)
    {
        var box = new Rectangle(60, 40, 360, 188);
        _paint.Panel(sb, box);
        _paint.Header(sb, box);

        var rows = match.RankedStandings();
        int ry = box.Y + 34;
        for (int i = 0; i < Math.Min(10, rows.Count); i++)
        {
            var c = rows[i];
            bool isLocal = !c.IsBot && c.SimId == localSimId;
            if (isLocal)
                _paint.Rect(sb, box.X + 8, ry - 1, box.Width - 16, 13, Palette.Gold * 0.20f);
            else if (i % 2 == 0)
                _paint.Rect(sb, box.X + 8, ry - 1, box.Width - 16, 13, Palette.Named("soot") * 0.55f);
            Color stripe = !match.Config.HasTeams ? Palette.Gold
                : c.IsManhuntHunter ? Palette.Named("signalred")
                : c.Team == ArenaTeam.Bravo ? Palette.Named("coral") : Palette.Named("sky");
            _paint.Rect(sb, box.X + 8, ry, 3, 11, stripe);
            ry += 14;
        }
    }

    private void DrawScoreboardText(in UiText t, ArenaMatchState match, int localSimId)
    {
        var box = new Rectangle(60, 40, 360, 188);
        string sbMode = match.Config.IsFlashlight && match.Config.Mode != ArenaModeKind.Flashlight
            ? $"{ArenaMatchConfig.ModeName(match.Config.Mode).ToUpperInvariant()} · FLASHLIGHT"
            : ArenaMatchConfig.ModeName(match.Config.Mode).ToUpperInvariant();
        t.Draw($"{sbMode}  ·  {match.MapDef.NameEn.ToUpperInvariant()}",
            box.X + 12, box.Y + 5.5f, 7.5f, Palette.Gold);

        var tan = Palette.Named("tan");
        int hy = box.Y + 22;
        if (match.Config.IsBattleRoyale)
        {
            DrawRoyaleScoreboardText(t, match, localSimId, box, hy);
            return;
        }
        t.Draw("FIGHTER", box.X + 16, hy, HudLayout.Tiny, tan);
        t.Draw(match.Config.Mode == ArenaModeKind.GunGame ? "TIER" : "KILLS", box.X + 196, hy, HudLayout.Tiny, tan, TextAlign.Right);
        t.Draw("DEATHS", box.X + 242, hy, HudLayout.Tiny, tan, TextAlign.Right);
        t.Draw("HS", box.X + 278, hy, HudLayout.Tiny, tan, TextAlign.Right);
        t.Draw("STREAK", box.X + 320, hy, HudLayout.Tiny, tan, TextAlign.Right);
        t.Draw("K/D", box.Right - 12, hy, HudLayout.Tiny, tan, TextAlign.Right);

        var rows = match.RankedStandings();
        int ry = box.Y + 34;
        for (int i = 0; i < Math.Min(10, rows.Count); i++)
        {
            var c = rows[i];
            bool isLocal = !c.IsBot && c.SimId == localSimId;
            Color col = isLocal ? Palette.Gold : c.IsManhuntHunter ? Palette.Named("coral") : Palette.Paper;
            string tag = c.IsManhuntHunter
                ? (c.IsBot ? $"{c.Name} [HUNTER·BOT]" : $"{c.Name} [HUNTER]")
                : (c.IsBot ? $"{c.Name} [BOT]" : c.Name);
            t.Draw(tag, box.X + 16, ry, HudLayout.Small, col);
            int primaryVal = match.Config.Mode == ArenaModeKind.GunGame ? c.GunGameTier : c.Kills;
            t.Draw(primaryVal.ToString(), box.X + 196, ry, HudLayout.Small, col, TextAlign.Right);
            t.Draw(c.Deaths.ToString(), box.X + 242, ry, HudLayout.Small, col, TextAlign.Right);
            t.Draw(c.Headshots.ToString(), box.X + 278, ry, HudLayout.Small, col, TextAlign.Right);
            t.Draw(c.BestStreak.ToString(), box.X + 320, ry, HudLayout.Small, col, TextAlign.Right);
            t.Draw($"{c.KdRatio:0.00}", box.Right - 12, ry, HudLayout.Small, col, TextAlign.Right);
            ry += 14;
        }
    }

    private static void DrawRoyaleScoreboardText(in UiText t, ArenaMatchState match, int localSimId, Rectangle box, int hy)
    {
        var tan = Palette.Named("tan");
        t.Draw($"{match.RoyaleAliveCount} OF {match.RoyaleFieldSize} STANDING", box.Right - 12, box.Y + 5.5f, 7.5f, Palette.Paper, TextAlign.Right);
        t.Draw("PLACE  FIGHTER", box.X + 16, hy, HudLayout.Tiny, tan);
        t.Draw("KILLS", box.X + 236, hy, HudLayout.Tiny, tan, TextAlign.Right);
        t.Draw("DAMAGE", box.X + 290, hy, HudLayout.Tiny, tan, TextAlign.Right);
        t.Draw("STATUS", box.Right - 12, hy, HudLayout.Tiny, tan, TextAlign.Right);
        var rows = match.RankedStandings();
        int ry = box.Y + 34;
        for (int i = 0; i < Math.Min(10, rows.Count); i++)
        {
            var c = rows[i];
            bool isLocal = !c.IsBot && c.SimId == localSimId;
            Color col = isLocal ? Palette.Gold : c.Alive ? Palette.Paper : Palette.Named("fog");
            string place = c.Alive ? "--" : $"#{c.Royale?.Placement ?? i + 1}";
            t.Draw($"{place,-4} {c.Name}", box.X + 16, ry, HudLayout.Small, col);
            t.Draw(c.Kills.ToString(), box.X + 236, ry, HudLayout.Small, col, TextAlign.Right);
            t.Draw((c.Royale?.DamageDealt ?? 0).ToString(), box.X + 290, ry, HudLayout.Small, col, TextAlign.Right);
            t.Draw(c.Alive ? "ALIVE" : "OUT", box.Right - 12, ry, HudLayout.Small, c.Alive ? Palette.Named("signalgreen") : col, TextAlign.Right);
            ry += 14;
        }
    }

    // ------------------------------------------------------------------ Post-Match Summary

    private void DrawPostMatchPixels(SpriteBatch sb, ArenaMatchState match)
    {
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.68f);
        var panel = new Rectangle(30, 14, 420, 244);
        _paint.Panel(sb, panel);
        _paint.Header(sb, panel);

        var awards = match.PostMatchAwards;
        int count = Math.Min(4, awards.Count);
        if (count > 0)
        {
            int cardW = 94;
            int startX = panel.X + 12;
            for (int i = 0; i < count; i++)
            {
                var r = new Rectangle(startX + i * (cardW + 6), 54, cardW, 34);
                _paint.Rect(sb, r, Palette.Named("night"));
                _paint.Rect(sb, r.X, r.Y, r.Width, 2, Palette.Gold);
                _paint.Outline(sb, r, Palette.Named("coal"));
            }
        }

        var table = new Rectangle(42, 94, 396, 98);
        _paint.Rect(sb, table, Palette.Named("night"));
        _paint.Outline(sb, table, Palette.Named("coal"));

        var purse = new Rectangle(42, 198, 396, 30);
        _paint.Rect(sb, purse, Palette.Named("night"));
        _paint.Rect(sb, purse.X, purse.Y, 3, purse.Height, Palette.Gold);
        _paint.Outline(sb, purse, Palette.Gold * 0.8f);

        _paint.Button(sb, ReturnBtn, true, _hover == "return");
    }

    private void DrawPostMatchText(in UiText t, ArenaMatchState match, int localSimId)
    {
        t.Draw("MATCH COMPLETE", 42, 19.5f, 8f, Palette.Gold);
        t.Draw(match.WinnerHeadline, HudLayout.W / 2, 36, 9.5f, Palette.Paper, TextAlign.Center);

        var awards = match.PostMatchAwards;
        int count = Math.Min(4, awards.Count);
        for (int i = 0; i < count; i++)
        {
            int cx = 42 + i * 100 + 47;
            t.Draw(awards[i].Title, cx, 58, HudLayout.Tiny, Palette.Gold, TextAlign.Center);
            t.Draw(awards[i].WinnerName, cx, 68, HudLayout.Small, Palette.Paper, TextAlign.Center);
            t.Draw(awards[i].Detail, cx, 78, HudLayout.Tiny, Palette.Named("fog"), TextAlign.Center);
        }

        var rows = match.RankedStandings();
        var tan = Palette.Named("tan");
        if (match.Config.IsBattleRoyale)
        {
            t.Draw("PLACE  FIGHTER", 48, 98, HudLayout.Tiny, tan);
            t.Draw("KILLS", 280, 98, HudLayout.Tiny, tan, TextAlign.Right);
            t.Draw("DAMAGE", 340, 98, HudLayout.Tiny, tan, TextAlign.Right);
            t.Draw("SURVIVED", 430, 98, HudLayout.Tiny, tan, TextAlign.Right);
            int by = 110;
            for (int i = 0; i < Math.Min(6, rows.Count); i++)
            {
                var c = rows[i];
                bool isLocal = !c.IsBot && c.SimId == localSimId;
                Color col = isLocal ? Palette.Gold : Palette.Paper;
                int place = c.Royale is { Placement: > 0 } k ? k.Placement : i + 1;
                float alive = c.Royale?.TimeAlive ?? 0f;
                t.Draw($"#{place}  {c.Name}", 48, by, HudLayout.Small, col);
                t.Draw(c.Kills.ToString(), 280, by, HudLayout.Small, col, TextAlign.Right);
                t.Draw((c.Royale?.DamageDealt ?? 0).ToString(), 340, by, HudLayout.Small, col, TextAlign.Right);
                t.Draw($"{(int)alive / 60}:{(int)alive % 60:00}", 430, by, HudLayout.Small, col, TextAlign.Right);
                by += 13;
            }
            DrawPurseAndReturnText(t, match);
            return;
        }
        t.Draw("RANK  FIGHTER", 48, 98, HudLayout.Tiny, tan);
        t.Draw("K / D / A", 320, 98, HudLayout.Tiny, tan, TextAlign.Right);
        t.Draw("STREAK", 376, 98, HudLayout.Tiny, tan, TextAlign.Right);
        t.Draw("K/D", 430, 98, HudLayout.Tiny, tan, TextAlign.Right);

        int ry = 110;
        for (int i = 0; i < Math.Min(6, rows.Count); i++)
        {
            var c = rows[i];
            bool isLocal = !c.IsBot && c.SimId == localSimId;
            Color col = isLocal ? Palette.Gold : Palette.Paper;
            t.Draw($"#{i + 1}  {c.Name}", 48, ry, HudLayout.Small, col);
            t.Draw($"{c.Kills} / {c.Deaths} / {c.Assists}", 320, ry, HudLayout.Small, col, TextAlign.Right);
            t.Draw(c.BestStreak.ToString(), 376, ry, HudLayout.Small, col, TextAlign.Right);
            t.Draw($"{c.KdRatio:0.00}", 430, ry, HudLayout.Small, col, TextAlign.Right);
            ry += 13;
        }

        DrawPurseAndReturnText(t, match);
    }

    private void DrawPurseAndReturnText(in UiText t, ArenaMatchState match)
    {
        var p = match.LocalPayout;
        t.Draw("SANDBOX PRIZE PURSE", 52, 203, HudLayout.Tiny, Palette.Gold);
        t.Draw($"Placement ${p.PlacementBonus}  +  Kills ${p.KillBonus}  +  Streaks ${p.StreakBonus}",
            52, 214, HudLayout.Small, Palette.Paper);
        t.Draw($"+${p.Total}", 430, 208, 10f, Palette.Gold, TextAlign.Right);

        int secs = Math.Max(0, (int)MathF.Ceiling(match.PhaseTimer));
        t.Draw($"Return to Lobby ({secs}s)", ReturnBtn.Center.X, ReturnBtn.Y + 4f, HudLayout.Small, Palette.Gold, TextAlign.Center);
    }
}
