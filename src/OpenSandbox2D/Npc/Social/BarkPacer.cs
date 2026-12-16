namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Paces reactive overhead NPC barks across nearby crowds so automatic gunfire or panic
/// contagion never floods the screen with rapid-fire talk bubbles. Pure C#.
/// </summary>
public sealed class BarkPacer
{
    public const float DefaultCooldownSeconds = 1.8f;
    public const float DefaultRadius = 220f;
    public const float ViewportHalfWidth = 240f;
    public const float ViewportHalfHeight = 140f;

    private sealed class RecentBark
    {
        public string MapId = "";
        public float X;
        public float Y;
        public float Remaining;
    }

    private readonly List<RecentBark> _recent = new(8);

    public void Update(float dt)
    {
        if (dt <= 0f || _recent.Count == 0)
            return;

        for (var i = _recent.Count - 1; i >= 0; i--)
        {
            _recent[i].Remaining -= dt;
            if (_recent[i].Remaining <= 0f)
                _recent.RemoveAt(i);
        }
    }

    public void Clear() => _recent.Clear();

    /// <summary>
    /// True when no other nearby NPC on <paramref name="mapId"/> has spoken a reactive bark within
    /// <see cref="DefaultCooldownSeconds"/>, and (when players are present on that map) this NPC is
    /// within visible screen reach of at least one player.
    /// </summary>
    public bool CanSpeak(string mapId, float x, float y, IReadOnlyList<PlayerObservation>? players = null)
    {
        if (!IsNearAnyPlayer(mapId, x, y, players))
            return false;

        var r2 = DefaultRadius * DefaultRadius;
        for (var i = 0; i < _recent.Count; i++)
        {
            var r = _recent[i];
            if (r.Remaining <= 0f || !string.Equals(r.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            var dx = r.X - x;
            var dy = r.Y - y;
            if (dx * dx + dy * dy <= r2)
                return false;
        }

        return true;
    }

    public void RecordBark(string mapId, float x, float y, float cooldownSeconds = DefaultCooldownSeconds)
    {
        if (cooldownSeconds <= 0f)
            return;

        // Refresh an existing close-by entry instead of growing the list under sustained fire.
        const float mergeR2 = 64f * 64f;
        for (var i = 0; i < _recent.Count; i++)
        {
            var r = _recent[i];
            if (!string.Equals(r.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            var dx = r.X - x;
            var dy = r.Y - y;
            if (dx * dx + dy * dy <= mergeR2)
            {
                r.X = x;
                r.Y = y;
                r.Remaining = MathF.Max(r.Remaining, cooldownSeconds);
                return;
            }
        }

        _recent.Add(new RecentBark
        {
            MapId = mapId,
            X = x,
            Y = y,
            Remaining = cooldownSeconds
        });
    }

    private static bool IsNearAnyPlayer(string mapId, float x, float y, IReadOnlyList<PlayerObservation>? players)
    {
        if (players is null || players.Count == 0)
            return true;

        var anyOnMap = false;
        for (var i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (!string.Equals(p.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            anyOnMap = true;
            if (MathF.Abs(p.X - x) <= ViewportHalfWidth && MathF.Abs(p.Y - y) <= ViewportHalfHeight)
                return true;
        }

        return !anyOnMap;
    }
}
