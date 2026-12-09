using FreeTown.Casino;
using FreeTown.Core;
using FreeTown.Economy;
using FreeTown.Factory;
using FreeTown.Rendering;
using FreeTown.Ui.Casino;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static FreeTown.Ui.Factory.FactoryLayout;

namespace FreeTown.Ui.Factory;

/// <summary>
/// Full-screen sorting line at the Pressworks switch console. Read the memo, clock in, steer
/// the diverter so every item drops down the chute the memo demands, survive the amendments,
/// collect wages. <see cref="FactoryShift"/> owns the rules; this class handles input and drawing.
/// </summary>
public sealed class FactoryScreen
{
    private enum Stage
    {
        Intro,
        Working,
        Ledger
    }

    private readonly FactoryJob _job;
    private readonly Wallet _wallet;
    private readonly CasinoText _text;
    private readonly SortLinePainter _line;
    private readonly MemoBoard _memo = new();
    private readonly FactoryPanels _panels;
    private readonly SortFx _fx = new();
    private readonly CasinoPainter _paint;
    private FactoryShift _shift;
    private ShiftLedger? _ledger;
    private Stage _stage;
    private float _beltScroll;
    private float _flapPos = (int)SortBin.Press;
    private float _time;
    private bool _pointerActive;
    private float _pointerX;
    private float _pointerY;

    public FactoryScreen(FactoryJob job, Wallet wallet, CasinoPainter paint)
    {
        _job = job;
        _wallet = wallet;
        _paint = paint;
        _text = job.Config.Text;
        _line = new SortLinePainter(paint);
        _panels = new FactoryPanels(paint, _text);
        _shift = _job.StartShift();
    }

    public void Open()
    {
        if (_stage == Stage.Working || (_shift.Phase == ShiftPhase.Over && _stage != Stage.Ledger))
            NewShift();
    }

    /// <summary>Returns false when the player leaves the console.</summary>
    public bool Update(in PlayerIntent intent, float dt)
    {
        _time += dt;
        _pointerActive = intent.PointerActive;
        _pointerX = intent.PointerX;
        _pointerY = intent.PointerY;
        _fx.Update(dt);
        _flapPos += ((int)_shift.Gate - _flapPos) * Math.Min(1f, dt * 22f);

        var leave = intent.Click && LeaveRect.Contains((int)intent.PointerX, (int)intent.PointerY);
        if (intent.Cancel || leave)
        {
            if (_stage != Stage.Working)
                return false;
            _shift.WalkOff();
            FinishShift();
            return true;
        }

        switch (_stage)
        {
            case Stage.Intro:
                if (intent.Confirm || intent.Click)
                    _stage = Stage.Working;
                break;
            case Stage.Working:
                UpdateWorking(intent, dt);
                break;
            case Stage.Ledger:
                if (intent.Confirm)
                    NewShift();
                break;
        }

        return true;
    }

    private void UpdateWorking(in PlayerIntent intent, float dt)
    {
        SteerGate(intent);

        if (_shift.Phase == ShiftPhase.Amendment && (intent.Confirm || intent.Click))
            _shift.SkipAmendment();

        var wasRunning = _shift.Phase == ShiftPhase.Running;
        var speed = _shift.Speed;
        foreach (var e in _shift.Update(dt))
            Handle(e);
        if (wasRunning && _shift.Phase == ShiftPhase.Running)
            _beltScroll += speed * dt;

        if (_shift.Phase == ShiftPhase.Over)
            FinishShift();
    }

    private void SteerGate(in PlayerIntent intent)
    {
        if (intent.NavY != 0)
            _shift.Gate = SortBins.Step(_shift.Gate, intent.NavY);
        if (intent.WeaponSlot is >= 1 and <= SortBins.Count)
            _shift.Gate = (SortBin)(intent.WeaponSlot - 1);
        if (intent.Click)
        {
            for (var b = 0; b < SortBins.Count; b++)
            {
                if (BinRect((SortBin)b).Contains((int)intent.PointerX, (int)intent.PointerY))
                    _shift.Gate = (SortBin)b;
            }
        }
    }

    private void Handle(in ShiftEvent e)
    {
        switch (e.Kind)
        {
            case ShiftEventKind.Sorted when e.Item is not null:
            {
                _fx.AddDrop(e.Item.Def, e.Bin, BeltX1);
                // Money pops up over the end of the belt, clear of the chutes.
                const float popX = BeltX1 - 22;
                const float popY = BeltTop - 34;
                if (e.Correct)
                {
                    _fx.AddPopup($"+${e.Pay}", popX, popY, Palette.Named("lamplight"));
                }
                else
                {
                    _fx.AddPopup($"-${-e.Pay}", popX, popY, Palette.Named("signalred"));
                    var where = _text.En(BinTextId(e.Expected));
                    _fx.Mistake(e.Rule?.Id ?? "", _text.EnFormat("reprimand", e.Item.Def.En, where));
                }

                break;
            }
            case ShiftEventKind.MultiplierUp:
                _fx.PulseMultiplier();
                _fx.AddPopup(_text.EnFormat("productivity", _shift.Multiplier), (BeltX0 + BeltX1) / 2f - 20, BeltTop - 52, Palette.Named("lamplight"));
                break;
        }
    }

    private void NewShift()
    {
        _shift = _job.StartShift();
        _ledger = null;
        _fx.Clear();
        _flapPos = (int)_shift.Gate;
        _stage = Stage.Intro;
    }

    private void FinishShift()
    {
        _ledger = _job.Settle(_shift, _wallet);
        _stage = Stage.Ledger;
    }

    // ---------------- Drawing ----------------

    public void DrawPixels(SpriteBatch sb)
    {
        _line.Draw(sb, _shift, _fx, _beltScroll, _flapPos, _time, _stage == Stage.Working && _shift.Phase == ShiftPhase.Running);
        _memo.DrawPixels(sb, _paint, _fx, _time);
        var hoverLeave = _pointerActive && LeaveRect.Contains((int)_pointerX, (int)_pointerY);
        _panels.TopBarPixels(sb, _shift, _fx, hoverLeave);

        switch (_stage)
        {
            case Stage.Intro:
                _panels.IntroPixels(sb);
                break;
            case Stage.Working when _shift.Phase == ShiftPhase.Amendment:
                _panels.AmendPixels(sb, _shift, _shift.AmendmentPause);
                break;
            case Stage.Ledger when _ledger is not null:
                _panels.LedgerPixels(sb, _ledger);
                break;
        }
    }

    public void DrawText(in UiText t)
    {
        _panels.TopBarText(t, _shift, _wallet.Balance);
        _memo.DrawText(t, _shift.Memo, _text, _fx);

        for (var b = 0; b < SortBins.Count; b++)
        {
            var bin = (SortBin)b;
            var r = BinRect(bin);
            t.Draw(_text.En(BinTextId(bin)), r.Center.X, r.Y + 1.5f, 6.5f, BinSignText(bin), TextAlign.Center, shadow: false);
            t.Draw((b + 1).ToString(), r.X - 3, r.Y + 1.5f, 5.5f, Palette.Named("tan"), TextAlign.Right);
        }

        // Popups would sit on top of the panels, so they only show while the belt runs.
        var panelUp = _stage != Stage.Working || _shift.Phase == ShiftPhase.Amendment;
        foreach (var p in _fx.Popups)
        {
            if (panelUp)
                break;
            var k = p.T / p.Life;
            t.Draw(p.Text, p.X, p.Y - k * 14f, 8f, p.Color * Math.Clamp(1.6f - k * 1.6f, 0f, 1f), TextAlign.Center);
        }

        var hintX = 196f;
        t.Draw(_text.En("intro_controls"), hintX, ControlY + 6, 5.5f, Palette.Named("tan"));
        if (_fx.MessageTime > 0f && _fx.Message is not null)
        {
            var a = Math.Clamp(_fx.MessageTime / 0.3f, 0f, 1f);
            t.Draw(_fx.Message, hintX, ControlY + 16, 6.5f, Palette.Named("pinklight") * a);
        }
        else if (_stage == Stage.Working)
        {
            t.Draw(_text.En("walk_off"), hintX, ControlY + 16, 5.5f, Palette.Named("ash"));
        }

        switch (_stage)
        {
            case Stage.Intro:
                _panels.IntroText(t, _shift, _job.BestPlan, _time);
                break;
            case Stage.Working when _shift.Phase == ShiftPhase.Amendment:
                _panels.AmendText(t, _shift);
                break;
            case Stage.Ledger when _ledger is not null:
                _panels.LedgerText(t, _ledger, _time);
                break;
        }
    }

    // ---------------- Screenshot harness ----------------

    /// <summary>Stage the screen for a screenshot: intro | run | amend | ledger.</summary>
    public void DebugStage(string step)
    {
        NewShift();
        if (step == "intro")
            return;

        _stage = Stage.Working;
        var idle = PlayerIntent.None(0);
        var target = step switch
        {
            "amend" => _shift.Remaining,
            "ledger" => _shift.Remaining + 60f,
            _ => 18f
        };
        const float dt = 1f / 60f;
        for (var t = 0f; t < target && _stage == Stage.Working; t += dt)
        {
            if (_shift.Items.Count > 0)
            {
                // Sort perfectly, except the odd slip so the screenshots show a reprimand.
                var want = _shift.Memo.Resolve(_shift.Items[0].Def.Tags);
                var slip = _shift.Items[0].Serial % 9 == 0 && _shift.Mistakes < 2;
                _shift.Gate = slip ? SortBins.Step(want, want == SortBin.Scrap ? -1 : 1) : want;
            }

            Update(idle, dt);
            if (step == "amend" && _shift.Phase == ShiftPhase.Amendment)
            {
                // Let the drop animations settle while the belt is paused.
                for (var k = 0; k < 20; k++)
                    Update(idle, dt);
                return;
            }
        }
    }
}
