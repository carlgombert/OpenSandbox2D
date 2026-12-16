using OpenSandbox2D.Scenes;
using OpenSandbox2D.Story;

namespace OpenSandbox2D;

/// <summary>
/// People the story keeps dead (content/story/deaths.json, <see cref="StoryDeaths"/>). While a rule holds its person
/// is a body at the rule's tile (laid there if a save or a respawn brought them back) and never respawns; when it
/// stops holding they get up on their schedule. Morrie stays on the Como Tap floor until the clinic clones him.
/// </summary>
public partial class Game1
{
    private StoryDeaths _storyDeaths = StoryDeaths.Empty;

    /// <summary>Lead walks (content/story/walks.json) and how far each got this session.</summary>
    private StoryWalks _storyWalks = StoryWalks.Empty;
    private readonly Dictionary<string, int> _walkProgress = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>People a rule has held dead this session: they are revived once their rule lets go.</summary>
    private readonly HashSet<string> _storyHeldDead = new(StringComparer.OrdinalIgnoreCase);

    private bool KeepsDeadNow(string npcId) =>
        StoryRuns && _storyDeaths.KeepsDead(npcId, _storyState, _mode == GameMode.Story);

    private void LoadStoryDeaths(string storyDir) =>
        _storyDeaths = StoryDeaths.LoadFromFile(Path.Combine(storyDir, "deaths.json"));

    /// <summary>Every frame, before the town ticks: hold the dead down, and let go of the ones whose rule ended.</summary>
    private void SyncStoryDeaths()
    {
        if (_npcWorld is null || _storyState is null || _storyDeaths.Rules.Count == 0)
            return;
        _npcWorld.KeepDead = KeepsDeadNow;
        foreach (var rule in _storyDeaths.Rules)
        {
            var npc = _npcWorld.Find(rule.NpcId);
            if (npc is null)
                continue;
            if (StoryRuns && StoryDeaths.Holds(rule, _storyState, _mode == GameMode.Story))
            {
                if (!npc.IsDead || (npc.BodyDamage.Severed & rule.Severed) != rule.Severed)
                {
                    var wasAlive = !npc.IsDead;
                    _npcWorld.LayDead(rule.NpcId, rule.Map, rule.X, rule.Y, rule.Severed);
                    if (wasAlive)
                        _log.Info($"Story death: {rule.NpcId} laid at {rule.Map} ({rule.X}, {rule.Y})");
                    if (_scenes.Current is WorldScene w)
                        w.RefreshVisibleNpcs();
                }

                _storyHeldDead.Add(rule.NpcId);
            }
            else if (_storyHeldDead.Remove(rule.NpcId) && npc.IsDead)
            {
                _npcWorld.ReviveNpc(rule.NpcId, _clock.Hour, _storyState);
                _log.Info($"Story death over: {rule.NpcId} is back");
                if (_scenes.Current is WorldScene w)
                    w.RefreshVisibleNpcs();
            }
        }
    }
}
