using FreeTown.Casino;
using FreeTown.Economy;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui;

/// <summary>Screen-space player HUD: hotbar, bag panel, mode chrome.</summary>
public sealed class GameHud
{
    private static readonly string[] WeaponSlots = { "pistol", "shotgun", "rifle" };

    private readonly GameFont _font;
    private readonly Texture2D _pixel;
    private readonly ItemCatalog _items;
    private int _bagScroll;

    public bool IsBagOpen { get; private set; }

    public GameHud(GameFont font, Texture2D pixel, ItemCatalog items)
    {
        _font = font;
        _pixel = pixel;
        _items = items;
    }

    public void ToggleBag()
    {
        IsBagOpen = !IsBagOpen;
        if (!IsBagOpen)
            _bagScroll = 0;
    }

    public void CloseBag()
    {
        IsBagOpen = false;
        _bagScroll = 0;
    }

    public void ScrollBag(int delta, int entryCount)
    {
        if (!IsBagOpen || entryCount <= 0)
            return;
        var maxScroll = Math.Max(0, entryCount - 8);
        _bagScroll = Math.Clamp(_bagScroll + delta, 0, maxScroll);
    }

    public void Draw(SpriteBatch spriteBatch, HudState state, Rectangle screenBounds)
    {
        if (!state.Visible)
            return;

        var scale = Math.Max(1, screenBounds.Height / Game1.VirtualHeight);
        var pad = 8 * scale;
        var titleSize = 16f * Math.Max(1f, scale * 0.55f);
        var bodySize = 14f * Math.Max(1f, scale * 0.55f);
        var smallSize = 12f * Math.Max(1f, scale * 0.55f);

        DrawPrompt(spriteBatch, state, screenBounds, pad, titleSize);
        DrawHotbar(spriteBatch, state, screenBounds, pad, scale, titleSize, smallSize);

        if (state.Mode != HudMode.None)
            DrawModePanel(spriteBatch, state, screenBounds, pad, scale, titleSize, bodySize, smallSize);

        if (IsBagOpen)
            DrawBag(spriteBatch, state, screenBounds, pad, scale, titleSize, bodySize, smallSize);
    }

    private void DrawPrompt(
        SpriteBatch spriteBatch,
        HudState state,
        Rectangle screenBounds,
        int pad,
        float titleSize)
    {
        if (state.Mode != HudMode.None || IsBagOpen)
            return;

        string? label = state.Prompt switch
        {
            HudPrompt.Talk => "ГОВОРИТЬ / TALK",
            HudPrompt.Enter => "ВОЙТИ / ENTER",
            HudPrompt.Train => "ПОЕЗД / TRAIN",
            _ => null
        };
        if (label is null)
            return;

        var size = _font.Measure(label, titleSize);
        var x = screenBounds.X + (screenBounds.Width - size.X) / 2f;
        var y = screenBounds.Y + pad;
        _font.Draw(
            spriteBatch,
            label,
            new Vector2(x, y),
            state.Prompt == HudPrompt.Talk ? Palette.Pink : Palette.Gold,
            titleSize);
    }

    private void DrawHotbar(
        SpriteBatch spriteBatch,
        HudState state,
        Rectangle screenBounds,
        int pad,
        int scale,
        float titleSize,
        float smallSize)
    {
        var barH = Math.Clamp(36 * scale, 48, 72);
        var bar = new Rectangle(
            screenBounds.X + pad,
            screenBounds.Bottom - barH - pad,
            screenBounds.Width - pad * 2,
            barH);
        UiPanel.Draw(spriteBatch, _pixel, bar, inkAlpha: 0.88f, border: Math.Max(1, scale));

        var inner = pad / 2 + scale;
        var y = bar.Y + (bar.Height - titleSize) / 2f;

        // HP pips
        var hpLabel = $"HP {state.HpCurrent}/{state.HpMax}";
        _font.Draw(spriteBatch, hpLabel, new Vector2(bar.X + inner, y), Palette.Pink, titleSize);
        var pipX = bar.X + inner + _font.Measure(hpLabel, titleSize).X + 8 * scale;
        var pipSize = Math.Max(6, 5 * scale);
        for (var i = 0; i < state.HpMax; i++)
        {
            var filled = i < state.HpCurrent;
            spriteBatch.Draw(
                _pixel,
                new Rectangle((int)pipX + i * (pipSize + 2 * scale), (int)(y + titleSize * 0.15f), pipSize, pipSize),
                filled ? Palette.Danger : Palette.Fog);
        }

        // Weapon slots centered
        var slotW = 72 * scale;
        var slotsTotal = WeaponSlots.Length * slotW;
        var slotX = bar.X + (bar.Width - slotsTotal) / 2;
        for (var i = 0; i < WeaponSlots.Length; i++)
        {
            var id = WeaponSlots[i];
            var selected = string.Equals(id, state.EquippedWeaponId, StringComparison.OrdinalIgnoreCase);
            var slotRect = new Rectangle(slotX + i * slotW, bar.Y + scale * 2, slotW - 4 * scale, bar.Height - scale * 4);
            if (selected)
                spriteBatch.Draw(_pixel, slotRect, Palette.Gold * 0.25f);
            var label = $"{i + 1} {id.ToUpperInvariant()}";
            var color = selected ? Palette.Gold : Palette.Paper;
            var lw = _font.Measure(label, smallSize).X;
            _font.Draw(
                spriteBatch,
                label,
                new Vector2(slotRect.X + (slotRect.Width - lw) / 2f, y + 2),
                color,
                smallSize);
        }

        // Wallet + hints
        var money = $"$ {state.Wallet}";
        var moneySize = _font.Measure(money, titleSize);
        _font.Draw(
            spriteBatch,
            money,
            new Vector2(bar.Right - inner - moneySize.X, y),
            Palette.Gold,
            titleSize);

        var hint = IsBagOpen ? "I/Esc закрыть · close" : "I сумка · bag";
        if (!IsBagOpen && state.ModeHint is not null)
            hint = $"{state.ModeHint}   {hint}";
        var hintSize = _font.Measure(hint, smallSize);
        _font.Draw(
            spriteBatch,
            hint,
            new Vector2(bar.Right - inner - hintSize.X, bar.Y + scale),
            Palette.Fog,
            smallSize);
    }

    private void DrawModePanel(
        SpriteBatch spriteBatch,
        HudState state,
        Rectangle screenBounds,
        int pad,
        int scale,
        float titleSize,
        float bodySize,
        float smallSize)
    {
        var width = Math.Min(screenBounds.Width - pad * 2, 420 * scale);
        var height = state.Mode switch
        {
            HudMode.Shop => Math.Clamp(140 * scale, 180, screenBounds.Height / 2),
            HudMode.Ticket => Math.Clamp(140 * scale, 180, screenBounds.Height / 2),
            HudMode.Blackjack => Math.Clamp(110 * scale, 150, screenBounds.Height / 3),
            _ => Math.Clamp(90 * scale, 120, screenBounds.Height / 4)
        };
        var panel = new Rectangle(
            screenBounds.X + (screenBounds.Width - width) / 2,
            screenBounds.Y + pad * 2,
            width,
            height);
        UiPanel.Draw(spriteBatch, _pixel, panel, border: Math.Max(1, scale));

        float x = panel.X + pad;
        float y = panel.Y + pad;

        switch (state.Mode)
        {
            case HudMode.Decorate:
                _font.Draw(spriteBatch, "Обставить / Decorate", new Vector2(x, y), Palette.Gold, titleSize);
                y += titleSize + 6;
                var decorName = $"{state.DecorItemRu} / {state.DecorItemEn}  ×{state.DecorOwned}";
                _font.Draw(spriteBatch, decorName, new Vector2(x, y), Palette.Paper, bodySize);
                y += bodySize + 8;
                _font.Draw(
                    spriteBatch,
                    "F выход · 1-9 выбор · Space поставить · R поворот · X убрать",
                    new Vector2(x, y),
                    Palette.Fog,
                    smallSize);
                break;

            case HudMode.Shop:
                _font.Draw(
                    spriteBatch,
                    $"{state.ShopTitleRu} / {state.ShopTitleEn}   $ {state.Wallet}",
                    new Vector2(x, y),
                    Palette.Gold,
                    titleSize);
                y += titleSize + 8;
                foreach (var line in state.ShopLines)
                {
                    var text = $"{line.Index}  {line.NameRu} / {line.NameEn}  ${line.Price}  ×{line.Owned}";
                    _font.Draw(
                        spriteBatch,
                        text,
                        new Vector2(x, y),
                        line.Selected ? Palette.Pink : Palette.Paper,
                        bodySize);
                    y += bodySize + 4;
                }

                y = panel.Bottom - pad - smallSize;
                _font.Draw(
                    spriteBatch,
                    "F выход · 1-9 выбор · Space купить / buy",
                    new Vector2(x, y),
                    Palette.Fog,
                    smallSize);
                break;

            case HudMode.Blackjack:
                _font.Draw(spriteBatch, $"Блэкджек / Blackjack   $ {state.Wallet}", new Vector2(x, y), Palette.Gold, titleSize);
                y += titleSize + 8;
                _font.Draw(spriteBatch, state.BlackjackDealerLine ?? "", new Vector2(x, y), Palette.Paper, bodySize);
                y += bodySize + 4;
                _font.Draw(spriteBatch, state.BlackjackPlayerLine ?? "", new Vector2(x, y), Palette.Pink, bodySize);
                y += bodySize + 8;
                _font.Draw(spriteBatch, state.BlackjackStatus ?? "", new Vector2(x, y), Palette.Fog, smallSize);
                break;

            case HudMode.Roulette:
                _font.Draw(spriteBatch, $"Рулетка / Roulette   $ {state.Wallet}", new Vector2(x, y), Palette.Gold, titleSize);
                y += titleSize + 8;
                _font.Draw(spriteBatch, state.RouletteResultLine ?? "", new Vector2(x, y), Palette.Paper, bodySize);
                y += bodySize + 8;
                _font.Draw(spriteBatch, state.RouletteStatus ?? "", new Vector2(x, y), Palette.Fog, smallSize);
                break;

            case HudMode.Slots:
                _font.Draw(spriteBatch, $"Слоты / Slots   $ {state.Wallet}", new Vector2(x, y), Palette.Gold, titleSize);
                y += titleSize + 8;
                _font.Draw(spriteBatch, state.SlotsReelsLine ?? "", new Vector2(x, y), Palette.Pink, bodySize);
                y += bodySize + 8;
                _font.Draw(spriteBatch, state.SlotsStatus ?? "", new Vector2(x, y), Palette.Fog, smallSize);
                break;

            case HudMode.Ticket:
                _font.Draw(
                    spriteBatch,
                    $"Билет / Ticket  {state.TicketFromRu} / {state.TicketFromEn}   $ {state.Wallet}",
                    new Vector2(x, y),
                    Palette.Gold,
                    titleSize);
                y += titleSize + 8;
                _font.Draw(spriteBatch, $"Цена / Price  ${state.TicketPrice}", new Vector2(x, y), Palette.Paper, bodySize);
                y += bodySize + 6;
                foreach (var line in state.TicketLines)
                {
                    var text = $"{line.Index}  {line.NameRu} / {line.NameEn}";
                    _font.Draw(
                        spriteBatch,
                        text,
                        new Vector2(x, y),
                        line.Selected ? Palette.Pink : Palette.Paper,
                        bodySize);
                    y += bodySize + 4;
                }

                y = panel.Bottom - pad - smallSize;
                _font.Draw(
                    spriteBatch,
                    "1-9 выбор · Space купить и сесть · X закрыть",
                    new Vector2(x, y),
                    Palette.Fog,
                    smallSize);
                break;
        }
    }

    private void DrawBag(
        SpriteBatch spriteBatch,
        HudState state,
        Rectangle screenBounds,
        int pad,
        int scale,
        float titleSize,
        float bodySize,
        float smallSize)
    {
        var width = Math.Min(screenBounds.Width - pad * 2, 360 * scale);
        var height = Math.Clamp(200 * scale, 240, (int)(screenBounds.Height * 0.7f));
        var panel = new Rectangle(
            screenBounds.X + (screenBounds.Width - width) / 2,
            screenBounds.Y + (screenBounds.Height - height) / 2 - pad,
            width,
            height);
        UiPanel.Draw(spriteBatch, _pixel, panel, inkAlpha: 0.95f, border: Math.Max(2, scale));

        float x = panel.X + pad;
        float y = panel.Y + pad;
        _font.Draw(spriteBatch, "Сумка / Inventory", new Vector2(x, y), Palette.Gold, titleSize);
        y += titleSize + 10;

        var entries = state.InventoryEntries;
        if (entries.Count == 0)
        {
            _font.Draw(spriteBatch, "Пусто / Empty", new Vector2(x, y), Palette.Fog, bodySize);
            return;
        }

        if (_bagScroll >= entries.Count)
            _bagScroll = Math.Max(0, entries.Count - 1);

        var visible = 8;
        var end = Math.Min(entries.Count, _bagScroll + visible);
        for (var i = _bagScroll; i < end; i++)
        {
            var (id, count) = entries[i];
            var def = _items.GetOrFallback(id);
            var line = $"{def.NameRu} / {def.NameEn}   ×{count}";
            _font.Draw(spriteBatch, line, new Vector2(x, y), Palette.Paper, bodySize);
            y += bodySize + 6;
        }

        if (entries.Count > visible)
        {
            _font.Draw(
                spriteBatch,
                "[ ] / PgUp PgDn прокрутка · scroll",
                new Vector2(x, panel.Bottom - pad - smallSize),
                Palette.Fog,
                smallSize);
        }
    }
}
