namespace OpenSandbox2D.World;

/// <summary>
/// A painted backdrop (sky, clouds, distant mountains) behind the map's north edge.
/// Rows above <see cref="HorizonRow"/> are not ground: they bake transparent and the backdrop shows through.
/// </summary>
public sealed record MapBackdrop(string Id, int HorizonRow)
{
    public int HorizonPixel(int tileSize) => HorizonRow * tileSize;

    public bool IsSky(int ty) => ty < HorizonRow;
}
