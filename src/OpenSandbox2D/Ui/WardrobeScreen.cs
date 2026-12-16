using OpenSandbox2D.Looks;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

public enum WardrobeEvent
{
    None,
    /// <summary><see cref="WardrobeScreen.Look"/> changed; recompose the player sprite.</summary>
    Changed,
    /// <summary>Confirmed: keep the look (and pay <see cref="WardrobeScreen.Total"/> in a shop).</summary>
    Confirm,
    /// <summary>Walked away: put the look back the way it was when the screen opened.</summary>
    Cancel
}

/// <summary>
/// What the wardrobe screen is for: building a character at the start of a game (every slot, free,
/// cannot be backed out of), or a visit to the barber / clothes shop (only its slots, priced).
/// </summary>
public sealed record WardrobeSession(string Title, IReadOnlyList<LookSlot> Slots, bool Priced, bool CanCancel = true)
{
    public static readonly LookSlot[] AllSlots = { LookSlot.Haircut, LookSlot.HairColor, LookSlot.Outfit, LookSlot.Headgear, LookSlot.Skin };

    public static WardrobeSession Creator { get; } = new("Who are you?", AllSlots, Priced: false, CanCancel: false);

    public static WardrobeSession Shop(LookShopDef shop) => new(shop.NameEn, shop.Slots, Priced: !shop.Free, CanCancel: true);
}

/// <summary>
/// Pick a haircut, hair colour, outfit and skin tone. A turning, walking preview on the left;
/// one row per slot on the right (arrows, or colour chips for hair and skin). In a shop each row
/// shows its price and the confirm button charges the total. Mouse first; arrows/WASD pick a row
/// and step it, Enter confirms, Esc leaves a shop.
/// </summary>
public sealed class WardrobeScreen
{
    private static readonly Rectangle Window = new(56, 28, 368, 214);
    private static readonly Rectangle Stage = new(68, 50, 112, 150);
    private static readonly Rectangle TurnLeft = new(94, 207, 16, 14);
    private static readonly Rectangle TurnRight = new(138, 207, 16, 14);
    private static readonly Rectangle SecondButton = new(196, 212, 72, 16);
    private static readonly Rectangle ConfirmButton = new(330, 212, 82, 16);
    private const int RowX = 196;
    private const int RowY = 52;
    private const int RowPitch = 37;
    private const int ChipPitch = 20;
    private const float TurnEvery = 1.6f;
    private const float FrameTime = 0.15f;

    private static readonly Facing[] TurnOrder = { Facing.South, Facing.East, Facing.North, Facing.West };

    private readonly UiPainter _paint;
    private readonly LookCatalog _catalog;
    private readonly Random _rng = new();
    private WardrobeSession _session = WardrobeSession.Creator;
    private PlayerAppearance _original;
    private string _spriteId = "player";
    private int _focus;
    private bool _keyboard;
    private string? _hover;
    private float _time;
    private int _turn;
    private bool _manualTurn;
    private float _brokeFlash;

    public WardrobeScreen(UiPainter paint, LookCatalog catalog)
    {
        _paint = paint;
        _catalog = catalog;
        Look = catalog.Default;
        _original = Look;
    }

    public bool IsOpen { get; private set; }

    public PlayerAppearance Look { get; private set; }

    /// <summary>The look the screen opened with (what Cancel restores).</summary>
    public PlayerAppearance Original => _original;

    /// <summary>Cash on hand, shown in a shop and checked before paying.</summary>
    public int Balance { get; set; }

    /// <summary>What the current choices cost (0 outside a shop, or when nothing changed).</summary>
    public int Total => _session.Priced ? LookBill.Total(_catalog, _original, Look, _session.Slots) : 0;

    private IReadOnlyList<LookSlot> Rows => _session.Slots;

    private bool CanConfirm => !_session.Priced || Total <= Balance;

    public void Open(PlayerAppearance look, string spriteId, WardrobeSession session)
    {
        _session = session;
        Look = _catalog.Normalize(look);
        _original = Look;
        _spriteId = spriteId;
        IsOpen = true;
        _focus = 0;
        _keyboard = false;
        _time = 0f;
        _turn = 0;
        _manualTurn = false;
        _brokeFlash = 0f;
    }

    public void Close() => IsOpen = false;

    public void Tick(float dt)
    {
        _time += dt;
        _brokeFlash = Math.Max(0f, _brokeFlash - dt);
        if (!_manualTurn)
            _turn = (int)(_time / TurnEvery) % TurnOrder.Length;
    }

    // ------------------------------------------------------------------ layout

    private int RowTop(int row) => (Rows.Count >= 5 ? 47 : RowY) + row * (Rows.Count >= 5 ? 31 : RowPitch);

    private static bool IsChips(LookSlot slot) => slot is LookSlot.HairColor or LookSlot.Skin;

    private Rectangle Prev(int row) => new(RowX, RowTop(row) + 9, 16, 15);

    private Rectangle Next(int row) => new(RowX + 200, RowTop(row) + 9, 16, 15);

    private Rectangle Field(int row) => new(RowX + 20, RowTop(row) + 9, 176, 15);

    /// <summary>The receipt under the rows in a shop (barber: two rows, clothes: two).</summary>
    private Rectangle Receipt => new(RowX, RowTop(Rows.Count) + 4, 216, 200 - RowTop(Rows.Count));

    private Rectangle Chip(int row, int i)
    {
        var n = _catalog.Options(Rows[row]).Count;
        var span = n * ChipPitch - 4;
        var x0 = Field(row).Center.X - span / 2;
        return new Rectangle(x0 + i * ChipPitch, RowTop(row) + 9, 16, 15);
    }

    // ------------------------------------------------------------------ input

    public WardrobeEvent Update(in UiInput ui)
    {
        if (!IsOpen)
            return WardrobeEvent.None;

        if (ui.NavX != 0 || ui.NavY != 0)
            _keyboard = true;
        else if (ui.Click)
            _keyboard = false;

        if (ui.Cancel)
            return _session.CanCancel ? WardrobeEvent.Cancel : WardrobeEvent.None;
        if (ui.Confirm && !ui.Click)
            return TryConfirm();

        if (ui.NavY != 0)
            _focus = (_focus + ui.NavY + Rows.Count) % Rows.Count;
        if (ui.NavX != 0)
            return Set(_catalog.Cycle(Look, Rows[_focus], ui.NavX));

        _hover = HitTest(ui);
        if (!ui.Click || _hover is null)
            return WardrobeEvent.None;

        switch (_hover)
        {
            case "confirm":
                return TryConfirm();
            case "second":
                return _session.CanCancel ? WardrobeEvent.Cancel : Set(RandomLook());
            case "turn-":
            case "turn+":
                _manualTurn = true;
                _turn = (_turn + (_hover == "turn+" ? 1 : TurnOrder.Length - 1)) % TurnOrder.Length;
                return WardrobeEvent.None;
        }

        var parts = _hover.Split(':');
        var row = int.Parse(parts[1]);
        _focus = row;
        var slot = Rows[row];
        return parts[0] switch
        {
            "prev" => Set(_catalog.Cycle(Look, slot, -1)),
            "next" => Set(_catalog.Cycle(Look, slot, 1)),
            "chip" => Set(Look.With(slot, _catalog.Options(slot)[int.Parse(parts[2])].Id)),
            _ => WardrobeEvent.None
        };
    }

    private WardrobeEvent TryConfirm()
    {
        if (CanConfirm)
            return WardrobeEvent.Confirm;
        _brokeFlash = 1.2f;
        return WardrobeEvent.None;
    }

    private PlayerAppearance RandomLook() => LookBill.Restrict(Look, _catalog.Random(_rng.Next), Rows.ToArray());

    private WardrobeEvent Set(PlayerAppearance look)
    {
        if (look == Look)
            return WardrobeEvent.None;
        Look = look;
        return WardrobeEvent.Changed;
    }

    private string? HitTest(in UiInput ui)
    {
        if (!ui.Active)
            return null;
        if (ui.Over(ConfirmButton))
            return "confirm";
        if (ui.Over(SecondButton))
            return "second";
        if (ui.Over(TurnLeft))
            return "turn-";
        if (ui.Over(TurnRight))
            return "turn+";
        for (var row = 0; row < Rows.Count; row++)
        {
            if (ui.Over(Prev(row)))
                return $"prev:{row}";
            if (ui.Over(Next(row)))
                return $"next:{row}";
            if (!IsChips(Rows[row]))
            {
                if (ui.Over(Field(row)))
                    return $"next:{row}";
                continue;
            }

            for (var i = 0; i < _catalog.Options(Rows[row]).Count; i++)
            {
                if (ui.Over(Chip(row, i)))
                    return $"chip:{row}:{i}";
            }
        }

        return null;
    }

    // ------------------------------------------------------------------ pixel pass

    public void DrawPixels(SpriteBatch sb)
    {
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.5f);
        _paint.Panel(sb, Window);
        _paint.Header(sb, Window);
        DrawStage(sb);

        for (var row = 0; row < Rows.Count; row++)
        {
            var slot = Rows[row];
            if (_keyboard && row == _focus)
                _paint.Rect(sb, RowX - 4, RowTop(row) - 3, 224, 32, Palette.Named("night"));
            _paint.ArrowButton(sb, Prev(row), true, true, _hover == $"prev:{row}");
            _paint.ArrowButton(sb, Next(row), false, true, _hover == $"next:{row}");
            if (!IsChips(slot))
            {
                _paint.SlotBox(sb, Field(row), _hover == $"next:{row}" ? SlotLook.Hover : SlotLook.Normal);
                continue;
            }

            var options = _catalog.Options(slot);
            var chosen = _catalog.IndexOf(slot, Look.Get(slot));
            for (var i = 0; i < options.Count; i++)
            {
                var r = Chip(row, i);
                var look = i == chosen ? SlotLook.Selected : _hover == $"chip:{row}:{i}" ? SlotLook.Hover : SlotLook.Normal;
                _paint.SlotBox(sb, r, look);
                if (options[i].Swatch is { } sw && Palette.TryNamed(sw, out var c))
                {
                    var inner = UiPainter.Inset(r, 3);
                    _paint.Rect(sb, inner, c);
                    _paint.Rect(sb, inner.X, inner.Y, inner.Width, 1, Palette.White * 0.25f);
                }
            }
        }

        if (_session.Priced)
            _paint.SlotBox(sb, Receipt, SlotLook.Normal);
        _paint.Button(sb, SecondButton, true, _hover == "second");
        _paint.Button(sb, ConfirmButton, CanConfirm, _hover == "confirm");
    }

    private void DrawStage(SpriteBatch sb)
    {
        _paint.Rect(sb, Stage, Palette.Named("night"));
        _paint.Rect(sb, Stage.X, Stage.Bottom - 22, Stage.Width, 22, Palette.Named("graphite"));
        _paint.Rect(sb, Stage.X, Stage.Bottom - 22, Stage.Width, 1, Palette.Named("gunmetal"));
        _paint.Outline(sb, Stage, Palette.Named("coal"));
        var cx = Stage.Center.X;
        var floor = Stage.Bottom - 12;
        _paint.Rect(sb, cx - 20, floor - 2, 40, 4, Palette.Black * 0.4f);
        _paint.Rect(sb, cx - 14, floor - 3, 28, 1, Palette.Black * 0.3f);

        if (_paint.Sprites.TryGetCharacter(_spriteId, out var def, out var tex))
        {
            const int scale = 4;
            var frame = (int)(_time / FrameTime) % def.FrameCount;
            var src = def.SourceRect(TurnOrder[_turn], frame);
            var w = def.FrameWidth * scale;
            var h = def.FrameHeight * scale;
            sb.Draw(tex, new Rectangle(cx - w / 2, floor + 2 - h, w, h), src, Color.White);
        }

        _paint.ArrowButton(sb, TurnLeft, true, true, _hover == "turn-");
        _paint.ArrowButton(sb, TurnRight, false, true, _hover == "turn+");
    }

    // ------------------------------------------------------------------ text pass

    private static string Label(LookSlot slot) => slot switch
    {
        LookSlot.Haircut => "HAIRCUT",
        LookSlot.HairColor => "HAIR COLOUR",
        LookSlot.Outfit => "OUTFIT",
        LookSlot.Headgear => "HEADGEAR",
        _ => "SKIN"
    };

    private static string ReceiptLabel(LookSlot slot) => slot switch
    {
        LookSlot.Haircut => "Cut",
        LookSlot.HairColor => "Colour",
        LookSlot.Outfit => "Outfit",
        LookSlot.Headgear => "Gear",
        _ => "Skin"
    };

    /// <summary>Screenshot harness: show <paramref name="look"/> as if the player had picked it.</summary>
    public void DebugPreview(PlayerAppearance look) => Look = _catalog.Normalize(LookBill.Restrict(Look, look, Rows.ToArray()));

    private void DrawReceipt(in UiText t, Color tan)
    {
        var r = Receipt;
        var x0 = r.X + 8;
        var x1 = r.Right - 8;
        var y = r.Y + 6f;
        t.Draw("RECEIPT", x0, y, HudLayout.Tiny, tan);
        y += 12f;
        var any = false;
        foreach (var slot in Rows)
        {
            var option = _catalog.Selected(Look, slot);
            if (string.Equals(option.Id, _catalog.Selected(_original, slot).Id, StringComparison.OrdinalIgnoreCase))
                continue;
            any = true;
            t.Draw($"{ReceiptLabel(slot)}: {option.NameEn}", x0, y, HudLayout.Small, Palette.Paper);
            t.Draw($"${option.Price}", x1, y, HudLayout.Small, Palette.Paper, TextAlign.Right);
            y += 11f;
        }

        if (!any)
        {
            t.Draw("Nothing changed yet.", x0, y, HudLayout.Small, Palette.Named("fog") * 0.8f);
            return;
        }

        y += 3f;
        t.Draw("Total", x0, y, HudLayout.Body, Palette.Gold);
        t.Draw($"${Total}", x1, y, HudLayout.Body, CanConfirm ? Palette.Gold : Palette.Named("coral"), TextAlign.Right);
    }

    public void DrawText(in UiText t)
    {
        var header = new Rectangle(Window.X + 3, Window.Y + 3, Window.Width - 6, 13);
        t.Draw(_session.Title, header.X + 14, header.Y + 2.5f, 8f, Palette.Gold);

        var tan = Palette.Named("tan");
        for (var row = 0; row < Rows.Count; row++)
        {
            var slot = Rows[row];
            var y = RowTop(row);
            var option = _catalog.Selected(Look, slot);
            t.Draw(Label(slot), RowX, y, HudLayout.Tiny, tan);
            var kept = string.Equals(option.Id, _catalog.Selected(_original, slot).Id, StringComparison.OrdinalIgnoreCase);
            var price = !_session.Priced ? null : kept ? "yours" : $"${option.Price}";
            if (IsChips(slot))
            {
                var right = price is null ? option.NameEn : $"{option.NameEn}  {price}";
                t.Draw(right, RowX + 216, y - 0.5f, HudLayout.Small, Palette.Paper, TextAlign.Right);
                continue;
            }

            var f = Field(row);
            t.Draw(option.NameEn, f.Center.X, f.Y + 4.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
            if (price is not null)
            {
                t.Draw(price, RowX + 216, y - 0.5f, HudLayout.Small, kept ? tan * 0.8f : Palette.Gold, TextAlign.Right);
                continue;
            }

            var i = _catalog.IndexOf(slot, Look.Get(slot)) + 1;
            t.Draw($"{i}/{_catalog.Options(slot).Count}", RowX + 216, y - 0.5f, HudLayout.Tiny, tan * 0.8f, TextAlign.Right);
        }

        t.Draw("Turn", Stage.Center.X, TurnLeft.Y + 4f, HudLayout.Small, Palette.Named("fog"), TextAlign.Center);
        var fog = Palette.Named("fog") * 0.8f;
        if (_session.Priced)
            DrawReceipt(t, tan);

        if (_session.CanCancel)
        {
            t.Draw("Leave", SecondButton.Center.X, SecondButton.Y + 4.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
            var total = Total;
            t.Draw(_session.Priced && total > 0 ? $"Pay ${total}" : "Done", ConfirmButton.Center.X, ConfirmButton.Y + 4.5f, HudLayout.Body,
                CanConfirm ? Palette.Paper : Palette.Named("ash"), TextAlign.Center);
            if (_session.Priced)
            {
                var broke = _brokeFlash > 0f;
                t.Draw(broke ? $"Not enough money. You have ${Balance}" : $"You have ${Balance}",
                    Window.Center.X + 50, Window.Bottom - 12, HudLayout.Tiny, broke ? Palette.Named("coral") : fog, TextAlign.Center);
            }
            else
            {
                t.Draw("Arena quartermaster · free issue", Window.Center.X + 50, Window.Bottom - 12, HudLayout.Tiny, fog, TextAlign.Center);
            }
        }
        else
        {
            t.Draw("Random", SecondButton.Center.X, SecondButton.Y + 4.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
            t.Draw("Start", ConfirmButton.Center.X, ConfirmButton.Y + 4.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
            t.Draw("Change it later at the barber or the clothes shop", Window.Center.X + 50, Window.Bottom - 12,
                HudLayout.Tiny, fog, TextAlign.Center);
        }
    }
}
