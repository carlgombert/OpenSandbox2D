using OpenSandbox2D.Audio;
using OpenSandbox2D.Business;
using OpenSandbox2D.Core;
using OpenSandbox2D.Story;
using OpenSandbox2D.Ui;

namespace OpenSandbox2D;

/// <summary>
/// Jobs an owned business offers its owner. Taking one on the office computer logs off and starts the job's
/// mission (content/story/missions/90_biz_*.json) with a marker on the map. When the mission completes the
/// owner is paid; a counter shift pays more the better it went.
/// </summary>
public partial class Game1
{
    /// <summary>Best counter-shift grade per job id, recorded when the shift minigame ends.</summary>
    private readonly Dictionary<string, int> _bizJobScores = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Jobs need the story system on this machine: solo games only (LAN co-op runs no missions).</summary>
    private bool BusinessJobsRun => !LanActive && StoryRuns && _storyState is not null;

    /// <summary>The office computer's "Take the job" / "Show the way".</summary>
    private BusinessActionResult StartBusinessJobFromDesk(string ticker, string jobId)
    {
        if (!BusinessJobsRun)
            return new BusinessActionResult(false, "Jobs run in solo games only.");

        var res = ExecuteLocalOrLanBusinessAction(ticker, BusinessActionKind.AcceptJob, jobId, 0);
        if (!res.Ok)
            return res;

        if (res.MissionId is null || Director.Find(res.MissionId) is not { } mission)
        {
            _log.Error($"Business job '{jobId}' has no mission '{res.MissionId}'");
            _business.ExecuteAction(LocalNetId, ticker, BusinessActionKind.CancelJob, null, 0, _wallet);
            return new BusinessActionResult(false, "That job isn't ready yet.");
        }

        if (StoryDirector.IsActive(mission, _storyState))
            Director.Focus(mission.Id);
        else
        {
            _bizJobScores.Remove(jobId);
            var update = Director.Replay(mission, _storyState);
            ApplyStoryEffects(update.HostEffects, seamless: false);
        }

        _log.Info($"Business job taken: {jobId} ({mission.Id})");
        _gameHud.Toast(new HudToast(res.MessageEn, "ui_bag"));
        _sfx?.Play(WorldSfx.PaperOpen);
        OnCloseComputer(new CloseComputerRequest(LocalNetId));
        return res;
    }

    /// <summary>Called when a minigame is won: keeps the grade if it was the shift of the job in hand.</summary>
    private void RecordBusinessJobScore(string minigameId, int score)
    {
        if (_business?.ActiveJobOf(LocalNetId) is not { } active)
            return;
        if (!string.Equals(minigameId, $"biz_{active.Job.Id}", StringComparison.OrdinalIgnoreCase))
            return;
        _bizJobScores[active.Job.Id] = Math.Max(score, _bizJobScores.GetValueOrDefault(active.Job.Id));
    }

    private void OnBusinessMissionCompleted(MissionCompletedEvent ev)
    {
        if (_business is null || _businessConfig.JobByMission(ev.MissionId) is not { } job)
            return;
        if (_business.ActiveJobOf(LocalNetId) is not { } active || active.Job.Id != job.Id)
            return;

        var score = job.Kind == BusinessJobKind.Shift ? _bizJobScores.GetValueOrDefault(job.Id, 50) : 100;
        _bizJobScores.Remove(job.Id);
        var res = ExecuteLocalOrLanBusinessAction(job.Ticker, BusinessActionKind.CompleteJob, job.Id, score);
        if (res.Ok)
            _gameHud.Toast(new HudToast(res.MessageEn, "ui_coin"));
        _log.Info($"Business job done: {job.Id} score {score} -> {res.MessageEn}");
    }

    /// <summary>A dropped job: take its mission off the journal and the map.</summary>
    private void StopBusinessJobMission(BusinessJobDef job)
    {
        _bizJobScores.Remove(job.Id);
        if (_storyState is null || Director.Find(job.MissionId) is not { } mission)
            return;
        _storyState.ClearFlag($"bizjob_{job.Id}_go");
        if (StoryDirector.IsActive(mission, _storyState))
            _storyState.ClearFlag(mission.ActiveFlag);
    }
}
