namespace OpenSandbox2D.NpcAi;

public interface IWalkGrid
{
    int Width { get; }
    int Height { get; }
    bool IsBlocked(int tx, int ty);
}
