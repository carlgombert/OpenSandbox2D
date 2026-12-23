using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Business;

/// <summary>Owner actions: projects, messages, the safe, jobs and camera moments. Host-authoritative.</summary>
public sealed partial class BusinessEngine
{
    public BusinessActionResult ExecuteAction(
        int playerId,
        string ticker,
        BusinessActionKind kind,
        string? arg,
        int intArg,
        Wallet wallet)
    {
        if (!_ops.TryGetValue(ticker, out var ops))
            return new BusinessActionResult(false, "Unknown company.");
        if (ops.OwnerPlayerId != playerId)
            return new BusinessActionResult(false, "You need more than half the shares.");

        ops.RollDay(_market.CurrentDay);

        return kind switch
        {
            BusinessActionKind.BuyProject => BuyProject(playerId, ops, arg, wallet),
            BusinessActionKind.ResolveMessage => ResolveMessage(playerId, ops, arg, wallet),
            BusinessActionKind.CollectSafe => CollectSafe(playerId, ops, wallet),
            BusinessActionKind.AcceptJob => AcceptJob(playerId, ops, arg),
            BusinessActionKind.CancelJob => CancelJob(ops),
            BusinessActionKind.CompleteJob => CompleteJob(ops, arg, intArg, wallet),
            BusinessActionKind.ClaimMoment => ClaimMoment(ops, arg),
            BusinessActionKind.ToggleAllowVisitors => ToggleVisitors(ops),
            _ => new BusinessActionResult(false, "Not available.")
        };
    }

    private BusinessActionResult BuyProject(int playerId, CompanyOpsState ops, string? id, Wallet wallet)
    {
        if (string.IsNullOrWhiteSpace(id) || _config.Upgrade(id) is not { } up ||
            !string.Equals(up.Ticker, ops.Ticker, StringComparison.OrdinalIgnoreCase))
            return new BusinessActionResult(false, "Unknown project.");
        if (ops.BoughtUpgradeIds.Contains(up.Id))
            return new BusinessActionResult(false, "Already built.");
        if (ops.Stars < up.MinStars)
            return new BusinessActionResult(false, $"Opens at {up.MinStars} stars.");

        var cost = EffectiveUpgradeCost(playerId, up.Cost);
        var (paid, cashSpent, safeSpent) = TryPayFromTreasuryThenWallet(ops, cost, wallet);
        if (!paid)
            return new BusinessActionResult(false, $"Needs ${cost} between the safe and your pocket.");

        ops.BoughtUpgradeIds.Add(up.Id);
        var buzz = AddBuzz(ops, ProjectBuzz);
        ops.AddLog($"Day {_market.CurrentDay}: Built {up.NameEn}.");
        if (_market.Config.Stock(ops.Ticker) is { } stock)
            _market.PostCustomHeadline($"{stock.NameEn} unveils new {up.NameEn.ToLowerInvariant()}", "regional", stock.Ticker, stock.SectorId);
        return new BusinessActionResult(true, $"{up.NameEn} is built. Go and see it.", -cashSpent, -safeSpent, BuzzGained: buzz);
    }

    private BusinessActionResult ResolveMessage(int playerId, CompanyOpsState ops, string? choiceId, Wallet wallet)
    {
        if (ops.ActiveMemoId is null || _config.Memo(ops.ActiveMemoId) is not { } memo)
            return new BusinessActionResult(false, "No message waiting.");
        var choice = memo.Choices.FirstOrDefault(c => string.Equals(c.Id, choiceId, StringComparison.OrdinalIgnoreCase));
        if (choice is null)
            return new BusinessActionResult(false, "Pick one of the replies.");
        if (ops.OfficePrestige < choice.MinPrestige)
            return new BusinessActionResult(false, $"Needs an office worth {choice.MinPrestige} prestige.");

        var cost = MessageChoiceCost(playerId, choice);
        var (paid, cashSpent, safeSpent) = TryPayFromTreasuryThenWallet(ops, cost, wallet);
        if (!paid)
            return new BusinessActionResult(false, $"Needs ${cost} between the safe and your pocket.");

        ops.ActiveMemoId = null;
        var buzz = AddBuzz(ops, choice.Buzz);
        ops.AddLog($"Day {_market.CurrentDay}: {memo.TitleEn}: {choice.LabelEn}");
        if (!string.IsNullOrWhiteSpace(choice.HeadlineEn) && _market.Config.Stock(ops.Ticker) is { } stock)
            _market.PostCustomHeadline(choice.HeadlineEn.Replace("{name}", stock.NameEn), "regional", stock.Ticker, stock.SectorId);
        return new BusinessActionResult(true, choice.OutcomeEn, -cashSpent, -safeSpent, BuzzGained: buzz);
    }

    /// <summary>A reply's cost; half when it buys from a company the player also controls.</summary>
    public int MessageChoiceCost(int playerId, BusinessMemoChoiceDef choice) =>
        choice.SynergyTicker is not null && _market.IsMajorityOwner(playerId, choice.SynergyTicker)
            ? (int)Math.Round(choice.Cost * 0.5)
            : choice.Cost;

    private BusinessActionResult CollectSafe(int playerId, CompanyOpsState ops, Wallet wallet)
    {
        if (ops.Treasury <= 0)
            return new BusinessActionResult(false, "The safe is empty.");
        var share = OwnerShareOfSafe(playerId, ops.Ticker);
        var total = ops.Treasury;
        ops.Treasury = 0;
        wallet.Add(share);
        ops.AddLog($"Day {_market.CurrentDay}: Paid out ${total}; your share ${share}.");
        return new BusinessActionResult(true, $"+${share} to you. The rest went to the other shareholders.", share, -total);
    }

    private BusinessActionResult AcceptJob(int playerId, CompanyOpsState ops, string? jobId)
    {
        if (string.IsNullOrWhiteSpace(jobId) || _config.Job(jobId) is not { } job ||
            !string.Equals(job.Ticker, ops.Ticker, StringComparison.OrdinalIgnoreCase))
            return new BusinessActionResult(false, "Unknown job.");
        if (ActiveJobOf(playerId) is { } current)
        {
            return current.Job.Id == job.Id
                ? new BusinessActionResult(true, $"Back to it: {job.TitleEn}.", MissionId: job.MissionId)
                : new BusinessActionResult(false, $"Finish or drop \"{current.Job.TitleEn}\" first.");
        }
        if (!JobOffers(ops.Ticker).Contains(job))
            return new BusinessActionResult(false, "That job isn't on today's board.");
        if (ops.JobsDoneToday.Contains(job.Id))
            return new BusinessActionResult(false, "Already done today. Come back tomorrow.");

        ops.ActiveJobId = job.Id;
        return new BusinessActionResult(true, $"{job.TitleEn}: {job.WhereEn}.", MissionId: job.MissionId);
    }

    private static BusinessActionResult CancelJob(CompanyOpsState ops)
    {
        if (ops.ActiveJobId is null)
            return new BusinessActionResult(false, "No job to drop.");
        ops.ActiveJobId = null;
        return new BusinessActionResult(true, "Job dropped. No harm done.");
    }

    /// <summary>
    /// Pays out a finished job. <paramref name="score"/> (0..100) is how well a shift went; errands pass 100.
    /// Wages go to the owner's pocket, buzz to the business.
    /// </summary>
    private BusinessActionResult CompleteJob(CompanyOpsState ops, string? jobId, int score, Wallet wallet)
    {
        if (ops.ActiveJobId is null || !string.Equals(ops.ActiveJobId, jobId, StringComparison.OrdinalIgnoreCase) ||
            _config.Job(ops.ActiveJobId) is not { } job)
            return new BusinessActionResult(false, "That job isn't running.");

        var grade = Math.Clamp(score, 0, 100) / 100.0;
        var pay = job.Kind == BusinessJobKind.Shift ? (int)Math.Round(job.Pay * (0.5 + 0.5 * grade)) : job.Pay;
        var buzzEarned = job.Kind == BusinessJobKind.Shift ? (int)Math.Round(job.Buzz * (0.6 + 0.6 * grade)) : job.Buzz;

        ops.ActiveJobId = null;
        ops.JobsDoneToday.Add(job.Id);
        wallet.Add(pay);
        var buzz = AddBuzz(ops, buzzEarned);
        ops.AddLog($"Day {_market.CurrentDay}: {job.TitleEn} done.");
        return new BusinessActionResult(true, $"{job.TitleEn}: +${pay}, +{buzz} buzz.", pay, BuzzGained: buzz);
    }

    private BusinessActionResult ClaimMoment(CompanyOpsState ops, string? momentId)
    {
        if (string.IsNullOrWhiteSpace(momentId) || _config.Moment(momentId) is not { } moment)
            return new BusinessActionResult(false, "Missed it.");
        if (ops.MomentsClaimed >= MomentsPerDay)
            return new BusinessActionResult(true, "Nice, but that's enough excitement for one day.");

        ops.MomentsClaimed++;
        ops.Treasury += moment.Cash;
        var buzz = AddBuzz(ops, moment.Buzz);
        var cash = moment.Cash > 0 ? $" +${moment.Cash} to the safe." : "";
        return new BusinessActionResult(true, $"+{buzz} buzz.{cash}", 0, moment.Cash, BuzzGained: buzz);
    }

    private static BusinessActionResult ToggleVisitors(CompanyOpsState ops)
    {
        ops.AllowCoopVisitors = !ops.AllowCoopVisitors;
        return new BusinessActionResult(true, ops.AllowCoopVisitors ? "Friends can use your office." : "Office is yours alone.");
    }

    public int EffectiveUpgradeCost(int playerId, int baseCost)
    {
        var discount = GetCapExDiscount(playerId);
        return Math.Max(25, (int)Math.Round(baseCost * (1.0 - discount)));
    }

    private static (bool Paid, int CashSpent, int TreasurySpent) TryPayFromTreasuryThenWallet(
        CompanyOpsState ops, int cost, Wallet wallet)
    {
        if (cost <= 0)
            return (true, 0, 0);

        var fromTreasury = Math.Min(ops.Treasury, cost);
        var remainder = cost - fromTreasury;
        if (remainder > wallet.Balance)
            return (false, 0, 0);
        if (remainder > 0 && !wallet.TrySpend(remainder))
            return (false, 0, 0);

        ops.Treasury -= fromTreasury;
        return (true, remainder, fromTreasury);
    }
}
