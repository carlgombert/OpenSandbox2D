using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Business;
using OpenSandbox2D.Rendering;
using static OpenSandbox2D.Ui.Business.OwnerLayout;

namespace OpenSandbox2D.Ui.Business;

/// <summary>The Jobs, Projects and Partners pages.</summary>
public sealed partial class OwnerApp
{
    private const int MaxCards = 3;

    private enum JobState { Open, Active, DoneToday, Busy, SoloOnly }

    private JobState StateOf(BusinessJobDef job, CompanyOpsState ops)
    {
        if (string.Equals(ops.ActiveJobId, job.Id, StringComparison.OrdinalIgnoreCase))
            return JobState.Active;
        if (_business.IsJobDoneToday(ops.Ticker, job.Id))
            return JobState.DoneToday;
        if (!_jobsRun())
            return JobState.SoloOnly;
        return _business.ActiveJobOf(Pid) is not null ? JobState.Busy : JobState.Open;
    }

    // ------------------------------------------------------------------ jobs

    private void UpdateJobs(in UiInput ui, CompanyOpsState ops)
    {
        var jobs = _business.JobOffers(ops.Ticker);
        for (var i = 0; i < jobs.Count && i < MaxCards; i++)
        {
            var state = StateOf(jobs[i], ops);
            if (ui.Clicked(JobButton(i)) && state is JobState.Open or JobState.Active)
            {
                var res = _startJob(ops.Ticker, jobs[i].Id);
                if (!res.Ok)
                    NotifyActionResult(res);
                else
                    _sfx?.Play(WorldSfx.UiOpen);
                return;
            }
            if (state == JobState.Active && ui.Clicked(JobDrop(i)))
            {
                NotifyActionResult(_execute(ops.Ticker, BusinessActionKind.CancelJob, jobs[i].Id, 0));
                return;
            }
        }
    }

    private void JobsPixels(SpriteBatch sb, UiPainter p, CompanyOpsState ops)
    {
        var jobs = _business.JobOffers(ops.Ticker);
        for (var i = 0; i < jobs.Count && i < MaxCards; i++)
        {
            var job = jobs[i];
            var c = JobCard(i);
            var state = StateOf(job, ops);
            p.Rect(sb, c.X + 1, c.Y + 1, c.Width, c.Height, Palette.Black * 0.15f);
            p.Rect(sb, c, state == JobState.DoneToday ? Color.Lerp(Card, Palette.Named("fog"), 0.5f) : Card);
            p.Rect(sb, c.X, c.Y, 3, c.Height, state == JobState.Active ? Palette.Named("signalgreen") : Accent);

            var iconBox = new Rectangle(c.X + 8, c.Y + 7, 26, 26);
            p.Rect(sb, iconBox, Primary);
            var icon = job.Kind == BusinessJobKind.Shift && Company?.Products.Count > 0 ? Company.Products[0].Icon : job.Icon;
            ProductIcons.Draw(sb, p, icon, iconBox);

            var btn = JobButton(i);
            var enabled = state is JobState.Open or JobState.Active;
            ButtonPixels(sb, p, btn, enabled, state == JobState.Active ? Palette.Named("jade") : Primary);
            if (state == JobState.Active)
                ButtonPixels(sb, p, JobDrop(i), true, Palette.Named("gunsmoke"));
            if (state == JobState.DoneToday)
                p.Sprite(sb, "ui_star_full", btn.X - 14, btn.Y + 3);
        }
    }

    private void JobsText(in UiText t, CompanyOpsState ops)
    {
        var jobs = _business.JobOffers(ops.Ticker);
        if (jobs.Count == 0)
        {
            var why = _business.IsRegionalTicker(ops.Ticker)
                ? "This company works out of town. There's nothing for the owner to do on site; the safe fills on its own."
                : "Nothing on the board today. The safe fills on its own.";
            PageNote(in t, why);
            return;
        }

        for (var i = 0; i < jobs.Count && i < MaxCards; i++)
        {
            var job = jobs[i];
            var c = JobCard(i);
            var state = StateOf(job, ops);
            var x = c.X + 40;
            t.Draw(job.Kind == BusinessJobKind.Shift ? "SHIFT" : "ERRAND", x, c.Y + 4, 4.5f, Color.Lerp(Accent, Palette.Black, 0.35f), shadow: false);
            t.Draw(job.TitleEn, x + 26, c.Y + 3, HudLayout.Small, Ink, shadow: false);

            var lines = t.Wrap(job.PitchEn, HudLayout.Tiny, c.Right - x - 6);
            for (var l = 0; l < lines.Count && l < 2; l++)
                t.Draw(lines[l], x, c.Y + 13 + l * 7, HudLayout.Tiny, Muted, shadow: false);

            var reward = job.Kind == BusinessJobKind.Shift ? $"up to +${job.Pay}" : $"+${job.Pay}";
            t.Draw($"{job.WhereEn}", x, c.Bottom - 18, HudLayout.Tiny, Ink, shadow: false);
            t.Draw($"{reward} · +{job.Buzz} buzz", x, c.Bottom - 10, HudLayout.Tiny, Color.Lerp(Accent, Palette.Black, 0.45f), shadow: false);

            var btn = JobButton(i);
            var label = state switch
            {
                JobState.Active => "Show the way",
                JobState.DoneToday => "Done today",
                JobState.Busy => "On another job",
                JobState.SoloOnly => "Solo games only",
                _ => "Take the job"
            };
            var enabled = state is JobState.Open or JobState.Active;
            t.Draw(label, btn.Center.X, btn.Y + 5, HudLayout.Tiny, enabled ? Palette.Named("cream") : Palette.Named("ash"),
                TextAlign.Center, shadow: enabled);
            if (state == JobState.Active)
                t.Draw("Drop", JobDrop(i).Center.X, JobDrop(i).Y + 5, HudLayout.Tiny, Palette.Named("cream"), TextAlign.Center);
        }

        if (jobs.Count < MaxCards)
            t.Draw("New jobs every morning. More open up as the place earns stars.", Page.Center.X, JobCard(jobs.Count).Y + 8,
                HudLayout.Tiny, Muted, TextAlign.Center, shadow: false);
    }

    // ------------------------------------------------------------------ projects

    private IReadOnlyList<BusinessUpgradeDef> Projects(CompanyOpsState ops) =>
        _business.Config.UpgradesFor(ops.Ticker).OrderBy(u => u.MinStars).ThenBy(u => u.Cost).ToList();

    private void UpdateProjects(in UiInput ui, CompanyOpsState ops)
    {
        var list = Projects(ops);
        for (var i = 0; i < list.Count && i < MaxCards; i++)
        {
            if (ui.Clicked(ProjectButton(i)) && !ops.BoughtUpgradeIds.Contains(list[i].Id) && ops.Stars >= list[i].MinStars)
            {
                NotifyActionResult(_execute(ops.Ticker, BusinessActionKind.BuyProject, list[i].Id, 0));
                return;
            }
        }
    }

    private void ProjectsPixels(SpriteBatch sb, UiPainter p, CompanyOpsState ops)
    {
        var list = Projects(ops);
        for (var i = 0; i < list.Count && i < MaxCards; i++)
        {
            var up = list[i];
            var c = ProjectCard(i);
            var built = ops.BoughtUpgradeIds.Contains(up.Id);
            var open = ops.Stars >= up.MinStars;
            p.Rect(sb, c.X + 1, c.Y + 1, c.Width, c.Height, Palette.Black * 0.15f);
            p.Rect(sb, c, open || built ? Card : Color.Lerp(Card, Palette.Named("fog"), 0.6f));
            p.Rect(sb, c.X, c.Y, 3, c.Height, built ? Palette.Named("signalgreen") : Accent);
            for (var s = 0; s < up.MinStars; s++)
                p.Sprite(sb, open ? "ui_star_full" : "ui_star_empty", c.X + 8 + s * 11, c.Y + 5);
            var cost = _business.EffectiveUpgradeCost(Pid, up.Cost);
            var afford = ops.Treasury + _getCash() >= cost;
            ButtonPixels(sb, p, ProjectButton(i), !built && open && afford, Primary);
        }
    }

    private void ProjectsText(in UiText t, CompanyOpsState ops)
    {
        var list = Projects(ops);
        if (list.Count == 0)
        {
            PageNote(in t, "Nothing to build here yet.");
            return;
        }

        for (var i = 0; i < list.Count && i < MaxCards; i++)
        {
            var up = list[i];
            var c = ProjectCard(i);
            var built = ops.BoughtUpgradeIds.Contains(up.Id);
            var open = ops.Stars >= up.MinStars;
            var x = c.X + 8;
            t.Draw(up.NameEn, x + up.MinStars * 11 + 4, c.Y + 5, HudLayout.Small, Ink, shadow: false);
            var lines = t.Wrap(up.DescriptionEn, HudLayout.Tiny, c.Width - 16);
            for (var l = 0; l < lines.Count && l < 2; l++)
                t.Draw(lines[l], x, c.Y + 17 + l * 7, HudLayout.Tiny, Muted, shadow: false);
            var note = up.WorldProps.Count > 0 ? "You'll see it in the shop. +10% a day, +40 buzz." : "+10% a day, +40 buzz.";
            t.Draw(note, x, c.Bottom - 10, HudLayout.Tiny, Color.Lerp(Accent, Palette.Black, 0.45f), shadow: false);

            var cost = _business.EffectiveUpgradeCost(Pid, up.Cost);
            var label = built ? "Built" : !open ? $"Needs {up.MinStars} stars" : $"Build ${cost}";
            var b = ProjectButton(i);
            var enabled = !built && open && ops.Treasury + _getCash() >= cost;
            t.Draw(label, b.Center.X, b.Y + 5, HudLayout.Tiny, enabled ? Palette.Named("cream") : Palette.Named("ash"), TextAlign.Center, shadow: enabled);
        }
    }

    // ------------------------------------------------------------------ partners

    private void UpdatePartners(in UiInput ui, CompanyOpsState ops)
    {
        if (ui.Clicked(VisitorsBtn))
            NotifyActionResult(_execute(ops.Ticker, BusinessActionKind.ToggleAllowVisitors, null, 0));
    }

    private const int PartnerRows = 5;
    private const int PartnerRowH = 24;

    /// <summary>Partner rows: pairs the player already runs, then companies that would pair with this one.</summary>
    private List<(bool Active, string Title, string Line, string? Ticker)> PartnerList(CompanyOpsState ops)
    {
        var rows = new List<(bool, string, string, string?)>();
        foreach (var syn in _business.GetActiveSynergiesForPlayer(Pid))
            rows.Add((true, syn.TitleEn, $"{syn.FromTicker} + {syn.ToTicker} · {syn.DescriptionEn}", null));
        foreach (var (ticker, title) in _business.PotentialPartners(Pid, ops.Ticker, PartnerRows))
        {
            var name = _market.Config.Stock(ticker)?.NameEn ?? ticker;
            rows.Add((false, name, $"{title} · run it too for +5% a day", ticker));
        }
        return rows.Take(PartnerRows).ToList();
    }

    private static Rectangle PartnerRow(int i) => new(Page.X + 4, Page.Y + 34 + i * (PartnerRowH + 3), Page.Width - 8, PartnerRowH);

    private void PartnersPixels(SpriteBatch sb, UiPainter p, CompanyOpsState ops)
    {
        var rows = PartnerList(ops);
        for (var i = 0; i < rows.Count; i++)
        {
            var r = PartnerRow(i);
            p.Rect(sb, r, rows[i].Active ? Card : Color.Lerp(Card, Paper, 0.6f));
            p.Rect(sb, r.X, r.Y, 3, r.Height, rows[i].Active ? Palette.Named("signalgreen") : Palette.Named("ash"));
            if (rows[i].Ticker is { } t)
            {
                var def = _business.Config.Company(t);
                var box = new Rectangle(r.X + 7, r.Y + 3, 18, 18);
                p.Rect(sb, box, Palette.Named(def?.Brand.Primary ?? "graphite"));
                if (def?.Products.Count > 0 && !def.IsRegional)
                    ProductIcons.Draw(sb, p, def.Products[0].Icon, box);
            }
            else if (rows[i].Active)
                p.Sprite(sb, "ui_star_full", r.X + 10, r.Y + 7);
        }
        ButtonPixels(sb, p, VisitorsBtn, true, ops.AllowCoopVisitors ? Palette.Named("jade") : Palette.Named("gunsmoke"));
    }

    private void PartnersText(in UiText t, CompanyOpsState ops)
    {
        var owned = Owned;
        var daily = owned.Sum(o => _business.DailyProfit(o.Ticker));
        t.Draw($"You run {owned.Count} {(owned.Count == 1 ? "company" : "companies")} · about ${daily} a day into their safes",
            Page.X + 8, Page.Y + 6, HudLayout.Small, Ink, shadow: false);
        t.Draw("Companies that trade with each other, or used to compete, work as partners: +5% a day each.",
            Page.X + 8, Page.Y + 18, HudLayout.Tiny, Muted, shadow: false);

        var rows = PartnerList(ops);
        for (var i = 0; i < rows.Count; i++)
        {
            var r = PartnerRow(i);
            var x = r.X + 30;
            if (rows[i].Ticker is { } tk && _business.Config.Company(tk) is not { IsRegional: false, Products.Count: > 0 })
                t.Draw(tk.Length > 4 ? tk[..4] : tk, r.X + 16, r.Y + 9, 4.5f, Palette.Named("cream"), TextAlign.Center);
            t.Draw(rows[i].Title, x, r.Y + 3, HudLayout.Small, rows[i].Active ? Ink : Muted, shadow: false);
            var line = rows[i].Line;
            while (line.Length > 8 && t.Measure(line, HudLayout.Tiny) > r.Right - x - 4)
                line = line[..^2] + "…";
            t.Draw(line, x, r.Y + 13, HudLayout.Tiny, Muted, shadow: false);
        }
        if (rows.Count == 0)
            t.Draw("Nothing pairs with this company.", Page.Center.X, Page.Y + 70, HudLayout.Small, Muted, TextAlign.Center, shadow: false);

        t.Draw(ops.AllowCoopVisitors ? "Friends can visit: on" : "Friends can visit: off", VisitorsBtn.Center.X, VisitorsBtn.Y + 5,
            HudLayout.Tiny, Palette.Named("cream"), TextAlign.Center);
        t.Draw("Co-op: let friends into this office.", Page.X + 8, VisitorsBtn.Y + 5, HudLayout.Tiny, Muted, shadow: false);
    }

    // ------------------------------------------------------------------ shared

    private void ButtonPixels(SpriteBatch sb, UiPainter p, Rectangle r, bool enabled, Color fill)
    {
        var hover = enabled && Over(r);
        p.Rect(sb, r.X + 1, r.Y + 1, r.Width, r.Height, Palette.Black * 0.3f);
        p.Rect(sb, r, enabled ? (hover ? Color.Lerp(fill, Palette.White, 0.2f) : fill) : Palette.Named("fog"));
        p.Rect(sb, r.X, r.Bottom - 2, r.Width, 2, Palette.Black * (enabled ? 0.3f : 0.1f));
    }

    private void PageNote(in UiText t, string text)
    {
        var lines = t.Wrap(text, HudLayout.Small, Page.Width - 30);
        for (var i = 0; i < lines.Count; i++)
            t.Draw(lines[i], Page.Center.X, Page.Y + 60 + i * 10, HudLayout.Small, Muted, TextAlign.Center, shadow: false);
    }
}
