using OpenSandbox2D.Audio;
using OpenSandbox2D.Casino;
using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Casino;

/// <summary>
/// Full-screen slot machine. <see cref="SlotMachine"/> decides every spin up front; this class
/// pulls the lever, spins the reels onto the decided stops, then presents the line wins
/// (payline flashes, win counter, coin shower) before the bank shows the money.
/// </summary>
public sealed class SlotScreen
{
    private const float LeverTime = 0.5f;
    private const float FirstStop = 0.95f;
    private const float StopGap = 0.42f;
    private const float AllWinsTime = 1.3f;
    private const float PerLineTime = 1.1f;
    private const int LeverRestY = 50;
    private const int LeverPulledY = 98;

    private readonly SlotMachine _machine;
    private readonly Wallet _wallet;
    private readonly CasinoPainter _paint;
    private readonly CasinoText _text;
    private readonly CasinoChrome _chrome;
    private readonly SlotPanels _panels;
    private readonly ISfxSink? _sfx;
    private readonly SlotReelSpin[] _reels = new SlotReelSpin[SlotReels.Count];
    private readonly SlotCoinShower _shower = new();
    private List<CasinoButton> _buttons = new();
    private bool _backdropBuilt;
    private int _round;
    private int _lines = 5;
    private float _time;
    private float _leverT = 99f;
    private float _winT = 99f;
    private bool _spunHere;
    private float _tickTimer;
    private float _coinTickTimer;

    public SlotScreen(SlotMachine machine, Wallet wallet, CasinoPainter paint, CasinoText text, IReadOnlyList<int> coins, ISfxSink? sfx = null)
    {
        _machine = machine;
        _wallet = wallet;
        _paint = paint;
        _text = text;
        _sfx = sfx;
        _chrome = new CasinoChrome(paint, text, coins);
        _panels = new SlotPanels(paint, text);
        for (var r = 0; r < SlotReels.Count; r++)
            _reels[r] = new SlotReelSpin(SlotReels.StripLength(r), machine.Stops[r]);
        _round = machine.Round;
    }

    private int Coin => _chrome.Chips[Math.Clamp(_chrome.SelectedChip, 0, _chrome.Chips.Count - 1)];
    private bool Spinning => _reels.Any(r => !r.Landed);
    private bool ShowWin => _machine.Phase == SlotPhase.Settled && !Spinning && _winT >= 0f;

    /// <summary>Every reel has landed, so the spin's result can be announced.</summary>
    public bool ResultShown => _machine.Phase == SlotPhase.Settled && !Spinning;
    private bool HasWin => ShowWin && _machine.Wins.Count > 0;

    private bool Jackpot => _machine.Wins.Any(w => w.Symbol == SlotSymbol.Seven && w.Count == 3);

    private bool BigWin => Jackpot || _machine.LastPayout >= _machine.Bet * 15;

    /// <summary>Seconds the win counter takes to roll up to the payout.</summary>
    private float CountTime =>
        _machine.Bet <= 0 ? 0.5f : Math.Clamp(0.5f + _machine.LastPayout / (float)_machine.Bet * 0.06f, 0.5f, 3f);

    private int ShownWin =>
        !ShowWin ? 0 : (int)MathF.Round(_machine.LastPayout * Math.Clamp(_winT / CountTime, 0f, 1f));

    public void Open()
    {
        _round = _machine.Round;
        Snap();
        _sfx?.Play(WorldSfx.UiOpen);
    }

    /// <summary>Finish every animation (reopening the machine, screenshot harness).</summary>
    public void Snap()
    {
        for (var r = 0; r < SlotReels.Count; r++)
            _reels[r].Snap(_machine.Stops[r]);
        _leverT = 99f;
        _winT = 99f;
        _shower.Clear();
    }

    /// <summary>Screenshot harness: freeze the current spin with reels still turning.</summary>
    public void DebugMidSpin()
    {
        for (var r = 0; r < SlotReels.Count; r++)
            _reels[r].SnapToCruise(0.5f);
        _reels[0].Snap(_machine.Stops[0]);
        _leverT = 0.2f;
    }

    /// <summary>Screenshot harness: land the reels and run the win presentation for <paramref name="seconds"/>.</summary>
    public void DebugLandAndPlay(float seconds)
    {
        for (var r = 0; r < SlotReels.Count; r++)
            _reels[r].Snap(_machine.Stops[r]);
        _leverT = 99f;
        _winT = -1f;
        var idle = PlayerIntent.None(0);
        for (var t = 0f; t < seconds; t += 1f / 60f)
            Update(idle, 1f / 60f);
    }

    public void DebugSetBet(int coinIndex, int lines)
    {
        _chrome.SelectedChip = coinIndex;
        _lines = lines;
    }

    /// <summary>Returns false when the player leaves the machine.</summary>
    public bool Update(in PlayerIntent intent, float dt)
    {
        _chrome.Update(intent, dt);
        Animate(dt);

        if (intent.Cancel || _chrome.LeaveClicked(intent))
        {
            Snap();
            _sfx?.Play(WorldSfx.UiClose);
            return false;
        }

        var action = _chrome.ClickedButton(intent, _buttons);
        var leverClicked = intent.Click && LeverHitRect().Contains((int)intent.PointerX, (int)intent.PointerY);

        if (!Spinning)
        {
            var chip = _chrome.ClickedChip(intent);
            if (chip < 0 && intent.WeaponSlot >= 1 && intent.WeaponSlot <= _chrome.Chips.Count)
                chip = intent.WeaponSlot - 1;
            if (chip >= 0 && chip != _chrome.SelectedChip)
            {
                _chrome.SelectedChip = chip;
                _sfx?.Play(ActivitySfx.CasinoChip, 0.85f);
            }

            var prevLines = _lines;
            if (intent.NavY != 0)
                _lines = SlotReels.StepLines(_lines, -intent.NavY);
            else if (action == "lines")
                _lines = SlotReels.StepLines(_lines, 1);
            if (_lines != prevLines)
                _sfx?.Play(WorldSfx.UiClick);

            if (intent.DecorRotate || action == "max")
                MaxBet();
        }

        if (intent.Confirm || action is "spin" or "stop" || leverClicked)
        {
            if (Spinning)
                Slam();
            else
                Spin();
        }

        // Start the reels the same frame the machine takes the bet, so no result shows early.
        if (_machine.Round != _round)
        {
            _round = _machine.Round;
            StartReels();
        }

        _buttons = BuildButtons();
        return true;
    }

    private void Spin()
    {
        switch (_machine.Validate(_wallet, Coin, _lines))
        {
            case SlotSpinError.NoMoney:
                _chrome.Flash("no_money");
                _sfx?.Play(WorldSfx.UiError);
                return;
            case SlotSpinError.BelowMin:
                _chrome.Flash("min_bet", _machine.MinBet);
                _sfx?.Play(WorldSfx.UiError);
                return;
            case SlotSpinError.AboveMax:
                _chrome.Flash("max_bet", _machine.MaxBet);
                _sfx?.Play(WorldSfx.UiError);
                return;
            case SlotSpinError.InvalidBet:
                _sfx?.Play(WorldSfx.UiError);
                return;
        }

        _machine.TrySpin(_wallet, Coin, _lines);
    }

    /// <summary>All five lines and the biggest coin the limit and the bank allow.</summary>
    private void MaxBet()
    {
        var lines = SlotReels.LineChoices[^1];
        var best = -1;
        for (var i = 0; i < _chrome.Chips.Count; i++)
        {
            var bet = _chrome.Chips[i] * lines;
            if (bet <= _machine.MaxBet && bet <= _wallet.Balance)
                best = i;
        }

        _lines = lines;
        if (best >= 0)
        {
            _chrome.SelectedChip = best;
            _sfx?.Play(ActivitySfx.CasinoChip);
        }
        else
        {
            _chrome.Flash("no_money");
            _sfx?.Play(WorldSfx.UiError);
        }
    }

    private void StartReels()
    {
        for (var r = 0; r < SlotReels.Count; r++)
            _reels[r].Start(_machine.Stops[r], FirstStop + r * StopGap);
        _leverT = 0f;
        _winT = -1f;
        _tickTimer = 0f;
        _coinTickTimer = 0f;
        _shower.Clear();
        _spunHere = true;
        _sfx?.Play(ActivitySfx.SlotLever);
    }

    /// <summary>Second press while spinning: stop the reels in quick succession.</summary>
    private void Slam()
    {
        for (var r = 0; r < SlotReels.Count; r++)
            _reels[r].Hurry(0.12f + r * 0.1f);
        _sfx?.Play(WorldSfx.UiClick);
    }

    private List<CasinoButton> BuildButtons()
    {
        var idle = !Spinning;
        var spin = Spinning
            ? ("stop", "sl_stop", "Space", true)
            : ("spin", "sl_spin", "Space", true);
        return CasinoChrome.Row(
            ("lines", "sl_lines", "W/S", idle),
            ("max", "sl_max", "R", idle),
            spin);
    }

    // ---------------- Animation ----------------

    private void Animate(float dt)
    {
        _time += dt;
        _leverT += dt;
        var anySpinning = false;
        for (var r = 0; r < _reels.Length; r++)
        {
            var wasLanded = _reels[r].Landed;
            _reels[r].Update(dt);
            if (!wasLanded && _reels[r].Landed)
                _sfx?.Play(ActivitySfx.SlotStop, pitch: (r - 1) * 0.06f);
            if (!_reels[r].Landed)
                anySpinning = true;
        }

        if (anySpinning)
        {
            _tickTimer -= dt;
            if (_tickTimer <= 0f)
            {
                _tickTimer = 0.085f;
                _sfx?.Play(ActivitySfx.SlotTick);
            }
        }

        if (_winT < 0f && !Spinning && _machine.Phase == SlotPhase.Settled)
        {
            _winT = 0f;
            _coinTickTimer = 0f;
            if (_machine.LastPayout > 0)
            {
                _sfx?.Play(BigWin ? ActivitySfx.CasinoBigWin : ActivitySfx.CasinoWin);
                if (BigWin)
                    _shower.Burst(Jackpot ? 3f : 1.6f, Jackpot ? 45f : 28f, _machine.Round);
            }
        }
        else if (_winT >= 0f)
        {
            _winT += dt;
            if (HasWin && _winT < CountTime)
            {
                _coinTickTimer -= dt;
                if (_coinTickTimer <= 0f)
                {
                    _coinTickTimer = 0.075f;
                    var prog = Math.Clamp(_winT / CountTime, 0f, 1f);
                    _sfx?.Play(ActivitySfx.SlotCoinTick, pitch: prog * 0.22f);
                }
            }
        }

        _shower.Update(dt);
    }

    /// <summary>Wins being highlighted right now: all of them first, then one line at a time.</summary>
    private IReadOnlyList<SlotLineWin> HighlightedWins()
    {
        if (!HasWin)
            return Array.Empty<SlotLineWin>();
        var wins = _machine.Wins;
        if (wins.Count == 1 || _winT < AllWinsTime)
            return wins;
        var i = (int)((_winT - AllWinsTime) / PerLineTime) % wins.Count;
        return new[] { wins[i] };
    }

    private bool BlinkOn => !HasWin || _winT >= AllWinsTime || ((int)(_winT * 6f) & 1) == 0;

    private int DisplayBalance() =>
        _wallet.Balance - (_machine.Phase == SlotPhase.Settled ? _machine.LastPayout - ShownWin : 0);

    private float LeverPull()
    {
        if (_leverT >= LeverTime)
            return 0f;
        var down = 0.16f;
        if (_leverT < down)
        {
            var u = _leverT / down;
            return u * u;
        }

        var back = (_leverT - down) / (LeverTime - down);
        return 1f - (1f - (1f - back) * (1f - back));
    }

    private int KnobY => (int)MathF.Round(MathHelper.Lerp(LeverRestY, LeverPulledY, LeverPull()));

    private Rectangle LeverHitRect() => new(SlotCabinetBackdrop.LeverX - 9, KnobY - 3, 18, 18);

    // ---------------- Drawing: pixels ----------------

    public void DrawPixels(SpriteBatch sb)
    {
        var bg = _paint.Sprites.GetCanvas("casino_slot_cabinet", SlotCabinetBackdrop.W, SlotCabinetBackdrop.H);
        if (!_backdropBuilt)
        {
            bg.SetData(SlotCabinetBackdrop.Build());
            _backdropBuilt = true;
        }

        sb.Draw(bg, Vector2.Zero, Color.White);
        DrawBulbs(sb);
        DrawReels(sb);
        DrawLineTabs(sb);
        DrawWinLines(sb);
        DrawLever(sb);

        var lit = HighlightedWins().Select(w => (w.Symbol, w.Count)).ToHashSet();
        _panels.DrawPixels(sb, _lines, lit, BlinkOn);
        _shower.Draw(sb, _paint);

        if (BigBannerVisible)
            _paint.Panel(sb, BigBannerRect, Jackpot ? Palette.Named("lamplight") : Palette.Gold, 0.9f);

        _chrome.DrawPixels(sb, _buttons, chipsEnabled: !Spinning);
    }

    private static readonly Rectangle BigBannerRect = new(178, 74, 124, 44);

    private bool BigBannerVisible => HasWin && BigWin && _winT < 2.6f;

    private void DrawBulbs(SpriteBatch sb)
    {
        var m = SlotCabinetBackdrop.Marquee;
        var celebrating = HasWin && _winT < 6f;
        var step = celebrating ? (int)(_time * (BigWin ? 16f : 10f)) : (int)(_time * 4f);
        var i = 0;
        foreach (var (x, y) in BulbPositions(m))
        {
            bool lit;
            Color color;
            if (celebrating)
            {
                lit = ((i + step) & 1) == 0;
                color = BigWin && ((i / 2 + step / 3) & 1) == 0 ? Palette.Named("neonpink") : Palette.Named("lamplight");
            }
            else
            {
                lit = (i + step) % 4 != 0;
                color = Palette.Named("lamplight");
            }

            if (lit)
            {
                _paint.Rect(sb, x - 2, y - 1, 5, 3, color * 0.35f);
                _paint.Rect(sb, x - 1, y - 2, 3, 5, color * 0.35f);
                _paint.Rect(sb, x - 1, y - 1, 3, 3, color);
                _paint.Rect(sb, x - 1, y - 1, 1, 1, Palette.Named("white"));
            }
            else
            {
                _paint.Rect(sb, x - 1, y - 1, 3, 3, Palette.Named("brassdark"));
                _paint.Rect(sb, x - 1, y - 1, 1, 1, Palette.Named("umber"));
            }

            i++;
        }
    }

    private static IEnumerable<(int X, int Y)> BulbPositions(Rectangle m)
    {
        const int gap = 8;
        var left = m.X + 1;
        var right = m.Right - 2;
        var top = m.Y + 1;
        var bottom = m.Bottom - 2;
        for (var x = left + 4; x <= right - 4; x += gap)
            yield return (x, top);
        for (var y = top + gap; y <= bottom - 4; y += gap)
            yield return (right, y);
        for (var x = right - 4; x >= left + 4; x -= gap)
            yield return (x, bottom);
        for (var y = bottom - gap; y >= top + 4; y -= gap)
            yield return (left, y);
    }

    private void DrawReels(SpriteBatch sb)
    {
        var top = SlotCabinetBackdrop.WindowTop;
        var bottom = SlotCabinetBackdrop.WindowBottom;
        var rowH = SlotCabinetBackdrop.RowH;
        var mid = SlotCabinetBackdrop.RowCenter(0);
        for (var r = 0; r < SlotReels.Count; r++)
        {
            var reel = _reels[r];
            var len = SlotReels.StripLength(r);
            var pos = reel.Position;
            var baseIndex = (int)MathF.Floor(pos);
            var frac = pos - baseIndex;
            var blur = reel.Velocity / SlotReelSpin.Speed;
            var cx = SlotCabinetBackdrop.ReelCenter(r);
            for (var k = -3; k <= 3; k++)
            {
                var symbol = SlotReels.SymbolAt(r, ((baseIndex % len) + len) % len, k);
                var cy = mid + (k - frac) * rowH;
                var y = (int)MathF.Round(cy) - 12;
                var id = SlotPanels.SymbolSprite(symbol);
                if (blur > 0.35f)
                {
                    // Smear trailing above the symbol (the reel moves downward).
                    Clipped(sb, id, cx - 13, y - 7, top, bottom, 0.22f * blur);
                    Clipped(sb, id, cx - 13, y - 4, top, bottom, 0.35f * blur);
                }

                Clipped(sb, id, cx - 13, y, top, bottom, blur > 0.35f ? 0.8f : 1f);
            }

            // Drum curvature: darken toward the top and bottom of the window.
            for (var d = 0; d < 12; d++)
            {
                var a = (12 - d) / 12f;
                a = a * a * 0.6f;
                _paint.Rect(sb, SlotCabinetBackdrop.ReelX[r], top + d, SlotCabinetBackdrop.ReelW, 1, Palette.Black * a);
                _paint.Rect(sb, SlotCabinetBackdrop.ReelX[r], bottom - 1 - d, SlotCabinetBackdrop.ReelW, 1, Palette.Black * a);
            }
        }

        // Glass glint across the window.
        _paint.Rect(sb, SlotCabinetBackdrop.ReelX[0], top + 3, SlotCabinetBackdrop.ReelX[2] + SlotCabinetBackdrop.ReelW - SlotCabinetBackdrop.ReelX[0], 1, Color.White * 0.12f);
    }

    /// <summary>Draws a sprite clipped vertically to [top, bottom).</summary>
    private void Clipped(SpriteBatch sb, string id, int x, int y, int top, int bottom, float alpha)
    {
        var tex = _paint.Sprites.Get(id);
        var y0 = Math.Max(y, top);
        var y1 = Math.Min(y + tex.Height, bottom);
        if (y1 <= y0)
            return;
        var src = new Rectangle(0, y0 - y, tex.Width, y1 - y0);
        sb.Draw(tex, new Vector2(x, y0), src, Color.White * alpha);
    }

    /// <summary>Tab rectangles beside the window where each payline enters and leaves.</summary>
    private static (Rectangle Left, Rectangle Right) TabRects(int line)
    {
        var leftRow = SlotReels.RowOf(line, 0);
        var rightRow = SlotReels.RowOf(line, SlotReels.Count - 1);
        var diagonal = leftRow != rightRow;
        // Diagonals sit at the window corners so they do not hide the straight lines' tabs.
        var ly = diagonal ? (leftRow < 0 ? SlotCabinetBackdrop.WindowTop - 2 : SlotCabinetBackdrop.WindowBottom + 1) : SlotCabinetBackdrop.RowCenter(leftRow);
        var ry = diagonal ? (rightRow < 0 ? SlotCabinetBackdrop.WindowTop - 2 : SlotCabinetBackdrop.WindowBottom + 1) : SlotCabinetBackdrop.RowCenter(rightRow);
        var b = SlotCabinetBackdrop.Bezel;
        return (new Rectangle(b.X - 13, ly - 5, 12, 10), new Rectangle(b.Right + 1, ry - 5, 12, 10));
    }

    private void DrawLineTabs(SpriteBatch sb)
    {
        var lit = HighlightedWins().Select(w => w.Line).ToHashSet();
        for (var line = 0; line < SlotReels.LineCount; line++)
        {
            var on = line < _lines;
            var (l, r) = TabRects(line);
            var flash = lit.Contains(line) && !BlinkOn;
            _panels.Tab(sb, l, line, on && !flash);
            _panels.Tab(sb, r, line, on && !flash);
        }
    }

    private void DrawWinLines(SpriteBatch sb)
    {
        if (!HasWin || !BlinkOn)
            return;

        foreach (var win in HighlightedWins())
        {
            var color = SlotPanels.LineColor(win.Line);
            var (tl, tr) = TabRects(win.Line);
            var pts = new List<Vector2> { new(tl.Right, tl.Center.Y) };
            for (var r = 0; r < SlotReels.Count; r++)
                pts.Add(new Vector2(SlotCabinetBackdrop.ReelCenter(r), SlotCabinetBackdrop.RowCenter(SlotReels.RowOf(win.Line, r))));
            pts.Add(new Vector2(tr.X - 1, tr.Center.Y));
            _panels.Polyline(sb, pts, color, 2, outline: true);

            // Frame the matching symbols.
            var pulse = 0.65f + 0.35f * MathF.Sin(_time * 9f);
            for (var r = 0; r < win.Count; r++)
            {
                var cell = new Rectangle(
                    SlotCabinetBackdrop.ReelX[r] + 2,
                    SlotCabinetBackdrop.RowCenter(SlotReels.RowOf(win.Line, r)) - SlotCabinetBackdrop.RowH / 2 + 1,
                    SlotCabinetBackdrop.ReelW - 4,
                    SlotCabinetBackdrop.RowH - 2);
                _paint.Outline(sb, cell, Palette.Named("void"), 1);
                _paint.Outline(sb, new Rectangle(cell.X + 1, cell.Y + 1, cell.Width - 2, cell.Height - 2), color * pulse, 2);
            }
        }
    }

    private void DrawLever(SpriteBatch sb)
    {
        var x = SlotCabinetBackdrop.LeverX;
        var mount = SlotCabinetBackdrop.LeverMount;
        var knobY = KnobY;
        var shaftTop = knobY + 8;
        var shaftBottom = mount.Y + mount.Height / 2;
        if (shaftBottom > shaftTop)
        {
            _paint.Rect(sb, x - 1, shaftTop, 3, shaftBottom - shaftTop, Palette.Named("steel"));
            _paint.Rect(sb, x - 1, shaftTop, 1, shaftBottom - shaftTop, Palette.Named("steelight"));
            _paint.Rect(sb, x + 1, shaftTop, 1, shaftBottom - shaftTop, Palette.Named("steeldark"));
        }

        // Pivot collar.
        _paint.Rect(sb, x - 3, shaftBottom - 2, 7, 4, Palette.Named("chrome"));
        _paint.Rect(sb, x - 3, shaftBottom + 1, 7, 1, Palette.Named("steeldark"));
        _paint.Sprite(sb, "casino_slot_knob", x - 6, knobY);
        if (_chrome.Hover(LeverHitRect()) && !Spinning)
            _paint.Outline(sb, new Rectangle(x - 8, knobY - 2, 16, 16), Palette.Named("lamplight") * 0.6f);
    }

    // ---------------- Drawing: text ----------------

    public void DrawText(in UiText t)
    {
        var m = SlotCabinetBackdrop.Marquee;
        t.Draw(_text.En("sl_title"), m.Center.X, m.Y + 7, 15f, Palette.Gold, TextAlign.Center);
        t.Draw(_text.En("sl_subtitle"), m.Center.X, m.Y + 26, 5.5f, Palette.Named("peach"), TextAlign.Center);

        DrawLed(t);
        DrawMessage(t);
        _panels.DrawText(t, _lines, Coin);

        for (var line = 0; line < SlotReels.LineCount; line++)
        {
            var on = line < _lines;
            var (l, r) = TabRects(line);
            var ink = on ? Palette.Named("ink") : Palette.Fog;
            t.Draw((line + 1).ToString(), l.Center.X, l.Y + 1.5f, 6f, ink, TextAlign.Center, shadow: false);
            t.Draw((line + 1).ToString(), r.Center.X, r.Y + 1.5f, 6f, ink, TextAlign.Center, shadow: false);
        }

        if (BigBannerVisible)
        {
            var r = BigBannerRect;
            var pop = 1f + 0.08f * MathF.Sin(_time * 10f);
            var color = Jackpot ? Palette.Named("lamplight") : Palette.Gold;
            t.Draw(_text.En(Jackpot ? "sl_jackpot" : "sl_big_win"), r.Center.X, r.Y + 6, 15f * pop, color, TextAlign.Center);
            t.Draw($"$ {ShownWin}", r.Center.X, r.Y + 27, 9f, Palette.Paper, TextAlign.Center);
        }

        _chrome.DrawText(t, _buttons, DisplayBalance(), !Spinning);
        var hint = Spinning ? "sl_hint_spin" : "sl_hint_idle";
        t.Draw(_text.En(hint), 240, 230, 5f, Palette.Named("mint"), TextAlign.Center);
    }

    private void DrawLed(in UiText t)
    {
        var r = SlotCabinetBackdrop.Led;
        var led = Palette.Named("signalred");
        var cells = new[]
        {
            (r.X, 44, "sl_lines", _lines.ToString()),
            (r.X + 45, 47, "sl_bet", $"$ {Coin * _lines}"),
            (r.X + 93, 51, "sl_win", ShownWin > 0 ? $"$ {ShownWin}" : "—")
        };
        foreach (var (x, w, label, value) in cells)
        {
            t.Draw(_text.En(label), x + w / 2f, r.Y + 1.5f, 4.5f, Palette.Named("tan"), TextAlign.Center, shadow: false);
            var color = label == "sl_win" && ShownWin > 0 ? Palette.Named("lamplight") : led;
            t.Draw(value, x + w / 2f, r.Y + 8f, 9f, color, TextAlign.Center, shadow: false);
        }
    }

    private void DrawMessage(in UiText t)
    {
        var b = SlotCabinetBackdrop.Belly;
        string text;
        Color color;
        if (Spinning)
        {
            text = _text.En("sl_good_luck");
            color = Palette.Named("peach");
        }
        else if (!_spunHere || _machine.Phase != SlotPhase.Settled)
        {
            text = _text.En("sl_tagline");
            color = Palette.Named("peach");
        }
        else if (HasWin)
        {
            var shown = HighlightedWins();
            if (shown.Count == 1)
            {
                var w = shown[0];
                text = _text.EnFormat("sl_win_one", _text.En(SlotLabels.ComboTextId(w.Symbol, w.Count)), w.Line + 1, w.Payout);
            }
            else
            {
                text = _text.EnFormat("sl_win_many", shown.Count, _machine.LastPayout);
            }

            color = Palette.Gold;
        }
        else
        {
            text = _text.En("sl_no_win");
            color = Palette.Fog;
        }

        t.Draw(text, b.Center.X, b.Y + 8, 7f, color, TextAlign.Center);
    }
}
