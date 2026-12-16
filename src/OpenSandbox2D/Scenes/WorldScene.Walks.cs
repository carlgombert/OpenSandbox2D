using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.Scenes;

/// <summary>Lead walks (content/story/walks.json): friends who walk you somewhere and wait when you fall behind.</summary>
public sealed partial class WorldScene
{
    private WalkRun? _walkRun;
    private float _walkCheck;

    /// <summary>The walk the story wants on this map now, or null.</summary>
    public Func<WalkDef?>? WalkFor { get; set; }

    /// <summary>How far each walk got (route points passed), kept across maps so a walk picks up where it was.</summary>
    public IDictionary<string, int>? WalkProgress { get; set; }

    private bool IsHiddenByWalk(string npcId) => _walkRun is { Active: true } run && run.Hides(npcId);

    /// <summary>The real person a walk stand-in plays (so a cutscene actor for them hides the stand-in too).</summary>
    private string WalkRealId(string npcId) => _walkRun?.RealIdOf(npcId) ?? npcId;

    private void UpdateWalk(float dt)
    {
        _walkCheck -= dt;
        if (_walkCheck <= 0f)
            SyncWalk();
        if (_walkRun is not { Active: true } run)
            return;
        run.Update(dt, _map, _player);
        if (WalkProgress is not null)
            WalkProgress[run.Def.Id] = run.RoutePassed;
        while (run.TakeBark() is { } bark)
        {
            if (_npcWorld.GetAgent(bark.NpcId) is { } agent)
                agent.Brain.ActiveBark = new NpcBark(bark.Text, BarkKind.Social, 3.4f);
        }
    }

    private void SyncWalk()
    {
        _walkCheck = 0.25f;
        var want = WalkFor?.Invoke();
        if (_walkRun is not null && (want is null || !string.Equals(want.Id, _walkRun.Def.Id, StringComparison.OrdinalIgnoreCase)))
            StopWalk();
        if (_walkRun is null && want is not null && string.Equals(want.Map, _map.Id, StringComparison.OrdinalIgnoreCase))
        {
            _walkRun = new WalkRun(want);
            var from = WalkProgress is not null && WalkProgress.TryGetValue(want.Id, out var p) ? p : 0;
            _walkRun.Start(_map, _npcWorld, from);
            RefreshVisibleNpcs();
        }
    }

    private void StopWalk()
    {
        _walkRun?.Stop(_npcWorld);
        _walkRun = null;
        RefreshVisibleNpcs();
    }
}
