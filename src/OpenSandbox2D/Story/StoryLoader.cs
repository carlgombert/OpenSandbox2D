namespace OpenSandbox2D.Story;

/// <summary>Loads content/story: <c>beats.json</c> and <c>missions/*.json</c>.</summary>
public static class StoryLoader
{
    public static StoryDirector LoadFromDirectory(string storyDir)
    {
        var missions = new List<MissionDef>();
        var missionDir = Path.Combine(storyDir, "missions");
        if (Directory.Exists(missionDir))
        {
            foreach (var path in Directory.EnumerateFiles(missionDir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
                missions.Add(MissionDef.Parse(File.ReadAllText(path), Path.GetFileName(path)));
        }

        var beatsPath = Path.Combine(storyDir, "beats.json");
        var beats = File.Exists(beatsPath)
            ? StoryBeat.ParseList(File.ReadAllText(beatsPath), "beats.json")
            : Array.Empty<StoryBeat>();

        // Journal order: group first, then the "order" a file name implies (00_arrival.json, 10_...).
        return new StoryDirector(missions.OrderBy(m => m.Group), beats);
    }
}
