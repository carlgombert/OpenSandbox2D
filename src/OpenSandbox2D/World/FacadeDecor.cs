namespace OpenSandbox2D.World;

/// <summary>Map-authored window/trim overlay anchored at a structure tile.</summary>
public readonly struct FacadeDecor
{
    public int X { get; }
    public int Y { get; }
    public string Id { get; }

    public FacadeDecor(int x, int y, string id)
    {
        X = x;
        Y = y;
        Id = id;
    }
}
