namespace OpenSandbox2D.Combat;

/// <summary>How a body gets around, from its legs.</summary>
public enum Gait : byte
{
    /// <summary>Two legs: walk and run.</summary>
    Normal = 0,
    /// <summary>One leg: slow hops, no sprint.</summary>
    Hop = 1,
    /// <summary>No legs: dragged along on the arms.</summary>
    Crawl = 2
}
