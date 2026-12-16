namespace OpenSandbox2D.World;

/// <summary>World-pixel AABB used for prop (non-tile) collision.</summary>
public readonly struct WorldSolidBox
{
    public float X { get; }
    public float Y { get; }
    public float W { get; }
    public float H { get; }

    public WorldSolidBox(float x, float y, float w, float h)
    {
        X = x;
        Y = y;
        W = w;
        H = h;
    }

    public float Right => X + W;
    public float Bottom => Y + H;

    public bool Intersects(float ox, float oy, float ow, float oh) =>
        ox < Right && ox + ow > X && oy < Bottom && oy + oh > Y;
}
