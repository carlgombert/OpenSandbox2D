using OpenSandbox2D.Looks;

namespace OpenSandbox2D.Arena;

public sealed class ArenaLobbyMember
{
    public int SimId { get; }
    public string Name { get; set; }
    public ArenaTeam Team { get; set; }
    public bool Ready { get; set; }
    public int LoadoutSlot { get; set; }
    public LoadoutDef Loadout { get; set; }
    public PlayerAppearance? Look { get; set; }

    public ArenaLobbyMember(int simId, string name, ArenaTeam team, LoadoutDef loadout, int loadoutSlot = 0)
    {
        SimId = simId;
        Name = name;
        Team = team;
        Loadout = loadout;
        LoadoutSlot = loadoutSlot;
    }
}

/// <summary>
/// Pre-match Arena lobby roster and settings. Both Solo and LAN walk-in players join this state
/// upon entering <c>interior_arena_lobby</c>.
/// </summary>
public sealed class ArenaLobbyState
{
    private readonly List<ArenaLobbyMember> _members = new();

    public ArenaMatchConfig Config { get; set; } = new();
    public IReadOnlyList<ArenaLobbyMember> Members => _members;

    public ArenaLobbyMember? Find(int simId) => _members.FirstOrDefault(m => m.SimId == simId);

    public ArenaLobbyMember JoinOrUpdate(int simId, string name, LoadoutDef loadout, int loadoutSlot = 0, PlayerAppearance? look = null)
    {
        var existing = Find(simId);
        if (existing is not null)
        {
            existing.Name = name;
            existing.Loadout = loadout;
            existing.LoadoutSlot = loadoutSlot;
            if (look is not null) existing.Look = look;
            return existing;
        }

        var team = PickBalancedTeam();
        var member = new ArenaLobbyMember(simId, name, team, loadout, loadoutSlot) { Look = look };
        _members.Add(member);
        return member;
    }

    /// <summary>Session over (quit to title, load): nobody is seated any more. Match settings are kept.</summary>
    public void ClearMembers() => _members.Clear();

    public bool Leave(int simId)
    {
        var idx = _members.FindIndex(m => m.SimId == simId);
        if (idx < 0) return false;
        _members.RemoveAt(idx);
        return true;
    }

    public void SetTeam(int simId, ArenaTeam team)
    {
        var m = Find(simId);
        if (m is null) return;
        m.Team = team == ArenaTeam.Bravo ? ArenaTeam.Bravo : ArenaTeam.Alpha;
    }

    public void SetReady(int simId, bool ready)
    {
        var m = Find(simId);
        if (m is not null) m.Ready = ready;
    }

    public void SetLoadout(int simId, LoadoutDef loadout, int slot)
    {
        var m = Find(simId);
        if (m is null) return;
        m.Loadout = loadout;
        m.LoadoutSlot = slot;
    }

    public bool CanStart => _members.Count >= 1 && (_members.Count + Config.BotCount) >= 2;

    public bool AllHumansReady => _members.Count > 0 && _members.All(m => m.Ready);

    public void ResetReady()
    {
        foreach (var m in _members)
            m.Ready = false;
    }

    private ArenaTeam PickBalancedTeam()
    {
        int alpha = _members.Count(m => m.Team == ArenaTeam.Alpha);
        int bravo = _members.Count(m => m.Team == ArenaTeam.Bravo);
        return alpha <= bravo ? ArenaTeam.Alpha : ArenaTeam.Bravo;
    }
}
