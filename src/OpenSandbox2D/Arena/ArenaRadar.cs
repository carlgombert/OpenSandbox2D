using OpenSandbox2D.Combat;

namespace OpenSandbox2D.Arena;

public sealed record RadarPing(float X, float Y, string ShooterKey, float Age, float Duration, bool FromUav);

public sealed record RadarDangerZone(float X, float Y, float Radius, float Remaining, float Total);

/// <summary>
/// Corner Tactical Radar logic (pure C#):
/// - Unsuppressed gunfire (<c>LoudnessScale >= 0.50</c>) reveals the shooter as a 2.4s fading red ping.
/// - Suppressed &amp; silent weapons (AS Val, PB Silenced, Crossbow, Knives) stay off radar completely.
/// - Active UAV Recon sweeps reveal all living enemies every 2.0s unless they carry the <c>Ghost</c> perk.
/// </summary>
public sealed class ArenaRadar
{
    public const float GunshotLoudnessThreshold = 0.50f;
    public const float GunshotPingDuration = 2.4f;
    public const float UavPingDuration = 1.6f;
    public const float UavSweepInterval = 2.0f;

    private readonly List<RadarPing> _pings = new();
    private float _uavSweepTimer;

    public IReadOnlyList<RadarPing> Pings => _pings;

    public void Clear()
    {
        _pings.Clear();
        _uavSweepTimer = 0f;
    }

    public bool RecordShot(string shooterKey, float x, float y, Weapon? weapon)
    {
        if (weapon is null || weapon.IsSuppressed || weapon.IsMelee || weapon.LoudnessScale < GunshotLoudnessThreshold)
            return false;

        // Refresh existing gunshot ping from same shooter so automatic fire doesn't flood the list
        for (int i = _pings.Count - 1; i >= 0; i--)
        {
            if (!_pings[i].FromUav && string.Equals(_pings[i].ShooterKey, shooterKey, StringComparison.OrdinalIgnoreCase))
                _pings.RemoveAt(i);
        }

        _pings.Add(new RadarPing(x, y, shooterKey, 0f, GunshotPingDuration, FromUav: false));
        return true;
    }

    public void Step(
        float dt,
        bool uavActiveForViewer,
        string viewerKey,
        ArenaTeam viewerTeam,
        bool isTeamMode,
        IReadOnlyList<ArenaCombatant> combatants)
    {
        for (int i = _pings.Count - 1; i >= 0; i--)
        {
            var p = _pings[i] with { Age = _pings[i].Age + dt };
            if (p.Age >= p.Duration)
                _pings.RemoveAt(i);
            else
                _pings[i] = p;
        }

        if (!uavActiveForViewer)
        {
            _uavSweepTimer = 0f;
            return;
        }

        _uavSweepTimer -= dt;
        if (_uavSweepTimer > 0f)
            return;

        _uavSweepTimer = UavSweepInterval;
        foreach (var c in combatants)
        {
            if (!c.Alive || string.Equals(c.Key, viewerKey, StringComparison.OrdinalIgnoreCase))
                continue;
            bool isEnemy = !isTeamMode || viewerTeam == ArenaTeam.None || c.Team != viewerTeam;
            if (!isEnemy)
                continue;
            if (c.Perk.HiddenFromUav)
                continue;

            // Replace older UAV ping for this combatant
            for (int i = _pings.Count - 1; i >= 0; i--)
            {
                if (_pings[i].FromUav && string.Equals(_pings[i].ShooterKey, c.Key, StringComparison.OrdinalIgnoreCase))
                    _pings.RemoveAt(i);
            }
            _pings.Add(new RadarPing(c.X, c.Y, c.Key, 0f, UavPingDuration, FromUav: true));
        }
    }
}
