namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Reusable generation-stamped scratch buffers for zero-allocation A* pathfinding and
/// bounded tactical floods. Single-threaded host sim shares one instance across NPCs.
/// </summary>
public sealed class NavScratch
{
    public int[] SeenGen = Array.Empty<int>();
    public int[] ClosedGen = Array.Empty<int>();
    public float[] GScore = Array.Empty<float>();
    public int[] CameFrom = Array.Empty<int>();
    public int[] StepDist = Array.Empty<int>();
    public PriorityQueue<int, float> OpenHeap { get; } = new();
    public Queue<int> BfsQueue { get; } = new();
    public List<ReachableTile> FloodBuffer { get; } = new(512);
    public List<(int X, int Y)> PathBuffer { get; } = new(64);
    public int CurrentGen { get; private set; }

    public int NextGeneration(int cellCount)
    {
        if (SeenGen.Length < cellCount)
        {
            var size = Math.Max(cellCount, Math.Max(256, SeenGen.Length * 2));
            SeenGen = new int[size];
            ClosedGen = new int[size];
            GScore = new float[size];
            CameFrom = new int[size];
            StepDist = new int[size];
            CurrentGen = 0;
        }

        if (CurrentGen == int.MaxValue)
        {
            Array.Clear(SeenGen);
            Array.Clear(ClosedGen);
            CurrentGen = 0;
        }

        CurrentGen++;
        OpenHeap.Clear();
        BfsQueue.Clear();
        return CurrentGen;
    }
}
