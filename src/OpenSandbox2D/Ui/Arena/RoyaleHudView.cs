using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Arena;

/// <summary>
/// Battle Royale HUD, always on screen while a match runs:
/// top right a minimap (storm, next zone, gunfire) with the zone timer, fighters left and kills under it;
/// bottom left the shield and health bars under the kill feed;
/// bottom right the hotbar as rarity-coloured cards with the gun in hand's magazine and reserve above;
/// in the middle the pickup and chest prompts, heal progress and banners.
/// </summary>
public sealed class RoyaleHudView
{
    private const int MiniSize = 78;
    private const float MiniWorldSpan = 720f;   // world px across the minimap
    private static readonly Rectangle Mini = new(HudLayout.W - MiniSize - 6, 6, MiniSize, MiniSize);
    private const int CardW = 20, CardH = 20, CardGap = 2;
    private const int BarsX = 8, BarsW = 118;

    private readonly UiPainter _paint;
    private readonly IReadOnlyDictionary<string, Weapon> _weapons;
    private readonly ItemCatalog _items;
    private readonly UiText _measure;
    private readonly RoyaleMapView _map;

    private float _clock;

    /// <summary>A screen is open over the middle (the bag): prompts, banners and the pickup lines stay hidden.</summary>
    public bool SuppressCenter { get; set; }
    private string _bannerTitle = "", _bannerSub = "", _bannerColor = "paper";
    private float _bannerLeft;
    private string _flash = "";
    private float _flashLeft;
    private float _stormHit;
    private readonly List<(string Text, string Color, float Left)> _feed = new();

    // Prompt for this frame (cleared each update).
    private string _promptItem = "";
    private int _promptCount;
    private bool _promptSwap;
    private string _chestName = "";
    private float _chestProgress = -1f;

    public RoyaleHudView(UiPainter paint, IReadOnlyDictionary<string, Weapon> weapons, ItemCatalog items, SpriteFactory sprites, UiText measure)
    {
        _paint = paint;
        _weapons = weapons;
        _items = items;
        _measure = measure;
        _map = new RoyaleMapView(paint);
        _ = sprites;
    }

    public void Reset()
    {
        _bannerLeft = 0f;
        _flashLeft = 0f;
        _stormHit = 0f;
        _feed.Clear();
        ClearPrompt();
    }

    public void Tick(float dt)
    {
        _clock += dt;
        _bannerLeft = MathF.Max(0f, _bannerLeft - dt);
        _flashLeft = MathF.Max(0f, _flashLeft - dt);
        _stormHit = MathF.Max(0f, _stormHit - dt);
        for (int i = _feed.Count - 1; i >= 0; i--)
        {
            var f = _feed[i];
            f.Left -= dt;
            if (f.Left <= 0f) _feed.RemoveAt(i);
            else _feed[i] = f;
        }
    }

    public void ClearPrompt()
    {
        _promptItem = "";
        _chestProgress = -1f;
    }

    public void SetPickupPrompt(string itemId, int count, bool better, bool swap)
    {
        _promptItem = itemId;
        _promptCount = count;
        _promptSwap = swap;
        _ = better;
    }

    public void SetChestPrompt(string name, float progress)
    {
        _chestName = name;
        _chestProgress = Math.Clamp(progress, 0f, 1f);
    }

    public void Flash(string text)
    {
        _flash = text;
        _flashLeft = 1.4f;
    }

    public void Banner(string title, string sub, string colorName)
    {
        _bannerTitle = title;
        _bannerSub = sub;
        _bannerColor = colorName;
        _bannerLeft = 4f;
    }

    public void StormHit() => _stormHit = 0.45f;

    /// <summary>A pickup line on the left: "+30 Light Rounds", in the item's rarity colour for guns.</summary>
    public void Feed(string itemId, int count)
    {
        string color = "paper";
        if (RoyaleCatalog.TryParseWeapon(itemId, out _, out var r) && itemId.Contains(RoyaleCatalog.WeaponSeparator))
            color = RoyaleRarities.ColorName(r);
        string text = count > 1 ? $"+{count} {ItemName(itemId)}" : $"+ {ItemName(itemId)}";
        _feed.Add((text, color, 3.2f));
        if (_feed.Count > 5) _feed.RemoveAt(0);
    }

    public bool HandleDeployInput(in UiInput ui, ArenaMatchState match, World.TileMap map, out float wx, out float wy) =>
        _map.HandleDeployInput(ui, map, out wx, out wy);

    // ------------------------------------------------------------------ names

    private string ItemName(string itemId)
    {
        if (RoyaleCatalog.TryParseWeapon(itemId, out var gun, out var r) && itemId.Contains(RoyaleCatalog.WeaponSeparator))
        {
            string n = _weapons.TryGetValue(gun, out var w) ? w.Name : gun;
            return $"{RoyaleRarities.Name(r)} {n}";
        }
        return _items.GetOrFallback(itemId).NameEn;
    }

    private static Color RarityColor(string itemId, bool dark)
    {
        if (RoyaleCatalog.TryParseWeapon(itemId, out _, out var r) && itemId.Contains(RoyaleCatalog.WeaponSeparator))
            return Palette.Named(dark ? RoyaleRarities.DarkColorName(r) : RoyaleRarities.ColorName(r));
        return Palette.Named(dark ? "slate" : "silver");
    }

    // ------------------------------------------------------------------ pixels

    public void DrawPixels(SpriteBatch sb, ArenaMatchState match, WorldScene world, int localSimId, bool mapOpen)
    {
        if (match.Royale is not { } royale || match.Phase == ArenaMatchPhase.PostMatch)
            return;
        var map = world.Map;

        if (match.Phase == ArenaMatchPhase.Warmup)
        {
            _map.DrawPixels(sb, match, map, localSimId, deploy: true, _clock);
            return;
        }

        if (mapOpen)
        {
            _map.DrawPixels(sb, match, map, localSimId, deploy: false, _clock);
            return;
        }

        using var seeThrough = ArenaHudStyle.Translucent(_paint);
        var me = match.FindPlayer(localSimId);

        // Storm edge on screen: a violet vignette while outside the safe zone, flaring on each tick.
        if (me is { Alive: true } && royale.Storm.IsOutside(me.X, me.Y))
        {
            float a = 0.18f + 0.06f * MathF.Sin(_clock * 4f) + _stormHit * 0.5f;
            var v = Palette.Named("violet");
            for (int i = 0; i < 14; i++)
            {
                float k = a * (1f - i / 14f);
                _paint.Rect(sb, 0, i, HudLayout.W, 1, v * k);
                _paint.Rect(sb, 0, HudLayout.H - 1 - i, HudLayout.W, 1, v * k);
                _paint.Rect(sb, i, 0, 1, HudLayout.H, v * k);
                _paint.Rect(sb, HudLayout.W - 1 - i, 0, 1, HudLayout.H, v * k);
            }
        }

        DrawMinimapPixels(sb, match, royale, map, me);
        DrawKillFeedPixels(sb, match);

        if (me is { Alive: true, Royale: { } kit })
        {
            DrawBarsPixels(sb, me);
            DrawCardsPixels(sb, royale, kit, world.ArenaCombat.Gun);
            if (!SuppressCenter)
                DrawPromptPixels(sb);
            if (kit.IsUsing)
            {
                var r = new Rectangle(HudLayout.W / 2 - 50, HudLayout.H / 2 + 22, 100, 5);
                _paint.Rect(sb, r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2, Palette.Black * 0.7f);
                float p = Math.Clamp(kit.UseProgress / Math.Max(0.01f, kit.UseSeconds), 0f, 1f);
                bool shield = royale.Catalog.Consumable(kit.UsingItemId) is { Shield: > 0 };
                _paint.Rect(sb, r.X, r.Y, (int)(r.Width * p), r.Height, Palette.Named(shield ? "neonblue" : "signalgreen"));
            }
        }

        if (_bannerLeft > 0f && !SuppressCenter)
        {
            float a = Math.Clamp(_bannerLeft / 0.4f, 0f, 1f) * Math.Clamp((4f - _bannerLeft) / 0.2f, 0f, 1f);
            var r = new Rectangle(HudLayout.W / 2 - 110, 24, 220, 26);
            _paint.Rect(sb, r, Palette.Named("night") * (0.78f * a));
            _paint.Rect(sb, r.X, r.Y, r.Width, 1, Palette.Named(_bannerColor) * a);
            _paint.Rect(sb, r.X, r.Bottom - 1, r.Width, 1, Palette.Named(_bannerColor) * (0.5f * a));
        }
    }

    private void DrawMinimapPixels(SpriteBatch sb, ArenaMatchState match, RoyaleMatch royale, World.TileMap map, ArenaCombatant? me)
    {
        _paint.Rect(sb, Mini.X - 2, Mini.Y - 2, Mini.Width + 4, Mini.Height + 4, Palette.Black * 0.6f);
        var tex = _map.TextureFor(sb.GraphicsDevice, map);
        float fx = me?.X ?? map.PixelWidth / 2f, fy = me?.Y ?? map.PixelHeight / 2f;
        float left = fx - MiniWorldSpan / 2f, top = fy - MiniWorldSpan / 2f;
        float ts = map.TileSize;
        var src = new Rectangle((int)MathF.Floor(left / ts), (int)MathF.Floor(top / ts),
            (int)MathF.Ceiling(MiniWorldSpan / ts), (int)MathF.Ceiling(MiniWorldSpan / ts));
        // Off the map edge: the texture shows nothing there, so dark ground fills it first.
        _paint.Rect(sb, Mini, Palette.Named("abyss"));
        var clipped = Rectangle.Intersect(src, tex.Bounds);
        if (clipped.Width > 0 && clipped.Height > 0)
        {
            float k = Mini.Width / (float)src.Width;
            var dest = new Rectangle(
                Mini.X + (int)MathF.Round((clipped.X - src.X) * k), Mini.Y + (int)MathF.Round((clipped.Y - src.Y) * k),
                (int)MathF.Round(clipped.Width * k), (int)MathF.Round(clipped.Height * k));
            sb.Draw(tex, Rectangle.Intersect(dest, Mini), clipped, Color.White * _paint.Alpha);
        }
        // Use the tile-aligned window so the storm lines up with the texture.
        float wl = src.X * ts, wt = src.Y * ts, ww = src.Width * ts, wh = src.Height * ts;
        _map.DrawStorm(sb, royale.Storm, map, Mini, deploy: false, wl, wt, ww, wh);

        Point ToMini(float x, float y) => new(
            Mini.X + (int)MathF.Round((x - wl) / ww * Mini.Width), Mini.Y + (int)MathF.Round((y - wt) / wh * Mini.Height));

        foreach (var ping in match.Radar.Pings)
        {
            if (me is not null && string.Equals(ping.ShooterKey, me.Key, StringComparison.OrdinalIgnoreCase))
                continue;
            var p = ToMini(ping.X, ping.Y);
            float fade = Math.Clamp(1f - ping.Age / Math.Max(0.01f, ping.Duration), 0.2f, 1f);
            if (!Mini.Contains(p))
            {
                // Off the minimap: a tick on the rim pointing at the shot.
                p = new Point(Math.Clamp(p.X, Mini.X + 1, Mini.Right - 2), Math.Clamp(p.Y, Mini.Y + 1, Mini.Bottom - 2));
                _paint.Rect(sb, p.X - 1, p.Y - 1, 2, 2, Palette.Named("coral") * fade);
                continue;
            }
            _paint.Rect(sb, p.X - 2, p.Y - 2, 5, 5, Palette.Named("signalred") * (0.3f * fade));
            _paint.Rect(sb, p.X - 1, p.Y - 1, 3, 3, Palette.Named("coral") * fade);
        }

        var c = new Point(Mini.Center.X, Mini.Center.Y);
        _paint.Rect(sb, c.X - 2, c.Y - 2, 5, 5, Palette.Black);
        _paint.Rect(sb, c.X - 1, c.Y - 1, 3, 3, Palette.Gold);
        _paint.Outline(sb, Mini, Palette.Named("paper") * 0.7f);

        // Info row under the minimap.
        var row = new Rectangle(Mini.X - 2, Mini.Bottom + 3, Mini.Width + 4, 11);
        _paint.Rect(sb, row, Palette.Black * 0.55f);
        _paint.Rect(sb, row.X + 3, row.Y + 3, 5, 5, Palette.Named(royale.Storm.Shrinking ? "violet" : "lavender"));
    }

    private void DrawKillFeedPixels(SpriteBatch sb, ArenaMatchState match)
    {
        int y = HudLayout.H - 44 - match.KillFeed.Count * 11;
        foreach (var e in match.KillFeed)
        {
            float a = Math.Clamp(e.Remaining, 0f, 1f);
            _paint.Rect(sb, BarsX, y, 150, 10, Palette.Black * (0.45f * a));
            y += 11;
        }
    }

    private void DrawBarsPixels(SpriteBatch sb, ArenaCombatant me)
    {
        int y = HudLayout.H - 30;
        // Shield (top, thin) and health (below, thicker); each is a dark trough with the fill over it.
        var shield = new Rectangle(BarsX + 14, y, BarsW, 6);
        var health = new Rectangle(BarsX + 14, y + 9, BarsW, 9);
        _paint.Rect(sb, BarsX - 2, y - 3, BarsW + 34, 25, Palette.Black * 0.35f);
        _paint.Rect(sb, shield, Palette.Named("night") * 0.85f);
        _paint.Rect(sb, health, Palette.Named("night") * 0.85f);
        float sp = Math.Clamp(me.ArmorHp / (float)RoyaleConsumables.MaxShield, 0f, 1f);
        float hp = Math.Clamp(me.Health / (float)Math.Max(1, me.MaxHealth), 0f, 1f);
        _paint.Rect(sb, shield.X, shield.Y, (int)(shield.Width * sp), shield.Height, Palette.Named("neonblue"));
        _paint.Rect(sb, shield.X, shield.Y, (int)(shield.Width * sp), 1, Palette.Named("neoncyan"));
        var hcol = hp > 0.5f ? Palette.Named("signalgreen") : hp > 0.25f ? Palette.Named("signalyellow") : Palette.Named("signalred");
        _paint.Rect(sb, health.X, health.Y, (int)(health.Width * hp), health.Height, hcol);
        _paint.Rect(sb, health.X, health.Y, (int)(health.Width * hp), 2, Palette.White * 0.35f);
        // Quarter marks, so 25-point plates and bandage caps read at a glance.
        for (int q = 1; q < 4; q++)
        {
            _paint.Rect(sb, shield.X + shield.Width * q / 4, shield.Y, 1, shield.Height, Palette.Black * 0.5f);
            _paint.Rect(sb, health.X + health.Width * q / 4, health.Y, 1, health.Height, Palette.Black * 0.35f);
        }
        // Icons: a small shield and a cross.
        var sc = Palette.Named("neonblue");
        _paint.Rect(sb, BarsX + 2, y, 7, 4, sc);
        _paint.Rect(sb, BarsX + 3, y + 4, 5, 1, sc);
        _paint.Rect(sb, BarsX + 4, y + 5, 3, 1, sc);
        var hc = Palette.Named("signalgreen");
        _paint.Rect(sb, BarsX + 4, y + 9, 3, 9, hc);
        _paint.Rect(sb, BarsX + 1, y + 12, 9, 3, hc);
    }

    private static Rectangle CardRect(int i, bool selected)
    {
        int total = Inventory.HotbarSize * (CardW + CardGap) - CardGap;
        int x0 = HudLayout.W - 8 - total;
        return new Rectangle(x0 + i * (CardW + CardGap), HudLayout.H - CardH - 6 - (selected ? 4 : 0), CardW, CardH);
    }

    private void DrawCardsPixels(SpriteBatch sb, RoyaleMatch royale, RoyaleKit kit, GunState? gun)
    {
        var inv = kit.Inventory;
        for (int i = 0; i < Inventory.HotbarSize; i++)
        {
            bool sel = inv.SelectedHotbar == i;
            var r = CardRect(i, sel);
            var stack = inv[i];
            if (stack is { } s)
            {
                bool weapon = royale.Catalog.IsWeaponItem(s.Id);
                var dark = weapon ? RarityColor(s.Id, dark: true) : Palette.Named("slate");
                var light = weapon ? RarityColor(s.Id, dark: false) : Palette.Named("silver");
                _paint.Rect(sb, r, dark * 0.92f);
                // Rarity glow from the bottom up.
                for (int k = 0; k < 6; k++)
                    _paint.Rect(sb, r.X, r.Bottom - 1 - k, r.Width, 1, light * (0.30f * (1f - k / 6f)));
                _paint.Rect(sb, r.X, r.Bottom - 2, r.Width, 2, light);
                string icon = weapon && RoyaleCatalog.TryParseWeapon(s.Id, out var gid, out _)
                    ? _items.GetOrFallback(gid).Icon
                    : _items.GetOrFallback(s.Id).Icon;
                _paint.Icon(sb, icon, new Rectangle(r.X, r.Y - 1, r.Width, r.Height));
                if (kit.IsUsing && string.Equals(kit.UsingItemId, s.Id, StringComparison.OrdinalIgnoreCase))
                {
                    float p = Math.Clamp(kit.UseProgress / Math.Max(0.01f, kit.UseSeconds), 0f, 1f);
                    _paint.Rect(sb, r.X, r.Y, r.Width, (int)(r.Height * (1f - p)), Palette.Black * 0.45f);
                }
            }
            else
            {
                _paint.Rect(sb, r, Palette.Black * 0.38f);
            }
            _paint.Outline(sb, r, sel ? Palette.White : Palette.Black * 0.6f);
            if (sel)
                _paint.Outline(sb, new Rectangle(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Palette.White * 0.5f);
        }

        // Ammo panel above the cards for the gun in hand.
        if (gun is not null && !gun.Weapon.IsMelee)
        {
            var panel = AmmoPanel;
            _paint.Rect(sb, panel, Palette.Named("night") * 0.8f);
            _paint.Rect(sb, panel.X, panel.Y, 2, panel.Height, RarityColor(kit.Inventory.SelectedStack?.Id ?? "", dark: false));
            if (gun.IsReloading)
                _paint.Rect(sb, panel.X, panel.Bottom - 2, (int)(panel.Width * gun.ReloadProgress), 2, Palette.Gold);
        }
    }

    private static Rectangle AmmoPanel => new(HudLayout.W - 92, HudLayout.H - CardH - 30, 84, 16);

    private void DrawPromptPixels(SpriteBatch sb)
    {
        if (_promptItem.Length > 0)
        {
            var r = PromptRect;
            _paint.Rect(sb, r, Palette.Named("night") * 0.85f);
            _paint.Rect(sb, r.X, r.Y, 3, r.Height, RarityColor(_promptItem, dark: false));
            _paint.Rect(sb, r.X + 3, r.Y, r.Width - 3, 1, RarityColor(_promptItem, dark: false) * 0.6f);
            _paint.KeyCap(sb, new Rectangle(r.X + 6, r.Bottom - 11, 9, 9));
        }
        else if (_chestProgress >= 0f)
        {
            var r = PromptRect;
            _paint.Rect(sb, r, Palette.Named("night") * 0.85f);
            _paint.Rect(sb, r.X, r.Y, 3, r.Height, Palette.Gold);
            _paint.KeyCap(sb, new Rectangle(r.X + 6, r.Bottom - 11, 9, 9));
            var bar = new Rectangle(r.X + 6, r.Bottom + 2, r.Width - 12, 3);
            _paint.Rect(sb, bar, Palette.Black * 0.7f);
            _paint.Rect(sb, bar.X, bar.Y, (int)(bar.Width * _chestProgress), bar.Height, Palette.Gold);
        }
    }

    // ------------------------------------------------------------------ ammo pouch (shown beside the open bag)

    /// <summary>In the bag screen's free right column, under its Sort button.</summary>
    private static Rectangle PouchBox(RoyaleMatch royale) =>
        new(354, 80, 78, 14 + royale.Catalog.Ammo.Count * 15);

    /// <summary>Drawn after the bag screen, over its right column.</summary>
    public void DrawAmmoPouchPixels(SpriteBatch sb, RoyaleMatch royale, RoyaleKit kit)
    {
        var box = PouchBox(royale);
        _paint.Rect(sb, box, Palette.Named("night"));
        _paint.Outline(sb, box, Palette.Named("coal"));
        _paint.Rect(sb, box.X + 1, box.Y + 1, box.Width - 2, 1, Palette.Gold * 0.7f);
        int y = box.Y + 13;
        foreach (var a in royale.Catalog.Ammo)
        {
            int n = kit.Ammo.Get(a.ItemId);
            _paint.Icon(sb, _items.GetOrFallback(a.ItemId).Icon, new Rectangle(box.X + 2, y - 2, 16, 16), n > 0 ? 1f : 0.35f);
            var bar = new Rectangle(box.X + 20, y + 10, box.Width - 24, 2);
            _paint.Rect(sb, bar, Palette.Named("night"));
            _paint.Rect(sb, bar.X, bar.Y, (int)(bar.Width * Math.Clamp(n / (float)Math.Max(1, a.Stack), 0f, 1f)), bar.Height, Palette.Gold);
            y += 15;
        }
    }

    private void DrawAmmoPouchText(in UiText t, RoyaleMatch royale, RoyaleKit kit)
    {
        var box = PouchBox(royale);
        t.Draw("AMMO", box.X + 4, box.Y + 3, HudLayout.Tiny, Palette.Gold);
        t.Draw("no slots used", box.Right - 4, box.Y + 3, 4.5f, Palette.Named("fog"), TextAlign.Right);
        float y = box.Y + 13;
        foreach (var a in royale.Catalog.Ammo)
        {
            int n = kit.Ammo.Get(a.ItemId);
            var col = n > 0 ? Palette.Paper : Palette.Named("fog");
            t.Draw(a.NameEn, box.X + 20, y + 1f, 4.5f, col);
            t.Draw($"{n}/{a.Stack}", box.Right - 4, y + 1f, 4.5f, col, TextAlign.Right);
            y += 15;
        }
    }

    private static Rectangle PromptRect => new(HudLayout.W / 2 + 16, HudLayout.H / 2 + 6, 112, 24);

    // ------------------------------------------------------------------ text

    public void DrawText(in UiText t, ArenaMatchState match, WorldScene world, int localSimId, bool mapOpen)
    {
        if (match.Royale is not { } royale || match.Phase == ArenaMatchPhase.PostMatch)
            return;
        if (match.Phase == ArenaMatchPhase.Warmup)
        {
            _map.DrawText(t, match, world.Map, localSimId, deploy: true);
            return;
        }
        if (mapOpen)
        {
            _map.DrawText(t, match, world.Map, localSimId, deploy: false);
            return;
        }
        var me = match.FindPlayer(localSimId);
        if (SuppressCenter)
        {
            // The bag covers the screen; its own text and the ammo pouch are all that read.
            if (me?.Royale is { } bagKit)
                DrawAmmoPouchText(t, royale, bagKit);
            return;
        }

        // Info row: zone timer · fighters left · kills.
        var row = new Rectangle(Mini.X - 2, Mini.Bottom + 3, Mini.Width + 4, 11);
        var s = royale.Storm;
        int secs = Math.Max(0, (int)MathF.Ceiling(s.Timer));
        string timer = s.Closed ? "--" : $"{secs / 60}:{secs % 60:00}";
        t.Draw(timer, row.X + 11, row.Y + 2.5f, HudLayout.Tiny, s.Shrinking ? Palette.Named("lavender") : Palette.Paper);
        t.Draw($"{match.RoyaleAliveCount} LEFT", row.X + 52, row.Y + 2.5f, HudLayout.Tiny, Palette.Paper, TextAlign.Center);
        t.Draw($"{me?.Kills ?? 0} K", row.Right - 3, row.Y + 2.5f, HudLayout.Tiny, Palette.Gold, TextAlign.Right);
        string? place = me is not null ? royale.PoiNameAt(me.X, me.Y) : null;
        if (place is not null)
            t.Draw(place.ToUpperInvariant(), row.Right - 1, row.Bottom + 2, HudLayout.Tiny, Palette.Named("fog"), TextAlign.Right);

        DrawKillFeedText(t, match);

        if (me is { Alive: true, Royale: { } kit })
        {
            int y = HudLayout.H - 30;
            t.Draw(me.ArmorHp.ToString(), BarsX + 14 + BarsW + 4, y - 0.5f, HudLayout.Tiny, Palette.Named("neoncyan"));
            t.Draw(me.Health.ToString(), BarsX + 14 + BarsW + 4, y + 9.5f, HudLayout.Small, Palette.Paper);

            DrawCardsText(t, royale, kit, world.ArenaCombat.Gun);
            DrawPromptText(t);

            if (kit.IsUsing)
            {
                float left = MathF.Max(0f, kit.UseSeconds - kit.UseProgress);
                t.Draw($"{ItemName(kit.UsingItemId)}  {left:0.0}s", HudLayout.W / 2, HudLayout.H / 2 + 30, HudLayout.Tiny, Palette.Paper, TextAlign.Center);
            }
        }

        if (SuppressCenter)
            return;

        // Pickup lines, left of centre.
        float fy = HudLayout.H / 2f - 10f;
        foreach (var f in _feed)
        {
            float a = Math.Clamp(f.Left / 0.6f, 0f, 1f);
            t.Draw(f.Text, 10, fy, HudLayout.Tiny, Palette.Named(f.Color) * a);
            fy += 9f;
        }

        if (_flashLeft > 0f)
            t.Draw(_flash, HudLayout.W / 2, HudLayout.H / 2 + 40, HudLayout.Small, Palette.Named("coral") * Math.Clamp(_flashLeft / 0.3f, 0f, 1f), TextAlign.Center);

        if (_bannerLeft > 0f)
        {
            float a = Math.Clamp(_bannerLeft / 0.4f, 0f, 1f) * Math.Clamp((4f - _bannerLeft) / 0.2f, 0f, 1f);
            t.Draw(_bannerTitle, HudLayout.W / 2, 27, HudLayout.Body, Palette.Named(_bannerColor) * a, TextAlign.Center);
            t.Draw(_bannerSub, HudLayout.W / 2, 38, HudLayout.Tiny, Palette.Paper * a, TextAlign.Center);
        }

        if (me is { Alive: true } && s.IsOutside(me.X, me.Y))
            t.Draw("OUTSIDE THE SAFE ZONE", HudLayout.W / 2, 8, HudLayout.Small, Palette.Named("lavender"), TextAlign.Center);
    }

    private void DrawKillFeedText(in UiText t, ArenaMatchState match)
    {
        float y = HudLayout.H - 44 - match.KillFeed.Count * 11 + 2;
        foreach (var e in match.KillFeed)
        {
            float a = Math.Clamp(e.Remaining, 0f, 1f);
            string line = string.IsNullOrEmpty(e.KillerName) || e.KillerName == e.VictimName
                ? $"{e.VictimName} was taken by the {e.WeaponName.ToLowerInvariant()}"
                : $"{e.KillerName} [{e.WeaponName}] {e.VictimName}";
            if (line.Length > 36) line = line[..36];
            t.Draw(line, BarsX + 3, y, HudLayout.Tiny, (e.Headshot ? Palette.Gold : Palette.Paper) * a);
            y += 11;
        }
    }

    private void DrawCardsText(in UiText t, RoyaleMatch royale, RoyaleKit kit, GunState? gun)
    {
        var inv = kit.Inventory;
        for (int i = 0; i < Inventory.HotbarSize; i++)
        {
            bool sel = inv.SelectedHotbar == i;
            var r = CardRect(i, sel);
            t.Draw((i + 1).ToString(), r.X + 2, r.Y + 0.5f, 4f, Palette.Paper * 0.7f);
            if (inv[i] is { } s && !royale.Catalog.IsWeaponItem(s.Id) && s.Count > 1)
                t.Draw(s.Count.ToString(), r.Right - 1, r.Bottom - 8, 4.5f, Palette.Paper, TextAlign.Right);
        }

        // Name of what's in hand over the cards.
        if (inv.SelectedStack is { } held)
        {
            var sr = CardRect(inv.SelectedHotbar, true);
            var col = royale.Catalog.IsWeaponItem(held.Id) ? RarityColor(held.Id, dark: false) : Palette.Paper;
            float nameY = gun is not null && !gun.Weapon.IsMelee ? AmmoPanel.Y - 9 : sr.Y - 9;
            t.Draw(ItemName(held.Id), HudLayout.W - 8, nameY, HudLayout.Tiny, col, TextAlign.Right);
        }

        if (gun is not null && !gun.Weapon.IsMelee)
        {
            var p = AmmoPanel;
            int reserve = RoyaleInventory.Reserve(kit, royale.Catalog, gun.Weapon.Id);
            var magCol = gun.Ammo == 0 ? Palette.Named("coral") : Palette.Paper;
            string mag = gun.IsReloading ? "--" : gun.Ammo.ToString();
            t.Draw(mag, p.X + 40, p.Y + 2, HudLayout.Body, magCol, TextAlign.Right);
            t.Draw($"/ {reserve}", p.X + 44, p.Y + 4, HudLayout.Small, reserve == 0 ? Palette.Named("coral") : Palette.Named("fog"));
            if (gun.Ammo == 0 && reserve == 0)
                t.Draw("NO AMMO", p.X + 2, p.Y - 8, HudLayout.Tiny, Palette.Named("coral"));
            else if (gun.IsReloading)
                t.Draw("RELOADING", p.X + 2, p.Y - 8, HudLayout.Tiny, Palette.Gold);
        }
    }

    private void DrawPromptText(in UiText t)
    {
        var r = PromptRect;
        if (_promptItem.Length > 0)
        {
            string name = ItemName(_promptItem);
            if (_promptCount > 1) name += $" x{_promptCount}";
            t.Draw(name, r.X + 6, r.Y + 2.5f, HudLayout.Tiny, RarityColor(_promptItem, dark: false));
            t.Draw(OpenSandbox2D.Core.Pad.PromptGlyphs.Show("E"), r.X + 10.5f, r.Bottom - 10.5f, 4.5f, Palette.Named("coal"), TextAlign.Center, shadow: false);
            t.Draw(_promptSwap ? "Swap" : "Pick up", r.X + 18, r.Bottom - 10, HudLayout.Tiny, Palette.Paper);
        }
        else if (_chestProgress >= 0f)
        {
            t.Draw(_chestName, r.X + 6, r.Y + 2.5f, HudLayout.Tiny, Palette.Gold);
            t.Draw(OpenSandbox2D.Core.Pad.PromptGlyphs.Show("E"), r.X + 10.5f, r.Bottom - 10.5f, 4.5f, Palette.Named("coal"), TextAlign.Center, shadow: false);
            t.Draw("Hold to open", r.X + 18, r.Bottom - 10, HudLayout.Tiny, Palette.Paper);
        }
    }
}
