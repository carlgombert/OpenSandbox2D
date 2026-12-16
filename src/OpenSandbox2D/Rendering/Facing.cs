namespace OpenSandbox2D.Rendering;

public enum Facing
{
    South = 0,
    East = 1,
    West = 2,
    North = 3
}

/// <summary>Pure walk-cycle / facing helpers (no MonoGame types).</summary>
public static class WalkAnim
{
    public const int FrameCount = 4;
    public const float FrameDuration = 0.12f;

    public static Facing FromDelta(float dx, float dy, Facing current)
    {
        if (MathF.Abs(dx) < 0.0001f && MathF.Abs(dy) < 0.0001f)
            return current;

        // a true diagonal faces up or down: the side view is only for mostly-sideways motion
        if (MathF.Abs(dx) > MathF.Abs(dy) + 0.0001f)
            return dx > 0 ? Facing.East : Facing.West;
        return dy > 0 ? Facing.South : Facing.North;
    }

    public static Facing FromIntent(int moveX, int moveY, Facing current) =>
        FromDelta(moveX, moveY, current);

    /// <summary>
    /// Advances walk frames while moving; resets to idle frame 0 when still.
    /// </summary>
    public static void Step(
        bool moving,
        float dt,
        ref float animTime,
        ref int frame)
    {
        if (!moving)
        {
            animTime = 0f;
            frame = 0;
            return;
        }

        animTime += dt;
        while (animTime >= FrameDuration)
        {
            animTime -= FrameDuration;
            frame = (frame + 1) % FrameCount;
        }
    }
}
