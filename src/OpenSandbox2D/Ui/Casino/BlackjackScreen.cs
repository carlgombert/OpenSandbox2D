using OpenSandbox2D.Audio;
using OpenSandbox2D.Casino;
using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Casino;

/// <summary>
/// Full-screen blackjack table. Rules live in <see cref="BlackjackTable"/>; this class only
/// turns intents into table calls and paces the reveal (cards are dealt one at a time from the
/// shoe, the hole card flips, chips move) so results never show before the cards do.
/// </summary>
public sealed class BlackjackScreen
{
    private const float FlyTime = 0.24f;
    private const float FlipTime = 0.32f;
    private const float DealGap = 0.26f;
    private const float DealerDrawGap = 0.55f;
    private const int DealerY = 24;
    private const int PlayerY = 146;
    private const int FanStep = 18;
    private static readonly Vector2 ShoeMouth = new(436, 22);
    private static readonly Point BetSpot = new(240, 214);
    private static readonly Point TrayCenter = new(240, 8);

    private enum Step
    {
        None,
        Player,
        Dealer,
        Flip
    }

    private readonly BlackjackTable _table;
    private readonly Wallet _wallet;
    private readonly CasinoChrome _chrome;
    private readonly CasinoPainter _paint;
    private readonly CasinoText _text;
    private readonly ISfxSink? _sfx;
    private readonly List<float> _playerT = new();
    private readonly List<float> _dealerT = new();
    private readonly List<int> _pending = new();
    private int _round = -1;
    private float _flipT = -1f;
    private float _cooldown;
    private float _settleT;
    private int _lastBet;
    private bool _resultSfxPlayed = true;
    private List<CasinoButton> _buttons = new();

    public BlackjackScreen(BlackjackTable table, Wallet wallet, CasinoPainter paint, CasinoText text, IReadOnlyList<int> chips, ISfxSink? sfx = null)
    {
        _table = table;
        _wallet = wallet;
        _paint = paint;
        _text = text;
        _sfx = sfx;
        _chrome = new CasinoChrome(paint, text, chips);
    }

    private int PendingBet => _pending.Sum();

    private bool Revealed =>
        NextStep() == Step.None &&
        _playerT.All(t => t >= FlyTime) &&
        _dealerT.All(t => t >= FlyTime) &&
        (_flipT < 0f || _flipT >= FlipTime);

    private bool ShowResult => _table.Phase == BlackjackPhase.Settled && Revealed;

    /// <summary>The settled hand is on screen (cards dealt and flipped), so its result can be announced.</summary>
    public bool ResultShown => ShowResult;

    /// <summary>Call when the table opens: show the current state without replaying it.</summary>
    public void Open()
    {
        _round = _table.Round;
        Snap();
        _sfx?.Play(WorldSfx.UiOpen);
    }

    /// <summary>Jump every animation to its end (also used by the screenshot harness).</summary>
    public void Snap()
    {
        _playerT.Clear();
        _dealerT.Clear();
        for (var i = 0; i < _table.Player.Cards.Count; i++)
            _playerT.Add(9f);
        for (var i = 0; i < _table.Dealer.Cards.Count; i++)
            _dealerT.Add(9f);
        _flipT = _table.DealerHoleRevealed ? 9f : -1f;
        _settleT = 9f;
        _cooldown = 0f;
        _resultSfxPlayed = true;
    }

    /// <summary>Returns false when the player leaves the table.</summary>
    public bool Update(in PlayerIntent intent, float dt)
    {
        _chrome.Update(intent, dt);
        Animate(dt);

        if (intent.Cancel || _chrome.LeaveClicked(intent))
        {
            _sfx?.Play(WorldSfx.UiClose);
            return false;
        }

        var clickedChip = _chrome.ClickedChip(intent);
        var chipKey = intent.WeaponSlot >= 1 && intent.WeaponSlot <= _chrome.Chips.Count ? intent.WeaponSlot - 1 : -1;
        var chip = clickedChip >= 0 ? clickedChip : chipKey;
        var action = _chrome.ClickedButton(intent, _buttons);

        if (ShowResult)
        {
            if (intent.Confirm || action == "next" || chip >= 0)
            {
                _table.Acknowledge();
                _pending.Clear();
                if (chip < 0)
                    Rebet();
                else
                    AddChip(chip);
            }
        }
        else if (_table.Phase == BlackjackPhase.Betting)
        {
            if (chip >= 0)
                AddChip(chip);
            else if (intent.Undo && _pending.Count > 0)
            {
                _pending.RemoveAt(_pending.Count - 1);
                _sfx?.Play(ActivitySfx.CasinoChipClear);
            }
            else if (intent.DecorRemove || action == "clear")
            {
                if (_pending.Count > 0)
                    _sfx?.Play(ActivitySfx.CasinoChipClear);
                _pending.Clear();
            }
            else if (intent.Confirm || action == "deal")
                Deal();
        }
        else if (_table.Phase == BlackjackPhase.PlayerTurn && Revealed)
        {
            if (intent.Hit || action == "hit")
                _table.TryHit(_wallet);
            else if (intent.Double || action == "double")
            {
                if (_table.TryDouble(_wallet))
                    _sfx?.Play(ActivitySfx.CasinoChip);
                else
                {
                    _chrome.Flash("no_money");
                    _sfx?.Play(WorldSfx.UiError);
                }
            }
            else if (intent.Confirm || action == "stand")
            {
                if (_table.TryStand(_wallet))
                    _sfx?.Play(WorldSfx.UiClick);
            }
        }

        // A deal this frame must not be drawn with last round's card timings.
        ResetIfNewRound();
        _buttons = BuildButtons();
        return true;
    }

    private void AddChip(int index)
    {
        _chrome.SelectedChip = index;
        var value = _chrome.Chips[index];
        if (PendingBet + value > _table.MaxBet)
        {
            _chrome.Flash("max_bet", _table.MaxBet);
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        if (PendingBet + value > _wallet.Balance)
        {
            _chrome.Flash("no_money");
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        _pending.Add(value);
        _sfx?.Play(ActivitySfx.CasinoChip, pitch: Math.Clamp((_pending.Count - 1) * 0.03f, 0f, 0.24f));
    }

    private void Rebet()
    {
        if (_lastBet <= 0 || _lastBet > _wallet.Balance)
            return;
        _pending.AddRange(ChipStack.Split(_lastBet, _chrome.Chips));
        _sfx?.Play(ActivitySfx.CasinoChip);
    }

    private void Deal()
    {
        if (_pending.Count == 0)
            Rebet();

        var bet = PendingBet;
        if (bet < _table.MinBet)
        {
            _chrome.Flash("min_bet", _table.MinBet);
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        if (!_table.TryDeal(_wallet, bet))
        {
            _chrome.Flash("no_money");
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        _lastBet = bet;
        _pending.Clear();
    }

    private List<CasinoButton> BuildButtons()
    {
        if (ShowResult)
            return CasinoChrome.Row(("next", "next", "Space", true));

        if (_table.Phase == BlackjackPhase.Betting)
        {
            return CasinoChrome.Row(
                ("clear", "clear", "X", _pending.Count > 0),
                ("deal", "deal", "Space", PendingBet >= _table.MinBet || (_pending.Count == 0 && _lastBet > 0)));
        }

        var live = _table.Phase == BlackjackPhase.PlayerTurn && Revealed;
        return CasinoChrome.Row(
            ("hit", "hit", "H", live),
            ("stand", "stand", "Space", live),
            ("double", "double", "D", live && _table.CanDouble(_wallet)));
    }

    // ---------------- Animation pacing ----------------

    /// <summary>A new deal replaced both hands: restart the reveal from an empty table.</summary>
    private void ResetIfNewRound()
    {
        if (_table.Round == _round)
            return;

        _round = _table.Round;
        _playerT.Clear();
        _dealerT.Clear();
        _flipT = -1f;
        _settleT = 0f;
        _cooldown = 0.1f;
        _resultSfxPlayed = false;
    }

    private void Animate(float dt)
    {
        ResetIfNewRound();

        for (var i = 0; i < _playerT.Count; i++)
            _playerT[i] += dt;
        for (var i = 0; i < _dealerT.Count; i++)
            _dealerT[i] += dt;
        if (_flipT >= 0f)
            _flipT += dt;

        _cooldown -= dt;
        if (_cooldown <= 0f)
        {
            switch (NextStep())
            {
                case Step.Player:
                    _playerT.Add(0f);
                    _cooldown = DealGap;
                    _sfx?.Play(ActivitySfx.CardDeal);
                    break;
                case Step.Dealer:
                    _dealerT.Add(0f);
                    _cooldown = _dealerT.Count > 2 ? DealerDrawGap : DealGap;
                    _sfx?.Play(ActivitySfx.CardDeal, pitch: -0.05f);
                    break;
                case Step.Flip:
                    _flipT = 0f;
                    _cooldown = FlipTime + 0.25f;
                    _sfx?.Play(ActivitySfx.CardFlip);
                    break;
                default:
                    _cooldown = 0f;
                    break;
            }
        }

        if (ShowResult)
        {
            if (!_resultSfxPlayed)
            {
                _resultSfxPlayed = true;
                PlayOutcomeSfx();
            }

            _settleT += dt;
        }
    }

    private void PlayOutcomeSfx()
    {
        switch (_table.Outcome)
        {
            case BlackjackOutcome.PlayerBlackjack:
                _sfx?.Play(ActivitySfx.CasinoBigWin);
                break;
            case BlackjackOutcome.PlayerWin:
            case BlackjackOutcome.DealerBust:
                _sfx?.Play(ActivitySfx.CasinoWin);
                break;
            case BlackjackOutcome.Push:
                _sfx?.Play(ActivitySfx.CasinoPush);
                break;
            case BlackjackOutcome.PlayerBust:
            case BlackjackOutcome.DealerWin:
            case BlackjackOutcome.DealerBlackjack:
                _sfx?.Play(ActivitySfx.CasinoLose);
                break;
        }
    }

    private Step NextStep()
    {
        var p = _table.Player.Cards.Count;
        var d = _table.Dealer.Cards.Count;

        // Opening deal alternates player, dealer, player, dealer.
        if (_playerT.Count < 2 || _dealerT.Count < 2)
        {
            if (_playerT.Count <= _dealerT.Count && _playerT.Count < p)
                return Step.Player;
            if (_dealerT.Count < d)
                return Step.Dealer;
        }

        if (_playerT.Count < p)
            return Step.Player;
        if (_table.DealerHoleRevealed && _flipT < 0f)
            return Step.Flip;
        if (_dealerT.Count < d && _flipT >= 0f)
            return Step.Dealer;
        return Step.None;
    }

    private static int Arrived(List<float> times) => times.Count(t => t >= FlyTime);

    private bool HoleFaceUp => _flipT >= FlipTime * 0.5f;

    private int DisplayBalance()
    {
        var hidden = _table.Phase == BlackjackPhase.Settled && !Revealed ? _table.LastPayout : 0;
        return _wallet.Balance - hidden - PendingBet;
    }

    // ---------------- Drawing: pixels ----------------

    public void DrawPixels(SpriteBatch sb)
    {
        var felt = _paint.Sprites.GetCanvas("casino_felt_blackjack", FeltBackdrop.W, FeltBackdrop.H);
        if (!_feltBuilt)
        {
            felt.SetData(FeltBackdrop.Build(blackjack: true));
            _feltBuilt = true;
        }

        sb.Draw(felt, Vector2.Zero, Color.White);
        DrawTableFurniture(sb);
        DrawHand(sb, _table.Player.Cards, _playerT, PlayerY, dealer: false);
        DrawHand(sb, _table.Dealer.Cards, _dealerT, DealerY, dealer: true);
        DrawTotals(sb);
        DrawChips(sb);

        if (ShowResult)
            _paint.Panel(sb, BannerRect, ResultFrame());

        _chrome.DrawPixels(sb, _buttons, chipsEnabled: _table.Phase == BlackjackPhase.Betting || ShowResult);
    }

    private bool _feltBuilt;

    private static readonly Rectangle BannerRect = new(140, 92, 200, 40);

    private void DrawTableFurniture(SpriteBatch sb)
    {
        // Dealer chip tray across the top edge.
        _paint.Rect(sb, 176, 0, 128, 15, Palette.Named("steeldark"));
        _paint.Rect(sb, 176, 14, 128, 1, Palette.Named("soot"));
        _paint.Rect(sb, 177, 0, 126, 1, Palette.Named("steel"));
        var values = new[] { 100, 50, 25, 10, 5, 5, 10, 25, 50, 100 };
        for (var i = 0; i < values.Length; i++)
            _paint.ChipStackAt(sb, Enumerable.Repeat(values[i], 4).ToList(), 186 + i * 12, 14);

        // Shoe on the right, discard pile on the left.
        _paint.Sprite(sb, "casino_shoe", 422, 12);
        for (var i = 0; i < 3; i++)
            _paint.Card(sb, default, 28 + i, 34 - i, faceUp: false);
    }

    private static int HandLeft(int count) => 240 - (CasinoPainter.CardW + FanStep * Math.Max(0, count - 1)) / 2;

    private void DrawHand(SpriteBatch sb, IReadOnlyList<Card> cards, List<float> times, int y, bool dealer)
    {
        var shown = Math.Min(times.Count, cards.Count);
        if (shown == 0)
            return;

        // Centre on the cards that have started moving so the fan re-centres as it grows.
        var left = HandLeft(shown);
        for (var i = 0; i < shown; i++)
        {
            var t = Math.Clamp(times[i] / FlyTime, 0f, 1f);
            var e = 1f - (1f - t) * (1f - t) * (1f - t);
            var tx = left + i * FanStep;
            var x = (int)MathF.Round(MathHelper.Lerp(ShoeMouth.X, tx, e));
            var cy = (int)MathF.Round(MathHelper.Lerp(ShoeMouth.Y, y, e));
            var faceUp = t >= 1f;
            var scale = 1f;

            if (dealer && i == 1)
            {
                faceUp = HoleFaceUp;
                if (_flipT >= 0f && _flipT < FlipTime)
                    scale = MathF.Abs(1f - 2f * _flipT / FlipTime);
            }

            _paint.CardShadow(sb, x, cy, t >= 1f ? 0.35f : 0.2f);
            _paint.Card(sb, cards[i], x, cy, faceUp, scale);
        }
    }

    private Rectangle BadgeRect(int count, int y) =>
        new(HandLeft(count) + CasinoPainter.CardW + FanStep * Math.Max(0, count - 1) + 6, y + 14, 24, 14);

    private (int total, bool any) PlayerTotal()
    {
        var n = Arrived(_playerT);
        return (_table.Player.TotalOf(n), n > 0);
    }

    private (int total, bool any) DealerTotal()
    {
        var n = Arrived(_dealerT);
        if (!HoleFaceUp)
            n = Math.Min(n, 1);
        return (_table.Dealer.TotalOf(n), n > 0);
    }

    private void DrawTotals(SpriteBatch sb)
    {
        var (pt, pAny) = PlayerTotal();
        if (pAny)
            _paint.Panel(sb, BadgeRect(_playerT.Count, PlayerY), pt > 21 ? Palette.Danger : Palette.Gold);
        var (dt, dAny) = DealerTotal();
        if (dAny)
            _paint.Panel(sb, BadgeRect(_dealerT.Count, DealerY), dt > 21 ? Palette.Danger : Palette.Named("fog"));
    }

    private void DrawChips(SpriteBatch sb)
    {
        if (_table.Phase == BlackjackPhase.Betting)
        {
            _paint.ChipStackAt(sb, _pending, BetSpot.X, BetSpot.Y);
            return;
        }

        var stake = ChipStack.Split(_table.Bet, _chrome.Chips);
        if (!ShowResult)
        {
            _paint.ChipStackAt(sb, stake, BetSpot.X, BetSpot.Y);
            return;
        }

        var winnings = _table.LastPayout - _table.Bet;
        if (_table.LastPayout == 0)
        {
            // Dealer sweeps the stake up to the tray.
            var t = Math.Clamp((_settleT - 0.25f) / 0.5f, 0f, 1f);
            if (t < 1f)
            {
                var e = t * t;
                var x = (int)MathHelper.Lerp(BetSpot.X, TrayCenter.X, e);
                var y = (int)MathHelper.Lerp(BetSpot.Y, TrayCenter.Y + 6, e);
                _paint.ChipStackAt(sb, stake, x, y, 1f - t * 0.6f);
            }

            return;
        }

        _paint.ChipStackAt(sb, stake, BetSpot.X, BetSpot.Y);
        if (winnings > 0)
        {
            // Payout slides in from the tray next to the stake.
            var t = Math.Clamp(_settleT / 0.45f, 0f, 1f);
            var e = 1f - (1f - t) * (1f - t);
            var x = (int)MathHelper.Lerp(TrayCenter.X, BetSpot.X + 18, e);
            var y = (int)MathHelper.Lerp(TrayCenter.Y + 6, BetSpot.Y, e);
            _paint.ChipStackAt(sb, ChipStack.Split(winnings, _chrome.Chips), x, y);
        }
    }

    private Color ResultFrame() => _table.Outcome switch
    {
        BlackjackOutcome.PlayerBlackjack or BlackjackOutcome.PlayerWin or BlackjackOutcome.DealerBust => Palette.Gold,
        BlackjackOutcome.Push => Palette.Named("fog"),
        _ => Palette.Danger
    };

    // ---------------- Drawing: text ----------------

    public void DrawText(in UiText t)
    {
        var printed = Palette.Gold * 0.85f;
        if (!ShowResult)
        {
            t.Draw(_text.En("bj_pays"), 240, 99, 9f, printed, TextAlign.Center);
            t.Draw(_text.En("bj_stands"), 240, 113, 6f, Palette.Named("mint") * 0.8f, TextAlign.Center);
        }

        var dealerLabelX = HandLeft(Math.Max(2, _dealerT.Count)) - 8;
        t.Draw(_text.En("dealer"), dealerLabelX, DealerY + 16, 7f, Palette.Named("mint"), TextAlign.Right);
        var playerLabelX = HandLeft(Math.Max(2, _playerT.Count)) - 8;
        t.Draw(_text.En("you"), playerLabelX, PlayerY + 16, 7f, Palette.Named("mint"), TextAlign.Right);

        var (pt, pAny) = PlayerTotal();
        if (pAny)
        {
            var r = BadgeRect(_playerT.Count, PlayerY);
            t.Draw(pt.ToString(), r.Center.X, r.Y + 2.5f, 8f, pt > 21 ? Palette.Named("pinklight") : Palette.Paper, TextAlign.Center, shadow: false);
        }

        var (dt, dAny) = DealerTotal();
        if (dAny)
        {
            var r = BadgeRect(_dealerT.Count, DealerY);
            t.Draw(dt.ToString(), r.Center.X, r.Y + 2.5f, 8f, dt > 21 ? Palette.Named("pinklight") : Palette.Paper, TextAlign.Center, shadow: false);
        }

        // Stake label beside the betting spot.
        var stake = _table.Phase == BlackjackPhase.Betting ? PendingBet : _table.Bet;
        if (stake > 0 && !(ShowResult && _table.LastPayout == 0 && _settleT > 0.7f))
        {
            var label = _table.Doubled && _table.Phase != BlackjackPhase.Betting
                ? $"$ {stake} ×2"
                : $"$ {stake}";
            t.Draw(label, BetSpot.X - 30, BetSpot.Y - 10, 7f, Palette.Gold, TextAlign.Right);
        }
        else if (_table.Phase == BlackjackPhase.Betting)
        {
            t.Draw(_text.En("place_bet"), BetSpot.X, BetSpot.Y - 9, 6.5f, Palette.Named("mint"), TextAlign.Center);
        }

        if (ShowResult)
            DrawResult(t);

        _chrome.DrawText(t, _buttons, DisplayBalance(), _table.Phase == BlackjackPhase.Betting || ShowResult);

        var hint = _table.Phase switch
        {
            BlackjackPhase.Betting => "bj_hint_bet",
            BlackjackPhase.PlayerTurn => "bj_hint_play",
            _ => null
        };
        if (hint is not null)
            t.Draw(_text.En(hint), 240, 226, 5.5f, Palette.Named("mint"), TextAlign.Center);
    }

    private void DrawResult(in UiText t)
    {
        var id = _table.Outcome switch
        {
            BlackjackOutcome.PlayerBlackjack => "bj_out_blackjack",
            BlackjackOutcome.PlayerWin => "bj_out_win",
            BlackjackOutcome.DealerBust => "bj_out_dealer_bust",
            BlackjackOutcome.Push => "bj_out_push",
            BlackjackOutcome.PlayerBust => "bj_out_bust",
            BlackjackOutcome.DealerBlackjack => "bj_out_dealer_blackjack",
            _ => "bj_out_lose"
        };
        var net = _table.LastPayout - _table.Bet;
        var amount = net > 0 ? $"+$ {net}" : net < 0 ? $"−$ {-net}" : "± 0";
        var color = ResultFrame();
        var r = BannerRect;
        t.Draw(_text.En(id), r.Center.X, r.Y + 4, 11f, color, TextAlign.Center);
        t.Draw(amount, r.Center.X, r.Y + 18, 7f, Palette.Paper, TextAlign.Center);
        t.Draw(_text.En("bj_hint_done"), r.Center.X, r.Y + 28, 4.5f, Palette.Fog, TextAlign.Center);
    }
}
