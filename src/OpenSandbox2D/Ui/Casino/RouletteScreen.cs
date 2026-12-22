using OpenSandbox2D.Audio;
using OpenSandbox2D.Casino;
using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Casino;

/// <summary>
/// Full-screen European roulette: spinning wheel (ball lands on the result the table already
/// decided) and a clickable betting layout. Rules live in <see cref="RouletteTable"/>.
/// </summary>
public sealed class RouletteScreen
{
    private const float SpinTime = 5.4f;
    private const float IdleWheelSpeed = 0.22f;
    private const int WheelX = 8;
    private const int WheelY = 40;
    private const int BoardX = 170;
    private const int BoardY = 48;

    private readonly RouletteTable _table;
    private readonly Wallet _wallet;
    private readonly CasinoPainter _paint;
    private readonly CasinoText _text;
    private readonly CasinoChrome _chrome;
    private readonly ISfxSink? _sfx;
    private readonly RouletteBoardLayout _layout = new();
    private readonly RouletteWheelRaster _wheel = new(150);
    private readonly int[] _bets;
    private readonly List<(int Spot, int Amount)> _undo = new();
    private readonly List<(int Spot, int Amount)> _lastBets = new();
    private List<CasinoButton> _buttons = new();
    private bool _feltBuilt;
    private int _round;
    private int _cursor;
    private int _hover = -1;
    private float _wheelAngle;
    private float _spinT = 99f;
    private float _settleT = 99f;
    private float _blink;
    // Spin plan.
    private float _w0;
    private float _wSpan;
    private float _b0;
    private float _bTravel;
    private float _ballAngle;
    private float _ballRadius = RouletteWheelRaster.PocketRadius;
    private int _lastTickBucket;
    private bool _dropPlayed = true;

    public RouletteScreen(RouletteTable table, Wallet wallet, CasinoPainter paint, CasinoText text, IReadOnlyList<int> chips, ISfxSink? sfx = null)
    {
        _table = table;
        _wallet = wallet;
        _paint = paint;
        _text = text;
        _sfx = sfx;
        _chrome = new CasinoChrome(paint, text, chips);
        _bets = new int[_layout.Spots.Count];
        _cursor = _layout.Spots.ToList().FindIndex(s => s.Kind == RouletteBetKind.Red);
        _round = table.Round;
    }

    private bool Spinning => _spinT < SpinTime;
    private bool ShowResult => _table.Phase == RoulettePhase.Settled && !Spinning;

    /// <summary>The ball has landed, so the round's result can be announced.</summary>
    public bool ResultShown => ShowResult;
    private int TotalBet => _bets.Sum();

    public void Open()
    {
        _round = _table.Round;
        Snap();
        _sfx?.Play(WorldSfx.UiOpen);
    }

    public void Snap()
    {
        _spinT = 99f;
        _settleT = 99f;
        _dropPlayed = true;
    }

    /// <summary>Jump into the middle of the current spin (screenshot harness).</summary>
    public void SnapToSpinProgress(float fraction) => _spinT = SpinTime * Math.Clamp(fraction, 0f, 0.99f);

    /// <summary>Places a chip as if clicked (screenshot harness / tests of the screen).</summary>
    public void DebugPlace(RouletteBetKind kind, int number, int chipIndex)
    {
        var spot = kind == RouletteBetKind.Straight
            ? _layout.IndexOfStraight(number)
            : _layout.Spots.ToList().FindIndex(s => s.Kind == kind);
        _chrome.SelectedChip = chipIndex;
        if (spot >= 0)
            Place(spot);
    }

    public void DebugSpin() => Spin();

    /// <summary>Returns false when the player leaves the table.</summary>
    public bool Update(in PlayerIntent intent, float dt)
    {
        _chrome.Update(intent, dt);
        Animate(dt);

        if (intent.Cancel || _chrome.LeaveClicked(intent))
        {
            if (!Spinning)
            {
                _sfx?.Play(WorldSfx.UiClose);
                return false;
            }
        }

        _hover = -1;
        if (intent.PointerActive)
        {
            _hover = _layout.HitTest((int)intent.PointerX - BoardX, (int)intent.PointerY - BoardY);
            if (_hover >= 0)
                _cursor = _hover;
        }

        if (intent.NavX != 0 || intent.NavY != 0)
        {
            var next = _layout.Neighbor(_cursor, intent.NavX, intent.NavY);
            if (next != _cursor)
                _sfx?.Play(WorldSfx.UiMove);
            _cursor = next;
        }

        var prevChip = _chrome.SelectedChip;
        if (intent.WeaponSlot >= 1 && intent.WeaponSlot <= _chrome.Chips.Count)
            _chrome.SelectedChip = intent.WeaponSlot - 1;
        var chip = _chrome.ClickedChip(intent);
        if (chip >= 0)
            _chrome.SelectedChip = chip;
        if (_chrome.SelectedChip != prevChip)
            _sfx?.Play(WorldSfx.UiClick, 0.8f);

        var action = _chrome.ClickedButton(intent, _buttons);
        var clickedSpot = intent.Click && _hover >= 0 ? _hover : -1;

        if (Spinning)
        {
            _buttons = BuildButtons();
            return true;
        }

        if (ShowResult)
        {
            if (intent.Confirm || action == "next" || clickedSpot >= 0 || intent.DecorRotate)
            {
                ClearForNextRound();
                if (clickedSpot >= 0)
                    Place(clickedSpot);
            }
        }
        else
        {
            if (clickedSpot >= 0)
                Place(clickedSpot);
            else if (intent.Confirm)
                Place(_cursor);
            else if (intent.Undo)
                UndoLast();
            else if (intent.DecorRemove || action == "clear")
                ClearBets();
            else if (intent.Hit || action == "rebet")
                Rebet();
            else if (intent.DecorRotate || action == "spin")
                Spin();
        }

        // Start the wheel the same frame the bet is taken, so the result never flashes early.
        if (_table.Round != _round)
        {
            _round = _table.Round;
            StartSpin();
        }

        _buttons = BuildButtons();
        return true;
    }

    private void Place(int spot)
    {
        if (spot < 0 || spot >= _bets.Length)
            return;
        var value = _chrome.Chips[Math.Clamp(_chrome.SelectedChip, 0, _chrome.Chips.Count - 1)];
        if (TotalBet + value > _table.MaxBet)
        {
            _chrome.Flash("max_bet", _table.MaxBet);
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        if (TotalBet + value > _wallet.Balance)
        {
            _chrome.Flash("no_money");
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        _bets[spot] += value;
        _undo.Add((spot, value));
        _sfx?.Play(ActivitySfx.CasinoChip);
    }

    private void UndoLast()
    {
        if (_undo.Count == 0)
            return;
        var (spot, amount) = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _bets[spot] = Math.Max(0, _bets[spot] - amount);
        _sfx?.Play(ActivitySfx.CasinoChipClear);
    }

    private void ClearBets()
    {
        if (_undo.Count > 0)
            _sfx?.Play(ActivitySfx.CasinoChipClear);
        Array.Clear(_bets);
        _undo.Clear();
    }

    private void Rebet()
    {
        if (TotalBet > 0 || _lastBets.Count == 0)
            return;
        var total = _lastBets.Sum(b => b.Amount);
        if (total > _wallet.Balance)
        {
            _chrome.Flash("no_money");
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        foreach (var (spot, amount) in _lastBets)
        {
            _bets[spot] += amount;
            _undo.Add((spot, amount));
        }

        _sfx?.Play(ActivitySfx.CasinoChip);
    }

    private void Spin()
    {
        var wagers = new List<RouletteWager>();
        for (var i = 0; i < _bets.Length; i++)
        {
            if (_bets[i] <= 0)
                continue;
            var s = _layout.Spots[i];
            wagers.Add(new RouletteWager(s.Kind, s.Number, _bets[i]));
        }

        if (wagers.Count == 0)
        {
            _chrome.Flash("place_bet");
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        if (TotalBet < _table.MinBet)
        {
            _chrome.Flash("min_bet", _table.MinBet);
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        if (!_table.TrySpin(_wallet, wagers))
        {
            _chrome.Flash("no_money");
            _sfx?.Play(WorldSfx.UiError);
        }
    }

    private void ClearForNextRound()
    {
        _table.Acknowledge();
        _lastBets.Clear();
        for (var i = 0; i < _bets.Length; i++)
        {
            if (_bets[i] > 0)
                _lastBets.Add((i, _bets[i]));
        }

        ClearBets();
    }

    private List<CasinoButton> BuildButtons()
    {
        if (Spinning)
            return CasinoChrome.Row(("clear", "clear", "X", false), ("rebet", "rebet", "H", false), ("spin", "spin", "R", false));
        if (ShowResult)
            return CasinoChrome.Row(("next", "next", "Space", true));
        return CasinoChrome.Row(
            ("clear", "clear", "X", TotalBet > 0),
            ("rebet", "rebet", "H", TotalBet == 0 && _lastBets.Count > 0),
            ("spin", "spin", "R", TotalBet > 0));
    }

    // ---------------- Wheel animation ----------------

    private void Animate(float dt)
    {
        _blink += dt;
        if (_table.Round != _round)
        {
            _round = _table.Round;
            StartSpin();
        }

        if (Spinning)
        {
            _spinT += dt;
            var u = Math.Clamp(_spinT / SpinTime, 0f, 1f);
            _wheelAngle = _w0 + _wSpan * (1f - (1f - u) * (1f - u));
            var pocket = _wheelAngle + RouletteWheelRaster.PocketCenterAngle(_table.LastNumber);
            var free = _b0 - _bTravel * (1f - (1f - u) * (1f - u) * (1f - u));
            var lockIn = SmoothStep((u - 0.8f) / 0.17f);
            // Near the end the ball eases into its pocket and then rides with the wheel.
            _ballAngle = free + (pocket + NearestTurn(free, pocket) - free) * lockIn;

            // Tick against the wheel frets while the ball is still free-rolling / bouncing.
            if (u < 0.84f)
            {
                var rel = (_ballAngle - _wheelAngle) / (MathF.Tau / 18f);
                var bucket = (int)MathF.Floor(rel);
                if (bucket != _lastTickBucket)
                {
                    _lastTickBucket = bucket;
                    var bounce = u >= 0.58f;
                    _sfx?.Play(ActivitySfx.RouletteTick, bounce ? 0.9f : 0.55f, pitch: bounce ? -0.1f : 0.08f);
                }
            }
            else if (!_dropPlayed)
            {
                _dropPlayed = true;
                _sfx?.Play(ActivitySfx.RouletteDrop);
            }

            if (u < 0.58f)
                _ballRadius = RouletteWheelRaster.TrackRadius;
            else if (u < 0.84f)
            {
                var e = (u - 0.58f) / 0.26f;
                _ballRadius = MathHelper.Lerp(RouletteWheelRaster.TrackRadius, RouletteWheelRaster.PocketRadius, e) +
                              0.07f * MathF.Abs(MathF.Sin(e * MathF.PI * 3f)) * (1f - e);
            }
            else
                _ballRadius = RouletteWheelRaster.PocketRadius;

            if (!Spinning)
            {
                _settleT = 0f;
                if (_table.LastPayout > 0)
                    _sfx?.Play(_table.LastPayout >= _table.Bet * 6 ? ActivitySfx.CasinoBigWin : ActivitySfx.CasinoWin);
                else
                    _sfx?.Play(ActivitySfx.CasinoLose);
            }
        }
        else
        {
            _wheelAngle += IdleWheelSpeed * dt;
            if (_table.LastNumber >= 0)
            {
                _ballAngle = _wheelAngle + RouletteWheelRaster.PocketCenterAngle(_table.LastNumber);
                _ballRadius = RouletteWheelRaster.PocketRadius;
            }

            _settleT += dt;
        }
    }

    private void StartSpin()
    {
        _spinT = 0f;
        _w0 = _wheelAngle;
        _wSpan = MathF.Tau * 1.4f;
        var wheelEnd = _w0 + _wSpan;
        var pocketEnd = wheelEnd + RouletteWheelRaster.PocketCenterAngle(_table.LastNumber);
        _b0 = _table.History.Count > 1 ? _ballAngle : -MathF.PI / 2f;
        var diff = (_b0 - pocketEnd) % MathF.Tau;
        if (diff < 0)
            diff += MathF.Tau;
        _bTravel = diff + MathF.Tau * 4f;
        _lastTickBucket = (int)MathF.Floor((_b0 - _w0) / (MathF.Tau / 18f));
        _dropPlayed = false;
        _sfx?.Play(ActivitySfx.RouletteSpin);
    }

    /// <summary>Multiple of 2π that brings <paramref name="target"/> closest to <paramref name="from"/>.</summary>
    private static float NearestTurn(float from, float target) =>
        MathF.Round((from - target) / MathF.Tau) * MathF.Tau;

    private static float SmoothStep(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    private int DisplayBalance()
    {
        if (_table.Phase == RoulettePhase.Settled && Spinning)
            return _wallet.Balance - _table.LastPayout;
        return _wallet.Balance - (_table.Phase == RoulettePhase.Betting ? TotalBet : 0);
    }

    // ---------------- Drawing: pixels ----------------

    public void DrawPixels(SpriteBatch sb)
    {
        var felt = _paint.Sprites.GetCanvas("casino_felt_roulette", FeltBackdrop.W, FeltBackdrop.H);
        if (!_feltBuilt)
        {
            felt.SetData(FeltBackdrop.Build(blackjack: false));
            _feltBuilt = true;
        }

        sb.Draw(felt, Vector2.Zero, Color.White);
        DrawWheel(sb);
        DrawBoard(sb);
        DrawHistory(sb);
        DrawResultBadge(sb);
        _chrome.DrawPixels(sb, _buttons, chipsEnabled: !Spinning);
    }

    private void DrawWheel(SpriteBatch sb)
    {
        // Soft elliptical shadow under the bowl, offset down-right.
        var shadow = Palette.Black * 0.28f;
        var scx = WheelX + _wheel.Width / 2 + 4;
        var scy = WheelY + _wheel.Height - 8;
        for (var dy = -6; dy <= 6; dy++)
        {
            var half = (int)(_wheel.Width / 2f * MathF.Sqrt(1f - dy * dy / 49f));
            _paint.Rect(sb, scx - half, scy + dy, half * 2, 1, shadow);
        }

        _wheel.Render(_wheelAngle);
        var tex = _paint.Sprites.GetCanvas("casino_roulette_wheel", _wheel.Width, _wheel.Height);
        tex.SetData(_wheel.Pixels);
        sb.Draw(tex, new Vector2(WheelX, WheelY), Color.White);

        if (_table.LastNumber < 0 && !Spinning)
            return;

        var p = _wheel.PointOnFace(_ballAngle, _ballRadius);
        var bx = WheelX + (int)MathF.Round(p.X) - 2;
        var by = WheelY + (int)MathF.Round(p.Y) - 2;
        _paint.Rect(sb, bx + 1, by + 3, 3, 1, Palette.Black * 0.45f);
        _paint.Sprite(sb, "casino_ball", bx, by);
    }

    private Rectangle SpotRect(int i)
    {
        var s = _layout.Spots[i];
        return new Rectangle(BoardX + s.X, BoardY + s.Y, s.W, s.H);
    }

    private void DrawBoard(SpriteBatch sb)
    {
        var gold = Palette.Gold;
        var winning = ShowResult ? _table.LastNumber : -1;
        var pulse = 0.5f + 0.5f * MathF.Sin(_blink * 7f);

        for (var i = 0; i < _layout.Spots.Count; i++)
        {
            var s = _layout.Spots[i];
            var r = SpotRect(i);
            if (s.Kind == RouletteBetKind.Straight)
            {
                var (fill, bevel) = RouletteWheel.ColorOf(s.Number) switch
                {
                    RouletteColor.Red => (Palette.Named("crimson"), Palette.Named("signalred")),
                    RouletteColor.Black => (Palette.Named("coal"), Palette.Named("graphite")),
                    _ => (Palette.Named("jade"), Palette.Named("mint"))
                };
                _paint.Rect(sb, r.X, r.Y, r.Width, r.Height, fill);
                _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, 1, bevel);
            }
            else if (s.Kind is RouletteBetKind.Red or RouletteBetKind.Black)
            {
                DrawDiamond(sb, r.Center.X, r.Center.Y, s.Kind == RouletteBetKind.Red);
            }

            if (winning >= 0 && s.Covers(winning))
            {
                var c = Palette.Named("lamplight");
                if (s.Kind == RouletteBetKind.Straight)
                    _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, c * (0.25f + 0.35f * pulse));
                else
                    _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, c * 0.18f);
            }
        }

        // Grid lines on top of the fills, then the outer frame.
        for (var i = 0; i < _layout.Spots.Count; i++)
            _paint.Outline(sb, Inflate(SpotRect(i)), gold);
        _paint.Outline(sb, new Rectangle(BoardX - 2, BoardY - 2, _layout.Width + 4, _layout.Height + 4), Palette.Named("golddark"), 2);

        // Cursor / hover highlight.
        var focus = _hover >= 0 ? _hover : _cursor;
        if (!Spinning && !ShowResult && focus >= 0)
        {
            var r = SpotRect(focus);
            _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, Palette.White * 0.18f);
            _paint.Outline(sb, Inflate(r), Palette.Named("lamplight"), 1);
            _paint.Outline(sb, new Rectangle(r.X - 1, r.Y - 1, r.Width + 3, r.Height + 3), Palette.Named("lamplight") * (0.4f + 0.4f * pulse));
        }

        if (winning >= 0)
        {
            var wi = _layout.IndexOfStraight(winning);
            var r = SpotRect(wi);
            _paint.Outline(sb, new Rectangle(r.X - 1, r.Y - 1, r.Width + 3, r.Height + 3), Palette.Named("lamplight"), 2);
        }

        DrawBetChips(sb, winning);
    }

    /// <summary>Where a spot's chip stack sits: low in narrow cells, at the right end of wide boxes.</summary>
    private (int Cx, int Bottom) ChipAnchor(int i)
    {
        var r = SpotRect(i);
        return r.Width < 30 ? (r.Center.X, r.Bottom - 1) : (r.Right - 9, r.Bottom - 2);
    }

    /// <summary>Spots share edges: draw each outline one pixel wider so lines meet.</summary>
    private static Rectangle Inflate(Rectangle r) => new(r.X, r.Y, r.Width + 1, r.Height + 1);

    private void DrawDiamond(SpriteBatch sb, int cx, int cy, bool red)
    {
        var fill = Palette.Named(red ? "crimson" : "coal");
        var edge = Palette.Named(red ? "signalred" : "graphite");
        for (var dy = -5; dy <= 5; dy++)
        {
            var half = (5 - Math.Abs(dy)) * 2;
            if (half <= 0)
                continue;
            _paint.Rect(sb, cx - half, cy + dy, half * 2, 1, fill);
            _paint.Rect(sb, cx - half, cy + dy, 1, 1, edge);
        }
    }

    private void DrawBetChips(SpriteBatch sb, int winning)
    {
        var fade = ShowResult ? 1f - Math.Clamp((_settleT - 0.7f) / 0.5f, 0f, 1f) : 1f;
        for (var i = 0; i < _bets.Length; i++)
        {
            if (_bets[i] <= 0)
                continue;
            var r = SpotRect(i);
            var stack = ChipStack.Split(_bets[i], _chrome.Chips);
            var won = winning >= 0 && _layout.Spots[i].Covers(winning);
            var alpha = winning >= 0 && !won ? fade : 1f;
            if (alpha <= 0f)
                continue;

            var (cx, bottom) = ChipAnchor(i);
            _paint.ChipStackAt(sb, stack, cx, bottom, alpha, maxVisible: 6);

            if (won)
            {
                var payout = RoulettePayout.ReturnOnWin(_bets[i], _layout.Spots[i].Kind) - _bets[i];
                var t = Math.Clamp((_settleT - 0.3f) / 0.45f, 0f, 1f);
                if (t > 0f)
                {
                    var e = 1f - (1f - t) * (1f - t);
                    var y = (int)MathHelper.Lerp(BoardY - 30, bottom, e);
                    _paint.ChipStackAt(sb, ChipStack.Split(payout, _chrome.Chips), r.Width < 30 ? cx + 8 : cx - 13, y, 1f, maxVisible: 6);
                }
            }
        }
    }

    private static Rectangle HistoryTile(int i) => new(BoardX + 60 + i * 20, 22, 18, 14);

    private void DrawHistory(SpriteBatch sb)
    {
        var history = _table.History;
        var count = Spinning ? history.Count - 1 : history.Count;
        var start = Spinning ? 1 : 0;
        for (var i = 0; i < Math.Min(count, 12); i++)
        {
            var n = history[start + i];
            var r = HistoryTile(i);
            var fill = RouletteWheel.ColorOf(n) switch
            {
                RouletteColor.Red => Palette.Named("crimson"),
                RouletteColor.Black => Palette.Named("coal"),
                _ => Palette.Named("jade")
            };
            _paint.Rect(sb, r.X, r.Y, r.Width, r.Height, fill);
            _paint.Outline(sb, r, i == 0 ? Palette.Named("lamplight") : Palette.Named("golddark"));
        }
    }

    private static readonly Rectangle BadgeRect = new(BoardX, 158, 70, 34);

    private void DrawResultBadge(SpriteBatch sb)
    {
        if (!ShowResult)
        {
            _paint.Panel(sb, new Rectangle(BoardX, 158, 300, 34), Palette.Named("golddark"), 0.55f);
            return;
        }

        var fill = RouletteWheel.ColorOf(_table.LastNumber) switch
        {
            RouletteColor.Red => Palette.Named("crimson"),
            RouletteColor.Black => Palette.Named("coal"),
            _ => Palette.Named("jade")
        };
        _paint.Rect(sb, BadgeRect.X, BadgeRect.Y, BadgeRect.Width, BadgeRect.Height, fill);
        _paint.Outline(sb, BadgeRect, Palette.Named("lamplight"), 2);
        _paint.Panel(sb, new Rectangle(BadgeRect.Right + 6, 158, 224, 34), _table.LastWon ? Palette.Gold : Palette.Danger);
    }

    // ---------------- Drawing: text ----------------

    public void DrawText(in UiText t)
    {
        t.Draw(_text.En("ro_title"), WheelX + _wheel.Width / 2f, 9, 10f, Palette.Gold, TextAlign.Center);
        t.Draw("European · 0–36", WheelX + _wheel.Width / 2f, 21, 5f, Palette.Named("mint"), TextAlign.Center);

        t.Draw(_text.En("ro_last"), BoardX, 25, 6f, Palette.Named("mint"));
        var history = _table.History;
        var count = Spinning ? history.Count - 1 : history.Count;
        var start = Spinning ? 1 : 0;
        for (var i = 0; i < Math.Min(count, 12); i++)
        {
            var r = HistoryTile(i);
            t.Draw(history[start + i].ToString(), r.Center.X, r.Y + 3, 6.5f, Palette.Paper, TextAlign.Center, shadow: false);
        }

        DrawBoardLabels(t);

        if (ShowResult)
            DrawResultText(t);
        else
            DrawInfo(t);

        _chrome.DrawText(t, _buttons, DisplayBalance(), !Spinning);

        var hint = Spinning ? "ro_hint_spin" : ShowResult ? "ro_hint_done" : "ro_hint_bet";
        t.Draw(_text.En(hint), 240, 226, 5.5f, Palette.Named("mint"), TextAlign.Center);
    }

    private void DrawBoardLabels(in UiText t)
    {
        for (var i = 0; i < _layout.Spots.Count; i++)
        {
            var s = _layout.Spots[i];
            var r = SpotRect(i);
            var cx = r.X + r.Width / 2f;
            if (_bets[i] > 0 && r.Width < 30)
            {
                // Narrow cell with chips on it: small label tucked at the top.
                var label = s.Kind == RouletteBetKind.Straight ? s.Number.ToString() : "2:1";
                t.Draw(label, cx, r.Y + 1, 5f, Palette.Paper, TextAlign.Center);
                continue;
            }

            switch (s.Kind)
            {
                case RouletteBetKind.Straight:
                    t.Draw(s.Number.ToString(), cx, r.Y + (s.Number == 0 ? r.Height / 2f - 5 : 5), 8f, Palette.Paper, TextAlign.Center);
                    break;
                case RouletteBetKind.Column1:
                case RouletteBetKind.Column2:
                case RouletteBetKind.Column3:
                    t.Draw("2:1", cx, r.Y + 6, 6.5f, Palette.Paper, TextAlign.Center);
                    break;
                case RouletteBetKind.Dozen1:
                    t.Draw("1–12", cx, r.Y + 4, 7f, Palette.Paper, TextAlign.Center);
                    break;
                case RouletteBetKind.Dozen2:
                    t.Draw("13–24", cx, r.Y + 4, 7f, Palette.Paper, TextAlign.Center);
                    break;
                case RouletteBetKind.Dozen3:
                    t.Draw("25–36", cx, r.Y + 4, 7f, Palette.Paper, TextAlign.Center);
                    break;
                case RouletteBetKind.Low:
                    t.Draw("1–18", cx, r.Y + 4, 7f, Palette.Paper, TextAlign.Center);
                    break;
                case RouletteBetKind.High:
                    t.Draw("19–36", cx, r.Y + 4, 7f, Palette.Paper, TextAlign.Center);
                    break;
                case RouletteBetKind.Even:
                case RouletteBetKind.Odd:
                    t.Draw(RoulettePayout.LabelEn(s.Kind).ToUpperInvariant(), cx, r.Y + 4, 7f, Palette.Paper, TextAlign.Center);
                    break;
            }
        }
    }

    private string SpotName(int index)
    {
        var s = _layout.Spots[index];
        return s.Kind switch
        {
            RouletteBetKind.Straight => _text.EnFormat("ro_number", s.Number),
            RouletteBetKind.Column1 => _text.EnFormat("ro_column", 1),
            RouletteBetKind.Column2 => _text.EnFormat("ro_column", 2),
            RouletteBetKind.Column3 => _text.EnFormat("ro_column", 3),
            _ => RoulettePayout.LabelEn(s.Kind)
        };
    }

    private void DrawInfo(in UiText t)
    {
        var focus = _hover >= 0 ? _hover : _cursor;
        var x = BoardX + 8;
        if (focus >= 0)
        {
            var name = SpotName(focus);
            var mult = RoulettePayout.Multiplier(_layout.Spots[focus].Kind);
            var onSpot = _bets[focus] > 0 ? $"   ·   $ {_bets[focus]}" : "";
            t.Draw($"{name} — {_text.EnFormat("ro_pays", mult)}{onSpot}", x, 163, 7.5f, Palette.Paper);
        }

        var total = TotalBet;
        var line = Spinning
            ? _text.En("ro_no_more")
            : $"{_text.En("bet")}: $ {total}   ·   max $ {_table.MaxBet}";
        t.Draw(line, x, 177, 6.5f, Spinning ? Palette.Named("pinklight") : Palette.Gold);
    }

    private void DrawResultText(in UiText t)
    {
        var n = _table.LastNumber;
        var colorId = RouletteWheel.ColorOf(n) switch
        {
            RouletteColor.Red => "ro_red",
            RouletteColor.Black => "ro_black",
            _ => "ro_zero"
        };
        t.Draw(n.ToString(), BadgeRect.Center.X, BadgeRect.Y + 2, 16f, Palette.Paper, TextAlign.Center);
        t.Draw(_text.En(colorId), BadgeRect.Center.X, BadgeRect.Y + 22, 6f, Palette.Paper, TextAlign.Center);

        var x = BadgeRect.Right + 14;
        var net = _table.LastPayout - _table.Bet;
        if (_table.LastWon)
        {
            t.Draw(_text.EnFormat("ro_win", _table.LastPayout), x, 162, 10f, Palette.Gold);
            t.Draw(net >= 0 ? $"Net +$ {net}" : $"Net −$ {-net}", x, 176, 6.5f, Palette.Paper);
        }
        else
        {
            t.Draw(_text.EnFormat("ro_lose", _table.Bet), x, 166, 10f, Palette.Named("pinklight"));
        }
    }
}
