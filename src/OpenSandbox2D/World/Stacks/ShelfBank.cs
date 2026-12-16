namespace OpenSandbox2D.World.Stacks;

/// <summary>
/// The carriages of one stacks bank and the single open aisle between them. Asking for an aisle at another slot
/// rolls every carriage between the old gap and the new one across by one carriage width; the old aisle closes as
/// the new one opens. Positions are in tiles. Pure logic: the scene draws the carriages and makes them solid.
/// </summary>
public sealed class ShelfBank
{
    private readonly float[] _offset;

    public ShelfBank(StacksDef def)
    {
        Def = def;
        Gap = Math.Clamp(def.StartGap, 0, def.Carriages);
        _offset = new float[def.Carriages];
        for (var i = 0; i < _offset.Length; i++)
            _offset[i] = Rest(i, Gap);
    }

    public StacksDef Def { get; }

    /// <summary>The slot the aisle is open at (or opening at, while <see cref="Moving"/>).</summary>
    public int Gap { get; private set; }

    public bool Moving { get; private set; }

    public int Count => _offset.Length;

    /// <summary>Where carriage <paramref name="i"/> rests (tile offset from the bank's west end) when the gap is at <paramref name="gap"/>.</summary>
    private float Rest(int i, int gap) => i * Def.Width + (i >= gap ? Def.Width : 0);

    /// <summary>West edge of carriage <paramref name="i"/>, in map tiles.</summary>
    public float CarriageX(int i) => Def.X + _offset[i];

    /// <summary>Carriage <paramref name="i"/>'s footprint in tiles.</summary>
    public (float X, float Y, float W, float H) Rect(int i) => (CarriageX(i), Def.Y, Def.Width, Def.Depth);

    /// <summary>Centre x (tiles) of slot <paramref name="slot"/>.</summary>
    public float SlotCenterX(int slot) => Def.X + slot * Def.Width + Def.Width / 2f;

    /// <summary>The slot under map tile-x <paramref name="tileX"/> (clamped to the bank).</summary>
    public int SlotAt(float tileX) => Math.Clamp((int)MathF.Floor((tileX - Def.X) / Def.Width), 0, Def.Carriages);

    /// <summary>Is the point (tiles) inside the bank's floor, rails included?</summary>
    public bool Covers(float x, float y) => x >= Def.X && x < Def.Right && y >= Def.Y && y < Def.Bottom;

    /// <summary>
    /// The slot whose aisle leads to the point (tiles) when that aisle is shut (not open or opening), else null:
    /// somewhere you can only reach by cranking that aisle open.
    /// </summary>
    public int? ShutAisleTo(float x, float y) => Covers(x, y) && SlotAt(x) != Gap ? SlotAt(x) : null;

    /// <summary>Is the point (tiles) inside a carriage? Carriages block movement and sight.</summary>
    public bool Solid(float x, float y)
    {
        if (y < Def.Y || y >= Def.Bottom)
            return false;
        for (var i = 0; i < _offset.Length; i++)
        {
            var cx = CarriageX(i);
            if (x >= cx && x < cx + Def.Width)
                return true;
        }

        return false;
    }

    /// <summary>The carriage overlapping the box (tiles, half-open), or -1.</summary>
    public int Overlapping(float x0, float y0, float x1, float y1)
    {
        if (y1 <= Def.Y || y0 >= Def.Bottom)
            return -1;
        for (var i = 0; i < _offset.Length; i++)
        {
            var cx = CarriageX(i);
            if (x1 > cx && x0 < cx + Def.Width)
                return i;
        }

        return -1;
    }

    /// <summary>Open the aisle at <paramref name="slot"/>. False if it is already open (or opening) there.</summary>
    public bool Request(int slot)
    {
        slot = Math.Clamp(slot, 0, Def.Carriages);
        if (slot == Gap)
            return false;
        Gap = slot;
        Moving = true;
        return true;
    }

    /// <summary>Roll the carriages toward their rest positions. True on the frame they all arrive.</summary>
    public bool Update(float dt)
    {
        if (!Moving)
            return false;
        var step = Def.Speed * MathF.Max(0f, dt);
        var done = true;
        for (var i = 0; i < _offset.Length; i++)
        {
            var target = Rest(i, Gap);
            var d = target - _offset[i];
            if (MathF.Abs(d) <= step)
                _offset[i] = target;
            else
            {
                _offset[i] += MathF.Sign(d) * step;
                done = false;
            }
        }

        if (!done)
            return false;
        Moving = false;
        return true;
    }
}
