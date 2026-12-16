namespace OpenSandbox2D.Cutscene;

/// <summary>
/// Walks a cutscene character (actor, player, or live NPC) along a path of tile waypoints at a steady,
/// natural walking speed, facing the direction of travel during each segment and turning to the optional
/// ending pose only upon arrival. Pure C#.
/// </summary>
public sealed class CutscenePathWalker
{
    /// <summary>Normal NPC walk speed in tiles/sec (46 px/s at 16 px/tile, matching NpcLocomotion.WalkSpeed).</summary>
    public const float DefaultWalkSpeed = 46f / 16f;
    public const float StrollSpeed = 32f / 16f;
    public const float HurrySpeed = 58f / 16f;

    private readonly List<(float X, float Y)> _waypoints = new();
    private int _index;
    private float _speed;
    private float _x;
    private float _y;
    private string _facing = "south";
    private string? _endFacing;
    private bool _done;

    public float X => _x;
    public float Y => _y;
    public string Facing => _facing;
    public bool Done => _done;

    public void Init(
        float startX,
        float startY,
        float goalX,
        float goalY,
        float durationSeconds,
        string? endFacing,
        string? pace,
        bool direct,
        bool allowBlockedGoal,
        Func<float, float, float, float, bool, IReadOnlyList<(float X, float Y)>?>? findPath)
    {
        _waypoints.Clear();
        _index = 0;
        _x = startX;
        _y = startY;
        _endFacing = endFacing;
        _done = false;

        // Explicit zero duration is an instant staging snap (no walking or pathfinding).
        if (durationSeconds is >= 0f and <= 0.0001f && string.IsNullOrWhiteSpace(pace))
        {
            _x = goalX;
            _y = goalY;
            _facing = endFacing ?? InferFacing(goalX - startX, goalY - startY, _facing);
            _done = true;
            return;
        }

        var usedPathfinder = false;
        if (!direct && findPath is not null)
        {
            var found = findPath(startX, startY, goalX, goalY, allowBlockedGoal);
            if (found is { Count: > 0 })
            {
                for (var i = 0; i < found.Count; i++)
                    _waypoints.Add(found[i]);
                usedPathfinder = true;
            }
        }

        if (_waypoints.Count == 0)
            _waypoints.Add((goalX, goalY));

        var totalDist = ComputePolylineLength(startX, startY, _waypoints);
        if (totalDist <= 0.001f)
        {
            var last = _waypoints[^1];
            _x = last.X;
            _y = last.Y;
            _facing = endFacing ?? _facing;
            _done = true;
            return;
        }

        _speed = ResolveSpeed(totalDist, durationSeconds, pace, usedPathfinder);
        _facing = InferFacing(_waypoints[0].X - _x, _waypoints[0].Y - _y, endFacing ?? _facing);
    }

    /// <summary>Advances by <paramref name="dt"/> seconds; returns true once the character arrives.</summary>
    public bool Step(float dt)
    {
        if (_done)
            return true;

        var remaining = Math.Max(0f, dt) * _speed;
        while (_index < _waypoints.Count)
        {
            var (tx, ty) = _waypoints[_index];
            var dx = tx - _x;
            var dy = ty - _y;
            var dist = MathF.Sqrt(dx * dx + dy * dy);

            if (dist <= 0.0005f)
            {
                _x = tx;
                _y = ty;
                _index++;
                continue;
            }

            _facing = InferFacing(dx, dy, _facing);

            if (remaining >= dist)
            {
                _x = tx;
                _y = ty;
                remaining -= dist;
                _index++;
                continue;
            }

            if (remaining > 0f)
            {
                _x += dx / dist * remaining;
                _y += dy / dist * remaining;
            }

            return false;
        }

        _done = true;
        if (!string.IsNullOrWhiteSpace(_endFacing))
            _facing = _endFacing!;
        return true;
    }

    private static float ResolveSpeed(float totalDist, float durationSeconds, string? pace, bool usedPathfinder)
    {
        if (!string.IsNullOrWhiteSpace(pace))
        {
            return pace.Trim().ToLowerInvariant() switch
            {
                "stroll" or "slow" => StrollSpeed,
                "hurry" or "brisk" or "fast" => HurrySpeed,
                _ => DefaultWalkSpeed
            };
        }

        // No explicit duration: walk at natural NPC walk speed.
        if (durationSeconds < 0f)
            return DefaultWalkSpeed;

        var requestedSpeed = totalDist / MathF.Max(0.001f, durationSeconds);

        // When running with real map pathfinding, never sprint above normal walk speed even if an A* detour is longer.
        // Allow slower dramatic walks (e.g. strolls) if the script asked for a longer duration.
        if (usedPathfinder)
            return Math.Clamp(requestedSpeed, StrollSpeed * 0.5f, DefaultWalkSpeed);

        return requestedSpeed;
    }

    private static float ComputePolylineLength(float startX, float startY, List<(float X, float Y)> pts)
    {
        var total = 0f;
        var px = startX;
        var py = startY;
        for (var i = 0; i < pts.Count; i++)
        {
            total += MathF.Sqrt((pts[i].X - px) * (pts[i].X - px) + (pts[i].Y - py) * (pts[i].Y - py));
            px = pts[i].X;
            py = pts[i].Y;
        }

        return total;
    }

    private static string InferFacing(float dx, float dy, string fallback)
    {
        if (MathF.Abs(dx) < 0.001f && MathF.Abs(dy) < 0.001f)
            return fallback;
        return MathF.Abs(dx) >= MathF.Abs(dy)
            ? (dx >= 0f ? "east" : "west")
            : (dy >= 0f ? "south" : "north");
    }
}
