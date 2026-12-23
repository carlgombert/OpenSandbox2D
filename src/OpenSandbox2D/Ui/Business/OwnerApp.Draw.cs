using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Business;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui.Desktop;
using static OpenSandbox2D.Ui.Business.OwnerLayout;

namespace OpenSandbox2D.Ui.Business;

/// <summary>Header, footer and the camera column of the owner's software.</summary>
public sealed partial class OwnerApp
{
    private BusinessBrand Brand => Company?.Brand ?? new BusinessBrand("navy", "brass", "cream");
    private Color Primary => Palette.Named(Brand.Primary);
    private Color Accent => Palette.Named(Brand.Accent);
    private Color Paper => Palette.Named(Brand.Paper);
    private Color Card => Color.Lerp(Paper, Palette.White, 0.55f);
    private Color Ink => Palette.Named("ink");
    private Color Muted => Palette.Named("sepia");

    public void DrawPixels(SpriteBatch sb, OsChrome chrome, Rectangle client)
    {
        var p = chrome.Painter;
        EnsureSelection();

        p.Rect(sb, client, Color.Lerp(Primary, Palette.Black, 0.62f));
        HeaderPixels(sb, p);
        FooterPixels(sb, p);

        if (Ops is not { } ops)
        {
            EmptyPixels(sb, p);
            return;
        }

        _cam.DrawPixels(sb, p, Cam, CamInner, Company, ops.BoughtUpgradeIds.Count, Brand.Primary);
        if (_cam.CurrentMoment is not null)
        {
            p.Rect(sb, MomentCaption, Palette.Named("signalyellow"));
            p.Outline(sb, MomentCaption, Palette.Named("ink"));
        }

        p.Rect(sb, Today, Card);
        p.Rect(sb, Today.X, Today.Y, 3, Today.Height, Accent);
        ManagerPixels(sb, p, ops);

        for (var i = 0; i < Tabs.Length; i++)
        {
            var r = Tabs[i];
            var active = (int)_tab == i;
            p.Rect(sb, r, active ? Paper : Color.Lerp(Primary, Palette.Black, Over(r) ? 0.1f : 0.3f));
            if (active)
                p.Rect(sb, r.X, r.Y, r.Width, 2, Accent);
        }
        p.Rect(sb, Page, Paper);

        switch (_tab)
        {
            case OwnerTab.Jobs:
                JobsPixels(sb, p, ops);
                break;
            case OwnerTab.Projects:
                ProjectsPixels(sb, p, ops);
                break;
            case OwnerTab.Partners:
                PartnersPixels(sb, p, ops);
                break;
        }

        if (_bannerTime > 0f && _banner is not null)
        {
            var r = BannerRect;
            p.Rect(sb, r.X + 1, r.Y + 1, r.Width, r.Height, Palette.Black * 0.35f);
            p.Rect(sb, r, Palette.Named(_bannerBad ? "oxblood" : "thicket"));
            p.Rect(sb, r.X, r.Y, r.Width, 1, Palette.Named(_bannerBad ? "signalred" : "signalgreen"));
        }

        if (_messageOpen)
            MessagePixels(sb, p, ops);
    }

    private static Rectangle BannerRect => new(Page.X + 4, Page.Bottom - 20, Page.Width - 8, 16);

    private void HeaderPixels(SpriteBatch sb, UiPainter p)
    {
        p.Rect(sb, 0, 0, Game1.VirtualWidth, HeaderH, Primary);
        p.Rect(sb, 0, HeaderH - 2, Game1.VirtualWidth, 2, Accent);
        p.Rect(sb, 0, 0, Game1.VirtualWidth, 1, Color.Lerp(Primary, Palette.White, 0.25f));

        // The company mark: its ticker on an accent block.
        p.Rect(sb, Logo.X + 1, Logo.Y + 1, Logo.Width, Logo.Height, Palette.Black * 0.3f);
        p.Rect(sb, Logo, Accent);
        p.Outline(sb, UiPainter.Inset(Logo, 2), Primary);

        if (Ops is not { } ops)
            return;

        for (var i = 0; i < BusinessStars.MaxStars; i++)
            p.Sprite(sb, i < ops.Stars ? "ui_star_full" : "ui_star_empty", 38 + i * 11, 20);

        var bar = BuzzBar;
        bar.X = 96;
        p.Rect(sb, bar, Palette.Black * 0.45f);
        var fill = (int)MathF.Round((bar.Width - 2) * BusinessStars.Progress(ops.Buzz));
        p.Rect(sb, bar.X + 1, bar.Y + 1, fill, bar.Height - 2, Palette.Named("lamplight"));

        // The safe and the button that empties it.
        p.Rect(sb, SafeBox, Palette.Named("coal"));
        p.Outline(sb, SafeBox, Palette.Named("gunsmoke"));
        var cap = Math.Max(1, _business.SafeCapacity(ops.Ticker));
        var safeBar = new Rectangle(SafeBox.X + 4, SafeBox.Bottom - 6, SafeBox.Width - 8, 3);
        p.Rect(sb, safeBar, Palette.Named("soot"));
        var full = Math.Clamp(ops.Treasury / (float)cap, 0f, 1f);
        p.Rect(sb, safeBar.X, safeBar.Y, (int)MathF.Round(safeBar.Width * full), safeBar.Height,
            Palette.Named(full >= 1f ? "lamplight" : "gold"));

        var canCollect = ops.Treasury > 0;
        var hover = canCollect && Over(CollectBtn);
        p.Rect(sb, CollectBtn.X + 1, CollectBtn.Y + 1, CollectBtn.Width, CollectBtn.Height, Palette.Black * 0.4f);
        p.Rect(sb, CollectBtn, canCollect ? (hover ? Color.Lerp(Accent, Palette.White, 0.25f) : Accent) : Palette.Named("gunsmoke"));
        p.Rect(sb, CollectBtn.X, CollectBtn.Bottom - 2, CollectBtn.Width, 2, Palette.Black * 0.3f);
    }

    private void FooterPixels(SpriteBatch sb, UiPainter p)
    {
        p.Rect(sb, 0, FooterY, Game1.VirtualWidth, Game1.VirtualHeight - FooterY, Palette.Named("coal"));
        p.Rect(sb, 0, FooterY, Game1.VirtualWidth, 1, Palette.Named("gunsmoke"));

        var owned = Owned;
        for (var i = 0; i < owned.Count && i < MaxChips; i++)
        {
            var r = Chip(i);
            var def = _business.Config.Company(owned[i].Ticker);
            var col = Palette.Named(def?.Brand.Primary ?? "navy");
            var selected = string.Equals(owned[i].Ticker, _ticker, StringComparison.OrdinalIgnoreCase);
            p.Rect(sb, r, Over(r) && !selected ? Color.Lerp(col, Palette.White, 0.2f) : col);
            if (selected)
                p.Outline(sb, r, Palette.Named(def?.Brand.Accent ?? "brass"));
            if (owned[i].ActiveMemoId is not null)
                p.Rect(sb, r.Right - 5, r.Y + 2, 3, 3, Palette.Named("signalred"));
            var stars = owned[i].Stars;
            var sx = r.Center.X - (stars * 4 - 1) / 2;
            for (var s = 0; s < stars; s++)
                p.Rect(sb, sx + s * 4, r.Bottom - 4, 3, 2, Palette.Named("lamplight"));
        }

        foreach (var b in new[] { ExchangeBtn, DesktopBtn, LogOffBtn })
            p.Rect(sb, b, Over(b) ? Palette.Named("gunsmoke") : Palette.Named("graphite"));
    }

    private void ManagerPixels(SpriteBatch sb, UiPainter p, CompanyOpsState ops)
    {
        p.Rect(sb, Manager, Card);
        p.Rect(sb, Manager.X, Manager.Y, Manager.Width, 2, Accent);

        var face = ManagerFace;
        p.Rect(sb, face, Palette.Named("soot"));
        if (Company?.ManagerPortrait is { } portrait && _business.IsManagerAlive(ops.Ticker))
            p.SpriteRegion(sb, $"{portrait}_{(ops.ActiveMemoId is null ? "neutral" : "worried")}", new Rectangle(12, 6, 40, 40), face.X, face.Y, Color.White);
        else
        {
            p.Rect(sb, face.X + 13, face.Y + 8, 14, 14, Palette.Named("gunsmoke"));
            p.Rect(sb, face.X + 8, face.Y + 24, 24, 16, Palette.Named("gunsmoke"));
        }
        p.Outline(sb, face, Primary);

        var hasMessage = ops.ActiveMemoId is not null;
        var hover = hasMessage && Over(MessageBtn);
        p.Rect(sb, MessageBtn, hasMessage ? (hover ? Color.Lerp(Primary, Palette.White, 0.2f) : Primary) : Palette.Named("fog"));
        if (hasMessage)
        {
            var pulse = 0.6f + 0.4f * MathF.Sin(_time * 5f);
            p.Rect(sb, MessageBtn.Right - 8, MessageBtn.Y + 6, 5, 5, Palette.Named("signalred") * pulse);
        }
    }

    // ------------------------------------------------------------------ text

    public void DrawText(in UiText t, OsChrome chrome, Rectangle client)
    {
        // Text draws after every pixel, so with the message open only the message's own text may draw.
        if (_messageOpen && Ops is { } messageOps)
        {
            MessageText(in t, messageOps);
            return;
        }

        HeaderText(in t);
        FooterText(in t);

        if (Ops is not { } ops)
        {
            EmptyText(in t);
            return;
        }

        _cam.DrawText(in t, CamInner, _market.CurrentHour, _market.CurrentDay);
        if (_cam.CurrentMoment is { } moment)
            t.Draw($"{moment.TextEn} · click", MomentCaption.Center.X, MomentCaption.Y + 2.5f, 4.8f, Ink, TextAlign.Center, shadow: false);
        for (var i = 0; i < _camPops.Count; i++)
        {
            var (text, age) = _camPops[i];
            var a = Math.Clamp(1.6f - age, 0f, 1f);
            t.Draw(text, Cam.Center.X, Cam.Y + 30 - age * 14f, HudLayout.Small, Palette.Named("lamplight") * a, TextAlign.Center);
        }

        var customers = BusinessStars.CustomersToday(ops.Stars, _market.CurrentHour);
        var yesterday = ops.LastProfit > 0 ? $" · Yesterday +${ops.LastProfit}" : $" · About ${_business.DailyProfit(ops.Ticker)} a day";
        t.Draw($"Today {customers} customers{yesterday}", Today.X + 8, Today.Y + 6, HudLayout.Tiny, Ink, shadow: false);

        ManagerText(in t, ops);

        string[] labels = { $"Jobs ({_business.JobOffers(ops.Ticker).Count})", "Projects", "Partners" };
        for (var i = 0; i < Tabs.Length; i++)
        {
            var active = (int)_tab == i;
            t.Draw(labels[i], Tabs[i].Center.X, Tabs[i].Y + 4.5f, HudLayout.Small, active ? Ink : Palette.Named("cream"),
                TextAlign.Center, shadow: !active);
        }

        switch (_tab)
        {
            case OwnerTab.Jobs:
                JobsText(in t, ops);
                break;
            case OwnerTab.Projects:
                ProjectsText(in t, ops);
                break;
            case OwnerTab.Partners:
                PartnersText(in t, ops);
                break;
        }

        if (_bannerTime > 0f && _banner is not null)
            t.Draw(_banner, BannerRect.Center.X, BannerRect.Y + 4.5f, HudLayout.Tiny, Palette.Named("cream"), TextAlign.Center);
    }

    private void HeaderText(in UiText t)
    {
        var cream = Palette.Named("cream");
        var tickerText = _ticker ?? "—";
        t.Draw(tickerText.Length > 3 ? tickerText[..3] : tickerText, Logo.Center.X, Logo.Y + 9, HudLayout.Small, Primary, TextAlign.Center, shadow: false);

        if (Ops is not { } ops)
        {
            t.Draw("Owner's Office", 38, 9, HudLayout.Title, cream);
            return;
        }

        t.Draw(Stock?.NameEn ?? ops.Ticker, 38, 4, HudLayout.Body, cream);
        var (from, to) = BusinessStars.StarBand(ops.Buzz);
        var buzzText = ops.Stars >= BusinessStars.MaxStars ? $"{ops.Buzz} buzz · top rating" : $"{ops.Buzz - from} / {to - from} buzz to the next star";
        t.Draw(buzzText, 192, 21.5f, HudLayout.Tiny, Palette.Named("biscuit"));

        t.Draw("SAFE", SafeBox.X + 4, SafeBox.Y + 2.5f, 4.5f, Palette.Named("tan"));
        t.Draw($"${ops.Treasury}", SafeBox.Right - 4, SafeBox.Y + 7f, HudLayout.Body, Palette.Gold, TextAlign.Right);

        var share = _business.OwnerShareOfSafe(Pid, ops.Ticker);
        var pct = _market.OwnershipPct(Pid, ops.Ticker);
        t.Draw(ops.Treasury > 0 ? $"Collect ${share}" : "Safe empty", CollectBtn.Center.X, CollectBtn.Y + 3f, HudLayout.Small,
            ops.Treasury > 0 ? Primary : Palette.Named("ash"), TextAlign.Center, shadow: false);
        t.Draw($"your {pct:0}% share", CollectBtn.Center.X, CollectBtn.Y + 12.5f, 4.5f,
            ops.Treasury > 0 ? Color.Lerp(Primary, Palette.Black, 0.2f) : Palette.Named("ash"), TextAlign.Center, shadow: false);
    }

    private void FooterText(in UiText t)
    {
        var owned = Owned;
        for (var i = 0; i < owned.Count && i < MaxChips; i++)
        {
            var r = Chip(i);
            t.Draw(owned[i].Ticker, r.Center.X, r.Y + 2.5f, HudLayout.Tiny, Palette.Named("cream"), TextAlign.Center);
        }
        if (owned.Count > MaxChips)
            t.Draw($"+{owned.Count - MaxChips} more on the Exchange", Chip(MaxChips).X, FooterY + 7, HudLayout.Tiny, Palette.Named("ash"));

        t.Draw("Exchange", ExchangeBtn.Center.X, ExchangeBtn.Y + 4.5f, HudLayout.Tiny, Palette.Named("cream"), TextAlign.Center);
        t.Draw("Desktop", DesktopBtn.Center.X, DesktopBtn.Y + 4.5f, HudLayout.Tiny, Palette.Named("cream"), TextAlign.Center);
        t.Draw("Log off", LogOffBtn.Center.X, LogOffBtn.Y + 4.5f, HudLayout.Tiny, Palette.Named("cream"), TextAlign.Center);
    }

    private void ManagerText(in UiText t, CompanyOpsState ops)
    {
        var x = ManagerFace.Right + 5;
        t.Draw(_business.ActiveManagerName(ops.Ticker), x, Manager.Y + 5, HudLayout.Small, Ink, shadow: false);
        var desc = _business.IsManagerAlive(ops.Ticker)
            ? Company?.ManagerTraitDescEn ?? ""
            : "Covering until somebody permanent turns up. Things run fine.";
        var lines = t.Wrap(desc, HudLayout.Tiny, Manager.Right - x - 4);
        for (var i = 0; i < lines.Count && i < 3; i++)
            t.Draw(lines[i], x, Manager.Y + 14 + i * 7, HudLayout.Tiny, Muted, shadow: false);

        var label = ops.ActiveMemoId is not null && _business.Config.Memo(ops.ActiveMemoId) is { } memo
            ? $"Message: {memo.TitleEn}"
            : "No messages";
        var w = MessageBtn.Width - 14;
        while (label.Length > 4 && t.Measure(label, HudLayout.Tiny) > w)
            label = label[..^2] + "…";
        t.Draw(label, MessageBtn.X + 5, MessageBtn.Y + 5.5f, HudLayout.Tiny,
            ops.ActiveMemoId is not null ? Palette.Named("cream") : Palette.Named("ash"), shadow: ops.ActiveMemoId is not null);
    }
}
