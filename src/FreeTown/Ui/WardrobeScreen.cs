using FreeTown.Looks;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui;

public enum WardrobeEvent
{
    None,
    /// <summary><see cref="WardrobeScreen.Look"/> changed; recompose the player sprite.</summary>
    Changed,
    /// <summary>Done: save the look and close.</summary>
    Close
}

/// <summary>
/// Change the player's haircut, hair colour, outfit and skin tone. A turning, walking preview
/// on the left; one row per slot on the right (arrows, or colour chips for hair and skin).
/// Mouse first; arrows/WASD pick a row and step it, Enter or Esc finishes.
/// </summary>
public sealed class WardrobeScreen
{
    private static readonly Rectangle Window = new(56, 28, 368, 214);
    private static readonly Rectangle Stage = new(68, 50, 112, 150);
    private static readonly Rectangle TurnLeft = new(94, 207, 16, 14);
    private static readonly Rectangle TurnRight = new(138, 207, 16, 14);
    private static readonly Rectangle RandomButton = new(196, 212, 72, 16);
    private static readonly Rectangle DoneButton = new(340, 212, 72, 16);
    private const int RowX = 196;
    private const int RowY = 52;
    private const int RowPitch = 37;
    private const int ChipPitch = 20;
    private const float TurnEvery = 1.6f;
    private const float FrameTime = 0.15f;

    private static readonly LookSlot[] Rows = { LookSlot.Haircut, LookSlot.HairColor, LookSlot.Outfit, LookSlot.Skin };
    private static readonly Facing[] TurnOrder = { Facing.South, Facing.East, Facing.North, Facing.West };

    private readonly UiPainter _paint;
    private readonly LookCatalog _catalog;
    private readonly Random _rng = new();
    private string _spriteId = "player";
    private int _focus;
    private bool _keyboard;
    private string? _hover;
    private float _time;
    private int _turn;
    private bool _manualTurn;

    public WardrobeScreen(UiPainter paint, LookCatalog catalog)
    {
        _paint = paint;
        _catalog = catalog;
        Look = catalog.Default;
    }

    public bool IsOpen { get; private set; }

    public PlayerAppearance Look { get; private set; }

    public void Open(PlayerAppearance look, string spriteId)
    {
        Look = _catalog.Normalize(look);
        _spriteId = spriteId;
        IsOpen = true;
        _focus = 0;
        _keyboard = false;
        _time = 0f;
        _turn = 0;
        _manualTurn = false;
    }

    public void Close() => IsOpen = false;

    public void Tick(float dt)
    {
        _time += dt;
        if (!_manualTurn)
            _turn = (int)(_time / TurnEvery) % TurnOrder.Length;
    }

    // ------------------------------------------------------------------ layout

    private static int RowTop(int row) => RowY + row * RowPitch;

    private static bool IsChips(LookSlot slot) => slot is LookSlot.HairColor or LookSlot.Skin;

    private static Rectangle Prev(int row) => new(RowX, RowTop(row) + 10, 16, 16);

    private static Rectangle Next(int row) => new(RowX + 200, RowTop(row) + 10, 16, 16);

    private static Rectangle Field(int row) => new(RowX + 20, RowTop(row) + 10, 176, 16);

    private Rectangle Chip(int row, int i)
    {
        var n = _catalog.Options(Rows[row]).Count;
        var span = n * ChipPitch - 4;
        var x0 = Field(row).Center.X - span / 2;
        return new Rectangle(x0 + i * ChipPitch, RowTop(row) + 10, 16, 16);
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

        if (ui.Cancel || (ui.Confirm && !ui.Click))
            return WardrobeEvent.Close;

        if (ui.NavY != 0)
            _focus = (_focus + ui.NavY + Rows.Length) % Rows.Length;
        if (ui.NavX != 0)
            return Set(_catalog.Cycle(Look, Rows[_focus], ui.NavX));

        _hover = HitTest(ui);
        if (!ui.Click || _hover is null)
            return WardrobeEvent.None;

        switch (_hover)
        {
            case "done":
                return WardrobeEvent.Close;
            case "random":
                return Set(_catalog.Random(_rng.Next));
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
        if (ui.Over(DoneButton))
            return "done";
        if (ui.Over(RandomButton))
            return "random";
        if (ui.Over(TurnLeft))
            return "turn-";
        if (ui.Over(TurnRight))
            return "turn+";
        for (var row = 0; row < Rows.Length; row++)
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

        for (var row = 0; row < Rows.Length; row++)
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

        _paint.Button(sb, RandomButton, true, _hover == "random");
        _paint.Button(sb, DoneButton, true, _hover == "done");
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

    public void DrawText(in UiText t)
    {
        var header = new Rectangle(Window.X + 3, Window.Y + 3, Window.Width - 6, 13);
        t.Draw("Wardrobe", header.X + 14, header.Y + 2.5f, 8f, Palette.Gold);

        var tan = Palette.Named("tan");
        var labels = new[] { "HAIRCUT", "HAIR COLOUR", "OUTFIT", "SKIN" };
        for (var row = 0; row < Rows.Length; row++)
        {
            var slot = Rows[row];
            var y = RowTop(row);
            var name = _catalog.Selected(Look, slot).NameEn;
            t.Draw(labels[row], RowX, y, HudLayout.Tiny, tan);
            if (IsChips(slot))
            {
                t.Draw(name, RowX + 216, y - 0.5f, HudLayout.Small, Palette.Paper, TextAlign.Right);
                continue;
            }

            var f = Field(row);
            var i = _catalog.IndexOf(slot, Look.Get(slot)) + 1;
            t.Draw(name, f.Center.X, f.Y + 4.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
            t.Draw($"{i}/{_catalog.Options(slot).Count}", RowX + 216, y - 0.5f, HudLayout.Tiny, tan * 0.8f, TextAlign.Right);
        }

        t.Draw("Turn", Stage.Center.X, TurnLeft.Y + 4f, HudLayout.Small, Palette.Named("fog"), TextAlign.Center);
        t.Draw("Random", RandomButton.Center.X, RandomButton.Y + 4.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
        t.Draw("Done", DoneButton.Center.X, DoneButton.Y + 4.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
        t.Draw("Arrows: change  ·  Enter: done", Window.Center.X + 50, Window.Bottom - 12, HudLayout.Tiny,
            Palette.Named("fog") * 0.8f, TextAlign.Center);
    }
}
