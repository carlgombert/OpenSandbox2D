using OpenSandbox2D.Scenes;
using OpenSandbox2D.World.Stacks;

namespace OpenSandbox2D;

/// <summary>The rolling stacks (content/data/stacks.json): which map has a bank, and when its operator works.</summary>
public partial class Game1
{
    private StacksCatalog _stacks = StacksCatalog.Empty;

    private void LoadStacks() =>
        _stacks = StacksCatalog.LoadFromFile(Path.Combine(_repoRoot, "content", "data", "stacks.json"));

    private void WireStacks(WorldScene world)
    {
        // a LAN game does not sync the carriages, so they stay where they start
        world.StacksEnabled = () => !LanActive;
        world.StacksOperatorWorking = op => StoryRuns && _storyState is not null && op.When.Evaluate(_storyState);
        world.InstallStacks(_stacks.ForMap(world.Map.Id));
    }
}
