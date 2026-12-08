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
            HudPrompt.Talk => "TALK",
            HudPrompt.Enter => "ENTER",
            HudPrompt.Train => "TRAIN",
            HudPrompt.Read => "READ",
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

        var hint = IsBagOpen ? "I/Esc close" : "I bag";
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
            HudMode.Read => Math.Clamp(120 * scale, 160, screenBounds.Height / 2),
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
                _font.Draw(spriteBatch, "Decorate", new Vector2(x, y), Palette.Gold, titleSize);
                y += titleSize + 6;
                var decorName = $"{state.DecorItemEn}  ×{state.DecorOwned}";
                _font.Draw(spriteBatch, decorName, new Vector2(x, y), Palette.Paper, bodySize);
                y += bodySize + 8;
                _font.Draw(
                    spriteBatch,
                    "F exit · 1-9 select · Space place · R rotate · X remove",
                    new Vector2(x, y),
                    Palette.Fog,
                    smallSize);
                break;

            case HudMode.Shop:
                _font.Draw(
                    spriteBatch,
                    $"{state.ShopTitleEn}   $ {state.Wallet}",
                    new Vector2(x, y),
                    Palette.Gold,
                    titleSize);
                y += titleSize + 8;
                foreach (var line in state.ShopLines)
                {
                    var text = $"{line.Index}  {line.NameEn}  ${line.Price}  ×{line.Owned}";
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
                    "F exit · 1-9 select · Space buy",
                    new Vector2(x, y),
                    Palette.Fog,
                    smallSize);
                break;

            case HudMode.Blackjack:
                _font.Draw(spriteBatch, $"Blackjack   $ {state.Wallet}", new Vector2(x, y), Palette.Gold, titleSize);
                y += titleSize + 8;
                _font.Draw(spriteBatch, state.BlackjackDealerLine ?? "", new Vector2(x, y), Palette.Paper, bodySize);
                y += bodySize + 4;
                _font.Draw(spriteBatch, state.BlackjackPlayerLine ?? "", new Vector2(x, y), Palette.Pink, bodySize);
                y += bodySize + 8;
                _font.Draw(spriteBatch, state.BlackjackStatus ?? "", new Vector2(x, y), Palette.Fog, smallSize);
                break;

            case HudMode.Roulette:
                _font.Draw(spriteBatch, $"Roulette   $ {state.Wallet}", new Vector2(x, y), Palette.Gold, titleSize);
                y += titleSize + 8;
                _font.Draw(spriteBatch, state.RouletteResultLine ?? "", new Vector2(x, y), Palette.Paper, bodySize);
                y += bodySize + 8;
                _font.Draw(spriteBatch, state.RouletteStatus ?? "", new Vector2(x, y), Palette.Fog, smallSize);
                break;

            case HudMode.Slots:
                _font.Draw(spriteBatch, $"Slots   $ {state.Wallet}", new Vector2(x, y), Palette.Gold, titleSize);
                y += titleSize + 8;
                _font.Draw(spriteBatch, state.SlotsReelsLine ?? "", new Vector2(x, y), Palette.Pink, bodySize);
                y += bodySize + 8;
                _font.Draw(spriteBatch, state.SlotsStatus ?? "", new Vector2(x, y), Palette.Fog, smallSize);
                break;

            case HudMode.Ticket:
                _font.Draw(
                    spriteBatch,
                    $"Ticket  {state.TicketFromEn}   $ {state.Wallet}",
                    new Vector2(x, y),
                    Palette.Gold,
                    titleSize);
                y += titleSize + 8;
                _font.Draw(spriteBatch, $"Price  ${state.TicketPrice}", new Vector2(x, y), Palette.Paper, bodySize);
                y += bodySize + 6;
                foreach (var line in state.TicketLines)
                {
                    var text = $"{line.Index}  {line.NameEn}";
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
                    "1-9 select · Space buy and board · X close",
                    new Vector2(x, y),
                    Palette.Fog,
                    smallSize);
                break;

            case HudMode.Read:
                _font.Draw(spriteBatch, "Read", new Vector2(x, y), Palette.Gold, titleSize);
                y += titleSize + 8;
                var textMaxW = panel.Width - pad * 2;
                foreach (var line in Wrap(state.ReadTextRu ?? "", bodySize, textMaxW))
                {
                    _font.Draw(spriteBatch, line, new Vector2(x, y), Palette.Paper, bodySize);
                    y += bodySize + 2;
                }

                y += 4;
                foreach (var line in Wrap(state.ReadTextEn ?? "", smallSize, textMaxW))
                {
                    _font.Draw(spriteBatch, line, new Vector2(x, y), Palette.Fog, smallSize);
                    y += smallSize + 2;
                }

                y = panel.Bottom - pad - smallSize;
                _font.Draw(
                    spriteBatch,
                    "Space / Enter close · X close",
                    new Vector2(x, y),
                    Palette.Fog,
                    smallSize);
                break;
        }
    }

    private List<string> Wrap(string text, float fontSize, float maxWidth)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
            return result;

        foreach (var paragraph in text.Replace("\r\n", "\n").Split('\n'))
        {
            if (paragraph.Length == 0)
            {
                result.Add("");
                continue;
            }

            var words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var line = "";
            foreach (var word in words)
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (_font.Measure(candidate, fontSize).X <= maxWidth || line.Length == 0)
                {
                    line = candidate;
                    continue;
                }

                result.Add(line);
                line = word;
            }

            if (line.Length > 0)
                result.Add(line);
        }

        return result;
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
        _font.Draw(spriteBatch, "Inventory", new Vector2(x, y), Palette.Gold, titleSize);
        y += titleSize + 10;

        var entries = state.InventoryEntries;
        if (entries.Count == 0)
        {
            _font.Draw(spriteBatch, "Empty", new Vector2(x, y), Palette.Fog, bodySize);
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
            var line = $"{def.NameEn}   ×{count}";
            _font.Draw(spriteBatch, line, new Vector2(x, y), Palette.Paper, bodySize);
            y += bodySize + 6;
        }

        if (entries.Count > visible)
        {
            _font.Draw(
                spriteBatch,
                "[ ] / PgUp PgDn scroll",
                new Vector2(x, panel.Bottom - pad - smallSize),
                Palette.Fog,
                smallSize);
        }
    }
}
