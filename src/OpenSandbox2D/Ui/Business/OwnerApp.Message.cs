using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Business;
using OpenSandbox2D.Rendering;
using static OpenSandbox2D.Ui.Business.OwnerLayout;

namespace OpenSandbox2D.Ui.Business;

/// <summary>The manager's message (a question with no wrong answer) and the screen shown when the player owns nothing.</summary>
public sealed partial class OwnerApp
{
    private const int MaxReplies = 3;
    private const int MaxTargets = 4;

    /// <summary>The manager's answer after the owner replied; shown until closed.</summary>
    private string? _reply;

    private static readonly Rectangle MessageFace = new(MessageCard.X + 12, MessageCard.Y + 26, 64, 64);
    private static readonly Rectangle EmptyPanel = new(50, 40, 380, 200);

    private BusinessMemoDef? OpenMemo => Ops?.ActiveMemoId is { } id ? _business.Config.Memo(id) : null;

    private void UpdateMessage(in UiInput ui, bool cancel)
    {
        if (Ops is not { } ops)
        {
            _messageOpen = false;
            return;
        }

        if (_reply is not null)
        {
            if (cancel || ui.Clicked(MessageChoice(MaxReplies - 1)) || ui.Clicked(MessageLater))
                CloseMessage();
            return;
        }

        if (cancel || ui.Clicked(MessageLater) || OpenMemo is not { } memo)
        {
            CloseMessage();
            return;
        }

        for (var i = 0; i < memo.Choices.Count && i < MaxReplies; i++)
        {
            if (!ui.Clicked(MessageChoice(i)) || !CanPick(ops, memo.Choices[i]))
                continue;
            var res = _execute(ops.Ticker, BusinessActionKind.ResolveMessage, memo.Choices[i].Id, 0);
            if (res.Ok)
            {
                _reply = res.MessageEn + (res.BuzzGained > 0 ? $"  (+{res.BuzzGained} buzz)" : "");
                _sfx?.Play(WorldSfx.CoinPickup);
            }
            else
                NotifyActionResult(res);
            return;
        }
    }

    private void CloseMessage()
    {
        _messageOpen = false;
        _reply = null;
        _sfx?.Play(WorldSfx.UiClose);
    }

    private bool CanPick(CompanyOpsState ops, BusinessMemoChoiceDef c) =>
        ops.OfficePrestige >= c.MinPrestige && ops.Treasury + _getCash() >= _business.MessageChoiceCost(Pid, c);

    private void MessagePixels(SpriteBatch sb, UiPainter p, CompanyOpsState ops)
    {
        p.Rect(sb, 0, 0, Game1.VirtualWidth, Game1.VirtualHeight, Palette.Black * 0.55f);
        var c = MessageCard;
        p.Rect(sb, c.X + 3, c.Y + 3, c.Width, c.Height, Palette.Black * 0.4f);
        p.Rect(sb, c, Card);
        p.Rect(sb, c.X, c.Y, c.Width, 22, Primary);
        p.Rect(sb, c.X, c.Y + 22, c.Width, 2, Accent);

        p.Rect(sb, MessageFace, Palette.Named("soot"));
        if (Company?.ManagerPortrait is { } portrait && _business.IsManagerAlive(ops.Ticker))
        {
            var mood = _reply is not null ? "happy" : "neutral";
            var id = p.Sprites.TryGet($"{portrait}_{mood}", out _) ? $"{portrait}_{mood}" : $"{portrait}_neutral";
            p.Sprite(sb, id, MessageFace.X, MessageFace.Y);
        }
        p.Outline(sb, MessageFace, Primary);

        ButtonPixels(sb, p, MessageLater, true, Color.Lerp(Primary, Palette.Black, 0.3f));

        if (_reply is not null)
        {
            ButtonPixels(sb, p, MessageChoice(MaxReplies - 1), true, Primary);
            return;
        }

        if (OpenMemo is not { } memo)
            return;
        for (var i = 0; i < memo.Choices.Count && i < MaxReplies; i++)
        {
            var r = MessageChoice(i);
            var ok = CanPick(ops, memo.Choices[i]);
            var hover = ok && Over(r);
            p.Rect(sb, r.X + 1, r.Y + 1, r.Width, r.Height, Palette.Black * 0.2f);
            p.Rect(sb, r, ok ? (hover ? Color.Lerp(Paper, Accent, 0.35f) : Paper) : Palette.Named("fog"));
            p.Rect(sb, r.X, r.Y, 3, r.Height, ok ? Accent : Palette.Named("ash"));
        }
    }

    private void MessageText(in UiText t, CompanyOpsState ops)
    {
        var c = MessageCard;
        var cream = Palette.Named("cream");
        var memo = OpenMemo;
        t.Draw($"From {_business.ActiveManagerName(ops.Ticker)}", c.X + 10, c.Y + 6, HudLayout.Small, cream);
        t.Draw(_reply is not null ? "Close" : "Later", MessageLater.Center.X, MessageLater.Y + 3.5f, HudLayout.Tiny, cream, TextAlign.Center);

        var x = MessageFace.Right + 10;
        var w = c.Right - x - 12;
        if (_reply is not null)
        {
            t.Draw("Done.", x, c.Y + 28, HudLayout.Body, Ink, shadow: false);
            var replyLines = t.Wrap(_reply, HudLayout.Small, w);
            for (var i = 0; i < replyLines.Count && i < 8; i++)
                t.Draw(replyLines[i], x, c.Y + 42 + i * 9, HudLayout.Small, Muted, shadow: false);
            var close = MessageChoice(MaxReplies - 1);
            t.Draw("Back to the office", close.Center.X, close.Y + 6.5f, HudLayout.Small, cream, TextAlign.Center);
            return;
        }

        if (memo is null)
            return;
        t.Draw(memo.TitleEn, x, c.Y + 28, HudLayout.Body, Ink, shadow: false);
        var lines = t.Wrap(memo.BodyEn.Replace("{name}", Stock?.NameEn ?? ops.Ticker), HudLayout.Small, w);
        for (var i = 0; i < lines.Count && i < 8; i++)
            t.Draw(lines[i], x, c.Y + 41 + i * 8, HudLayout.Small, Muted, shadow: false);
        t.Draw("No wrong answers. You can leave it for later.", c.X + 12, MessageChoice(0).Y - 10, HudLayout.Tiny, Muted, shadow: false);

        for (var i = 0; i < memo.Choices.Count && i < MaxReplies; i++)
        {
            var ch = memo.Choices[i];
            var r = MessageChoice(i);
            var ok = CanPick(ops, ch);
            var cost = _business.MessageChoiceCost(Pid, ch);
            t.Draw(ch.LabelEn, r.X + 9, r.Y + 6.5f, HudLayout.Small, ok ? Ink : Palette.Named("ash"), shadow: false);
            var right = ops.OfficePrestige < ch.MinPrestige
                ? $"needs a {ch.MinPrestige}-prestige office"
                : cost > 0 ? $"${cost} · +{ch.Buzz} buzz" : $"free · +{ch.Buzz} buzz";
            t.Draw(right, r.Right - 6, r.Y + 7, HudLayout.Tiny, ok ? Color.Lerp(Accent, Palette.Black, 0.45f) : Palette.Named("ash"),
                TextAlign.Right, shadow: false);
        }
    }

    // ------------------------------------------------------------------ nothing owned yet

    /// <summary>In-town companies nobody controls, cheapest to take over first.</summary>
    private IReadOnlyList<(BusinessCompanyDef Def, int Cost)> Targets()
    {
        var pid = Pid;
        return _business.Config.Companies
            .Where(c => !c.IsRegional && _market.ControllingOwnerOf(c.Ticker) is null)
            .Select(c => (Def: c, Cost: (int)Math.Round(_market.MarketCap(c.Ticker) *
                Math.Max(0.0, 0.51 - _market.OwnershipPct(pid, c.Ticker) / 100.0))))
            .OrderBy(x => x.Cost)
            .Take(MaxTargets)
            .ToList();
    }

    private void UpdateEmpty(in UiInput ui)
    {
        var targets = Targets();
        for (var i = 0; i < targets.Count; i++)
        {
            if (!ui.Clicked(TargetButton(i)))
                continue;
            WantsClose = true;
            _onJumpToStock?.Invoke(targets[i].Def.Ticker);
            return;
        }
    }

    private void EmptyPixels(SpriteBatch sb, UiPainter p)
    {
        var r = EmptyPanel;
        p.Rect(sb, r.X + 3, r.Y + 3, r.Width, r.Height, Palette.Black * 0.4f);
        p.Rect(sb, r, Paper);
        p.Rect(sb, r.X, r.Y, r.Width, 2, Accent);

        var targets = Targets();
        for (var i = 0; i < targets.Count; i++)
        {
            var row = TargetRow(i);
            var brand = targets[i].Def.Brand;
            p.Rect(sb, row, Card);
            p.Rect(sb, row.X, row.Y, 4, row.Height, Palette.Named(brand.Primary));
            var icon = new Rectangle(row.X + 8, row.Y + 3, 20, 20);
            p.Rect(sb, icon, Palette.Named(brand.Primary));
            if (targets[i].Def.Products.Count > 0)
                ProductIcons.Draw(sb, p, targets[i].Def.Products[0].Icon, icon);
            ButtonPixels(sb, p, TargetButton(i), true, Palette.Named(brand.Primary));
        }
    }

    private void EmptyText(in UiText t)
    {
        var r = EmptyPanel;
        t.Draw("You don't run a business yet", r.Center.X, r.Y + 10, HudLayout.Title, Ink, TextAlign.Center, shadow: false);
        t.Draw("Buy more than half of a company's shares on the Exchange and its office is yours:",
            r.Center.X, r.Y + 24, HudLayout.Tiny, Muted, TextAlign.Center, shadow: false);
        t.Draw("a safe that fills every day, jobs to take on, and a manager who asks your opinion.",
            r.Center.X, r.Y + 31, HudLayout.Tiny, Muted, TextAlign.Center, shadow: false);

        var targets = Targets();
        if (targets.Count == 0)
            t.Draw("Every shop in town has an owner right now.", r.Center.X, r.Y + 80, HudLayout.Small, Muted, TextAlign.Center, shadow: false);
        for (var i = 0; i < targets.Count; i++)
        {
            var row = TargetRow(i);
            var (def, cost) = targets[i];
            var name = _market.Config.Stock(def.Ticker)?.NameEn ?? def.Ticker;
            t.Draw(name, row.X + 34, row.Y + 4, HudLayout.Small, Ink, shadow: false);
            t.Draw($"{def.Ticker} · about ${cost:N0} for a majority", row.X + 34, row.Y + 14, HudLayout.Tiny, Muted, shadow: false);
            var b = TargetButton(i);
            t.Draw("See on the Exchange", b.Center.X, b.Y + 4.5f, HudLayout.Tiny, Palette.Named("cream"), TextAlign.Center);
        }
    }
}
