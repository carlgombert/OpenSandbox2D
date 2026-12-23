using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Business;
using OpenSandbox2D.Core;
using OpenSandbox2D.Minigames;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui.Business;
using OpenSandbox2D.Ui.Menus;

namespace OpenSandbox2D.Ui.Minigames;

/// <summary>
/// Covering a shift behind the counter of a business you own, seen from the staff side. Customers step up with
/// what they want in a bubble; pick it onto the tray with the buttons (or 1–4) and hand it over by clicking them
/// (or Space, which finds the right customer). Rules live in <see cref="CounterShift"/>.
/// </summary>
public sealed class CounterShiftScreen : IMinigame
{
    private enum Stage { Intro, Working, Done }

    private const int FeetY = 150;
    private const int CounterTop = 150;
    private const int CounterFace = 162;
    private const int ButtonsY = 206;
    private static readonly int[] SlotX = { 120, 240, 360 };
    private static readonly Rectangle LeaveRect = new(6, 4, 54, 16);
    private static readonly Rectangle Tray = new(176, 166, 128, 28);
    private static readonly Rectangle ClearRect = new(310, 172, 40, 16);
    private static readonly Rectangle Win = MenuArt.Centered(250, 128);
    private static readonly string[] Coats = { "navy", "oxblood", "olive", "umber", "slate", "wine", "storm", "sepia", "mossdark", "denim", "khaki", "plaidred" };
    private static readonly string[] Hairs = { "hair", "hairdark", "hairlight", "hairgrey", "raven", "ginger", "blonde", "auburn" };

    private readonly UiPainter _paint;
    private readonly ISfxSink? _sfx;
    private readonly CounterShift _shift;
    private readonly IReadOnlyList<BusinessProductDef> _products;
    private readonly BusinessBrand _brand;
    private readonly string _title;
    private readonly string _hint;
    private readonly string _rushLine;
    private readonly string _businessName;
    private readonly ButtonSet _introButtons = new() { Horizontal = true };
    private readonly ButtonSet _doneButtons = new() { Horizontal = true };
    private readonly List<Popup> _popups = new();
    private readonly float[] _slotBob = new float[CounterShift.Slots];
    private readonly float[] _leaving = new float[CounterShift.Slots];
    private readonly int[] _leavingLook = new int[CounterShift.Slots];
    private readonly bool[] _leavingHappy = new bool[CounterShift.Slots];

    private Stage _stage = Stage.Intro;
    private float _time;
    private float _rushBanner;
    private Point _mouse;
    private bool _pointer;

    private sealed class Popup
    {
        public required string Text;
        public required float X;
        public required float Y;
        public required Color Color;
        public float Age;
    }

    public CounterShiftScreen(UiPainter paint, ISfxSink? sfx, BusinessCompanyDef company, string businessName,
        string title, string hint, string rushLine, int seed)
    {
        _paint = paint;
        _sfx = sfx;
        _products = company.Products.Count > 0
            ? company.Products.Take(4).ToList()
            : new[] { new BusinessProductDef("Order", "glyph:box") };
        _brand = company.Brand;
        _businessName = businessName;
        _title = title;
        _hint = hint;
        _rushLine = rushLine;
        _shift = new CounterShift(_products.Count, seed);
        _introButtons.Set(new[] { new MenuButton("start", "Start the shift"), new MenuButton("leave", "Not now") }, PairRects());
        _doneButtons.Set(new[] { new MenuButton("done", "Clock off") },
            new[] { new Rectangle(Win.Center.X - 49, Win.Bottom - 27, 98, 18) });
    }

    public int Score => _shift.Grade;

    private static Rectangle[] PairRects() => new[]
    {
        new Rectangle(Win.X + 14, Win.Bottom - 27, 98, 18),
        new Rectangle(Win.Right - 112, Win.Bottom - 27, 98, 18)
    };

    private Rectangle ProductRect(int i)
    {
        const int w = 92;
        const int gap = 8;
        var total = _products.Count * w + (_products.Count - 1) * gap;
        var x0 = (Game1.VirtualWidth - total) / 2;
        return new Rectangle(x0 + i * (w + gap), ButtonsY, w, 52);
    }

    private static Rectangle CustomerRect(int slot) => new(SlotX[slot] - 34, 46, 68, FeetY - 44);

    public MinigameOutcome Update(in PlayerIntent intent, float dt)
    {
        _time += dt;
        _pointer = intent.PointerActive;
        _mouse = new Point((int)intent.PointerX, (int)intent.PointerY);
        var ui = UiInput.From(intent);
        UpdateFx(dt);

        switch (_stage)
        {
            case Stage.Intro:
                if (intent.Cancel)
                    return MinigameOutcome.Quit;
                switch (_introButtons.Update(in ui))
                {
                    case "start":
                        _stage = Stage.Working;
                        _sfx?.Play(WorldSfx.UiOpen);
                        break;
                    case "leave":
                        return MinigameOutcome.Quit;
                }
                return MinigameOutcome.Running;

            case Stage.Working:
                if (intent.Cancel || ui.Clicked(LeaveRect))
                {
                    _sfx?.Play(WorldSfx.UiClose);
                    return MinigameOutcome.Quit;
                }
                UpdateWorking(intent, ui, dt);
                return MinigameOutcome.Running;

            default:
                return _doneButtons.Update(in ui) == "done" || intent.Cancel ? MinigameOutcome.Won : MinigameOutcome.Running;
        }
    }

    private void UpdateWorking(in PlayerIntent intent, in UiInput ui, float dt)
    {
        if (intent.WeaponSlot >= 1 && intent.WeaponSlot <= _products.Count)
            Pick(intent.WeaponSlot - 1);
        for (var i = 0; i < _products.Count; i++)
        {
            if (ui.Clicked(ProductRect(i)))
                Pick(i);
        }

        if (ui.Clicked(ClearRect) || ui.RightClick)
            _shift.ClearTray();

        if (intent.Confirm)
            Handle(_shift.Serve());
        for (var s = 0; s < CounterShift.Slots; s++)
        {
            if (ui.Clicked(CustomerRect(s)) && _shift.At(s) is not null)
                Handle(_shift.Serve(s));
        }

        foreach (var e in _shift.Update(dt))
            Handle(e);
    }

    private void Pick(int product)
    {
        if (_shift.Pick(product))
            _sfx?.Play(WorldSfx.UiMove, pitch: product * 0.08f);
        else
            _sfx?.Play(WorldSfx.UiError);
    }

    private void Handle(CounterEvent? maybe)
    {
        if (maybe is not { } e)
            return;
        var x = e.Slot >= 0 ? SlotX[e.Slot] : Game1.VirtualWidth / 2f;
        switch (e.Kind)
        {
            case CounterEventKind.Arrived:
                _slotBob[e.Slot] = 1f;
                break;
            case CounterEventKind.Served:
                _sfx?.Play(WorldSfx.CoinPickup, pitch: Math.Min(0.3f, _shift.Streak * 0.03f));
                AddPopup(e.Vip ? "Thank you! (big tipper)" : Thanks(), x, 60, Palette.Named(e.Vip ? "lamplight" : "mint"));
                StartLeaving(e.Slot, happy: true);
                break;
            case CounterEventKind.WrongOrder:
                _sfx?.Play(WorldSfx.UiError);
                AddPopup("That's not what I asked for", x, 60, Palette.Named("pinklight"));
                break;
            case CounterEventKind.WalkedOut:
                AddPopup("...", x, 70, Palette.Named("ash"));
                StartLeaving(e.Slot, happy: false);
                break;
            case CounterEventKind.RushStarted:
                _rushBanner = 3f;
                _sfx?.Play(WorldSfx.UiOpen);
                break;
            case CounterEventKind.Over:
                _stage = Stage.Done;
                _sfx?.Play(WorldSfx.CoinPickup);
                break;
        }
    }

    private string Thanks() => (_shift.Served % 4) switch
    {
        0 => "Thanks!",
        1 => "Perfect.",
        2 => "Cheers.",
        _ => "Lovely."
    };

    private void StartLeaving(int slot, bool happy)
    {
        _leaving[slot] = 1f;
        _leavingHappy[slot] = happy;
    }

    private void AddPopup(string text, float x, float y, Color c) =>
        _popups.Add(new Popup { Text = text, X = x, Y = y, Color = c });

    private void UpdateFx(float dt)
    {
        _rushBanner = Math.Max(0f, _rushBanner - dt);
        for (var i = 0; i < CounterShift.Slots; i++)
        {
            _slotBob[i] = Math.Max(0f, _slotBob[i] - dt * 3f);
            _leaving[i] = Math.Max(0f, _leaving[i] - dt * 1.6f);
            if (_shift.At(i) is { } c)
                _leavingLook[i] = c.Look;
        }
        foreach (var p in _popups)
            p.Age += dt;
        _popups.RemoveAll(p => p.Age > 1.4f);
    }

    // ------------------------------------------------------------------ pixels

    public void DrawPixels(SpriteBatch sb)
    {
        var primary = Palette.Named(_brand.Primary);
        var accent = Palette.Named(_brand.Accent);

        // Back wall in the company colour, with a dado rail and a chalk menu board.
        _paint.Rect(sb, 0, 0, Game1.VirtualWidth, CounterTop, Color.Lerp(primary, Palette.Black, 0.35f));
        for (var x = 0; x < Game1.VirtualWidth; x += 24)
            _paint.Rect(sb, x, 24, 1, CounterTop - 24, Palette.Black * 0.12f);
        _paint.Rect(sb, 0, 118, Game1.VirtualWidth, 4, accent);
        _paint.Rect(sb, 0, 122, Game1.VirtualWidth, CounterTop - 122, Color.Lerp(primary, Palette.Black, 0.55f));
        DrawMenuBoard(sb, accent);

        // Customers (and the ones walking off), then their bubbles.
        for (var s = 0; s < CounterShift.Slots; s++)
        {
            if (_leaving[s] > 0f && _shift.At(s) is null)
            {
                var drift = (1f - _leaving[s]) * (_leavingHappy[s] ? -40f : 40f);
                Figure(sb, (int)(SlotX[s] + drift), FeetY, _leavingLook[s], _leaving[s], false,
                    _leavingHappy[s] ? Facing.West : Facing.East);
            }
            if (_shift.At(s) is { } c)
            {
                var bob = (int)MathF.Round(MathF.Sin(_slotBob[s] * MathF.PI) * -4f);
                var hover = _stage == Stage.Working && _pointer && CustomerRect(s).Contains(_mouse);
                Figure(sb, SlotX[s], FeetY + bob, c.Look, 1f, hover);
                if (_stage == Stage.Working)
                    Bubble(sb, s, c);
            }
        }

        // Counter: top surface on our side, then the front with the tray and buttons.
        _paint.Rect(sb, 0, CounterTop, Game1.VirtualWidth, CounterFace - CounterTop, Palette.Named("woodlight"));
        _paint.Rect(sb, 0, CounterTop, Game1.VirtualWidth, 1, Palette.Named("ivory"));
        _paint.Rect(sb, 0, CounterFace, Game1.VirtualWidth, Game1.VirtualHeight - CounterFace, Palette.Named("woodmid"));
        for (var x = 0; x < Game1.VirtualWidth; x += 32)
            _paint.Rect(sb, x, CounterFace, 1, Game1.VirtualHeight - CounterFace, Palette.Named("bark") * 0.6f);
        _paint.Rect(sb, 0, ButtonsY - 6, Game1.VirtualWidth, 1, Palette.Named("bark"));

        DrawTray(sb);
        DrawButtons(sb);
        DrawTopBar(sb);

        if (_rushBanner > 0f)
        {
            var a = Math.Min(1f, _rushBanner / 0.4f);
            _paint.Rect(sb, 0, 86, Game1.VirtualWidth, 22, accent * (0.92f * a));
            _paint.Rect(sb, 0, 86, Game1.VirtualWidth, 1, Palette.White * a);
            _paint.Rect(sb, 0, 107, Game1.VirtualWidth, 1, Palette.Black * (0.4f * a));
        }

        if (_stage == Stage.Intro)
        {
            MenuArt.Dim(sb, _paint, 0.5f);
            MenuArt.Window(sb, _paint, Win);
            for (var i = 0; i < _products.Count; i++)
                ProductIcons.Draw(sb, _paint, _products[i].Icon, new Rectangle(Win.X + 20 + i * 54, Win.Y + 58, 20, 20));
            _introButtons.DrawPixels(sb, _paint);
        }
        else if (_stage == Stage.Done)
        {
            MenuArt.Dim(sb, _paint, 0.5f);
            MenuArt.Window(sb, _paint, Win);
            _doneButtons.DrawPixels(sb, _paint);
        }
    }

    private void DrawMenuBoard(SpriteBatch sb, Color accent)
    {
        var board = new Rectangle(118, 27, 244, 22);
        _paint.Rect(sb, board.X - 2, board.Y - 2, board.Width + 4, board.Height + 4, Palette.Named("woodmid"));
        _paint.Rect(sb, board, Palette.Named("coal"));
        _paint.Rect(sb, board.X, board.Y, board.Width, 1, Palette.Named("graphite"));
        var step = board.Width / _products.Count;
        for (var i = 0; i < _products.Count; i++)
            ProductIcons.Draw(sb, _paint, _products[i].Icon, new Rectangle(board.X + i * step + 4, board.Y + 3, 16, 16));
        _paint.Rect(sb, board.X + 6, board.Bottom + 2, 40, 2, accent);
    }

    private void Bubble(SpriteBatch sb, int slot, CounterCustomer c)
    {
        var n = c.Order.Count;
        var w = 8 + n * 18;
        var r = new Rectangle(SlotX[slot] - w / 2, 56, w, 24);
        var frame = c.Vip ? Palette.Named("gold") : Palette.Named("ink");
        _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width, r.Height, Palette.Black * 0.3f);
        _paint.Rect(sb, r, Palette.Named("ivory"));
        _paint.Outline(sb, r, frame);
        if (c.Vip)
            _paint.Outline(sb, UiPainter.Inset(r, 1), Palette.Named("lamplight"));
        _paint.Rect(sb, SlotX[slot] - 2, r.Bottom, 5, 2, Palette.Named("ivory"));
        _paint.Rect(sb, SlotX[slot] - 1, r.Bottom + 2, 3, 2, Palette.Named("ivory"));
        for (var i = 0; i < n; i++)
            ProductIcons.Draw(sb, _paint, _products[c.Order[i]].Icon, new Rectangle(r.X + 4 + i * 18, r.Y + 4, 16, 16));

        // Patience: a thin bar under the bubble, green to amber to red.
        var left = c.PatienceLeft01;
        var bar = new Rectangle(r.X + 2, r.Bottom + 6, r.Width - 4, 3);
        _paint.Rect(sb, bar, Palette.Named("soot"));
        var col = left > 0.5f ? Palette.Named("signalgreen") : left > 0.25f ? Palette.Named("amber") : Palette.Named("signalred");
        _paint.Rect(sb, bar.X, bar.Y, (int)MathF.Round(bar.Width * left), bar.Height, col);
    }

    /// <summary>Townsfolk who come to the counter; picked by the customer's look.</summary>
    private static readonly string[] Shoppers =
    {
        "civilian_a", "civilian_b", "civilian_c", "civilian_student_a", "civilian_student_b", "civilian_tourist",
        "civilian_muscovite", "civilian_axo_a", "civilian_axo_b", "civilian_gym_a", "civilian_msk_elder",
        "civilian_msk_babushka_b", "civilian_msk_shuba", "civilian_msk_suit", "civilian_msk_ushanka"
    };

    private void Figure(SpriteBatch sb, int x, int footY, int look, float alpha, bool hover, Facing facing = Facing.South)
    {
        if (hover)
            _paint.Rect(sb, x - 14, footY - 62, 28, 4, Palette.Named("lamplight") * 0.8f);

        // A real townsperson seen over the counter: three times map size, legs hidden by the counter.
        if (_paint.Sprites.TryGetCharacter(Shoppers[look % Shoppers.Length], out var def, out var tex))
        {
            const int scale = 3;
            var walking = facing != Facing.South;
            var frame = walking ? (int)(_time * 8f) % 4 : 0;
            var src = def.SourceRect(facing, frame);
            var w = src.Width * scale;
            var h = src.Height * scale;
            sb.Draw(tex, new Rectangle(x - w / 2, footY + 20 - h, w, h), src, Color.White * alpha);
            return;
        }

        FallbackFigure(sb, x, footY, look, alpha);
    }

    private void FallbackFigure(SpriteBatch sb, int x, int footY, int look, float alpha)
    {
        const int s = 3;
        var coat = Palette.Named(Coats[look % Coats.Length]) * alpha;
        var hair = Palette.Named(Hairs[(look / 7) % Hairs.Length]) * alpha;
        var skin = Palette.Named((look / 3 % 4) switch { 0 => "skin", 1 => "skinmid", 2 => "skintan", _ => "skinfair" }) * alpha;
        void R(int rx, int ry, int w, int h, Color c) => _paint.Rect(sb, x + rx * s, footY + ry * s, w * s, h * s, c);
        R(-4, -12, 9, 12, coat);
        R(-4, -12, 1, 12, Palette.Black * (0.25f * alpha));
        R(-1, -12, 3, 3, Palette.Named("cream") * alpha);
        R(-3, -17, 7, 6, skin);
        R(-3, -18, 7, 2, hair);
        R(-4, -17, 1, 3, hair);
        R(4, -17, 1, 2, hair);
        R(-1, -15, 1, 1, Palette.Named("ink") * alpha);
        R(2, -15, 1, 1, Palette.Named("ink") * alpha);
    }

    private void DrawTray(SpriteBatch sb)
    {
        _paint.Rect(sb, Tray.X + 2, Tray.Y + 2, Tray.Width, Tray.Height, Palette.Black * 0.3f);
        _paint.Rect(sb, Tray, Palette.Named("steel"));
        _paint.Outline(sb, Tray, Palette.Named("steeldark"));
        _paint.Rect(sb, Tray.X + 1, Tray.Y + 1, Tray.Width - 2, 1, Palette.Named("steelight"));
        for (var i = 0; i < CounterShift.MaxTray; i++)
        {
            var slot = new Rectangle(Tray.X + 8 + i * 40, Tray.Y + 4, 32, 20);
            _paint.Rect(sb, slot, Palette.Named("steeldark") * 0.5f);
            if (i < _shift.Tray.Count)
                ProductIcons.Draw(sb, _paint, _products[_shift.Tray[i]].Icon, slot);
        }

        var match = _shift.MatchingSlot();
        if (match >= 0 && _stage == Stage.Working)
        {
            var pulse = 0.5f + 0.5f * MathF.Sin(_time * 8f);
            _paint.Outline(sb, UiPainter.Inset(Tray, -2), Palette.Named("signalgreen") * pulse);
        }

        var hoverClear = _pointer && ClearRect.Contains(_mouse);
        _paint.Button(sb, ClearRect, _shift.Tray.Count > 0, hoverClear);
    }

    private void DrawButtons(SpriteBatch sb)
    {
        for (var i = 0; i < _products.Count; i++)
        {
            var r = ProductRect(i);
            var hover = _stage == Stage.Working && _pointer && r.Contains(_mouse);
            _paint.Rect(sb, r.X + 2, r.Y + 2, r.Width, r.Height, Palette.Black * 0.35f);
            _paint.Rect(sb, r, Palette.Named(hover ? "ivory" : "cream"));
            _paint.Rect(sb, r.X, r.Y, r.Width, 3, Palette.Named(_brand.Accent));
            _paint.Outline(sb, r, Palette.Named("bark"));
            ProductIcons.Draw(sb, _paint, _products[i].Icon, new Rectangle(r.X + 4, r.Y + 8, 36, 36), scale: 2);
            _paint.KeyCap(sb, new Rectangle(r.Right - 15, r.Y + 7, 11, 11));
        }
    }

    private void DrawTopBar(SpriteBatch sb)
    {
        _paint.Rect(sb, 0, 0, Game1.VirtualWidth, 24, Palette.Named("coal"));
        _paint.Rect(sb, 0, 23, Game1.VirtualWidth, 1, Palette.Named(_brand.Accent));
        _paint.Button(sb, LeaveRect, true, _pointer && LeaveRect.Contains(_mouse));
        foreach (var box in new[] { TimeBox, ServedBox, MissedBox, StreakBox })
            _paint.Panel(sb, box, PanelStyle.Plaque);
    }

    private static readonly Rectangle TimeBox = new(66, 2, 50, 20);
    private static readonly Rectangle ServedBox = new(300, 2, 54, 20);
    private static readonly Rectangle MissedBox = new(358, 2, 54, 20);
    private static readonly Rectangle StreakBox = new(416, 2, 58, 20);

    // ------------------------------------------------------------------ text

    public void DrawText(in UiText t)
    {
        var cream = Palette.Named("cream");
        var tan = Palette.Named("tan");
        t.Draw("Leave · Esc", LeaveRect.Center.X, LeaveRect.Y + 4.5f, HudLayout.Tiny, cream, TextAlign.Center);
        t.Draw(_title, 124, 6, HudLayout.Body, Palette.Named(_brand.Accent));
        t.Draw(_businessName, 124 + t.Measure(_title, HudLayout.Body) + 6, 7.5f, HudLayout.Tiny, tan);

        var remaining = (int)MathF.Ceiling(_shift.Remaining);
        t.Draw("TIME", TimeBox.X + 4, TimeBox.Y + 2, 4.5f, tan);
        t.Draw($"{remaining / 60}:{remaining % 60:00}", TimeBox.X + 4, TimeBox.Y + 8.5f, 8f,
            remaining <= 10 && _stage == Stage.Working ? Palette.Named("signalred") : cream);
        t.Draw("SERVED", ServedBox.X + 4, ServedBox.Y + 2, 4.5f, tan);
        t.Draw(_shift.Served.ToString(), ServedBox.X + 4, ServedBox.Y + 8.5f, 8f, Palette.Named("mint"));
        t.Draw("WALKED OUT", MissedBox.X + 4, MissedBox.Y + 2, 4.5f, tan);
        t.Draw(_shift.WalkedOut.ToString(), MissedBox.X + 4, MissedBox.Y + 8.5f, 8f, cream);
        t.Draw("IN A ROW", StreakBox.X + 4, StreakBox.Y + 2, 4.5f, tan);
        t.Draw(_shift.Streak.ToString(), StreakBox.X + 4, StreakBox.Y + 8.5f, 8f, _shift.Streak >= 5 ? Palette.Named("lamplight") : cream);

        for (var i = 0; i < _products.Count; i++)
        {
            var r = ProductRect(i);
            t.Draw((i + 1).ToString(), r.Right - 9.5f, r.Y + 7.5f, HudLayout.Tiny, Palette.Named("ink"), TextAlign.Center, shadow: false);
            t.Draw(_products[i].NameEn, r.X + 42, r.Y + 24, HudLayout.Small, Palette.Named("ink"), shadow: false);
        }

        var boardStep = 244f / _products.Count;
        for (var i = 0; i < _products.Count; i++)
            t.Draw(_products[i].NameEn, 118 + i * boardStep + 23, 32.5f, HudLayout.Tiny, Palette.Named("chalk"));

        // Text layers draw over every pixel: while a window is up, leave out what sits behind it.
        if (_stage != Stage.Working)
        {
            WindowText(in t);
            return;
        }

        t.Draw("Clear", ClearRect.Center.X, ClearRect.Y + 4.5f, HudLayout.Tiny, cream, TextAlign.Center);
        t.Draw("Tray", Tray.X - 6, Tray.Y + 10, HudLayout.Tiny, Palette.Named("biscuit"), TextAlign.Right);
        var tip = _shift.MatchingSlot() >= 0 ? "Click the customer, or Space" : "1-4 or click to pick, right-click clears";
        t.Draw(tip, Game1.VirtualWidth / 2f, ButtonsY - 15, HudLayout.Tiny, Palette.Named("biscuit"), TextAlign.Center);

        foreach (var p in _popups)
        {
            var a = Math.Clamp(1.4f - p.Age, 0f, 1f);
            t.Draw(p.Text, p.X, p.Y - p.Age * 16f, HudLayout.Small, p.Color * a, TextAlign.Center);
        }

        if (_rushBanner > 0f)
        {
            var a = Math.Min(1f, _rushBanner / 0.4f);
            t.Draw(_rushLine, Game1.VirtualWidth / 2f, 91, HudLayout.Body, Palette.White * a, TextAlign.Center);
        }
    }

    private void WindowText(in UiText t)
    {
        var cream = Palette.Named("cream");
        var tan = Palette.Named("tan");
        if (_stage == Stage.Intro)
        {
            t.Draw(_title, Win.X + 16, Win.Y + 5f, HudLayout.Body, cream);
            t.Draw(_businessName, Win.X + 16, Win.Y + 22, HudLayout.Small, cream);
            t.Draw(_hint, Win.X + 16, Win.Y + 34, HudLayout.Tiny, tan);
            t.Draw("Customers walk out if they wait too long. Nobody gets fired.", Win.X + 16, Win.Y + 43, HudLayout.Tiny, tan);
            for (var i = 0; i < _products.Count; i++)
                t.Draw(_products[i].NameEn, Win.X + 30 + i * 54, Win.Y + 82, HudLayout.Tiny, cream, TextAlign.Center);
            _introButtons.DrawText(in t, HudLayout.Small);
        }
        else if (_stage == Stage.Done)
        {
            t.Draw("End of shift", Win.X + 16, Win.Y + 5f, HudLayout.Body, cream);
            t.Draw(GradeWords(_shift.Grade), Win.X + 16, Win.Y + 26, HudLayout.Body, Palette.Named("lamplight"));
            t.Draw($"Served {_shift.Served} · Walked out {_shift.WalkedOut} · Best run {_shift.BestStreak}", Win.X + 16, Win.Y + 44,
                HudLayout.Small, cream);
            t.Draw("You're paid when the job is marked done.", Win.X + 16, Win.Y + 58, HudLayout.Tiny, tan);
            _doneButtons.DrawText(in t, HudLayout.Small);
        }
    }

    private static string GradeWords(int grade) => grade switch
    {
        >= 85 => "Smooth shift. Regulars noticed.",
        >= 60 => "Good shift.",
        >= 35 => "Busy shift. You kept it going.",
        _ => "Rough one. The staff covered for you."
    };

    public bool CoversHud => true;

    public void DebugStage(float seconds)
    {
        if (seconds <= 0f)
            return;   // @0: the intro window
        _stage = Stage.Working;
        _shift.Simulate(seconds);
        // Let a queue form after the simulated serving so the shot shows people at the counter.
        for (var i = 0; i < 80 && !_shift.IsOver && Enumerable.Range(0, CounterShift.Slots).Count(s => _shift.At(s) is not null) < 3; i++)
            _shift.Update(0.1f);
        if (_shift.IsOver)
            _stage = Stage.Done;
    }
}
