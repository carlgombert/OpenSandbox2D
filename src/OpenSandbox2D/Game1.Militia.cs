using OpenSandbox2D.Arena;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Police;
using OpenSandbox2D.Scenes;

namespace OpenSandbox2D;

/// <summary>
/// Host glue for the 5-star neural militia: loads the arena policy for <see cref="MilitiaNeuralController"/>,
/// attaches the controller to each new <see cref="NpcAi.NpcWorld"/>, and handles the <c>militia</c> debug command.
/// With no policy file the neural units fight with the scripted tactics. Only the host ticks NPCs, so only the host
/// runs inference. The Spetsnaz look (<c>militia_spetsnaz</c>) is a baked character sheet: Spetsnaz armour and a
/// balaclava from the player look layers.
/// </summary>
public partial class Game1
{
    private MilitiaNeuralController? _militiaNeural;

    private void InitMilitia()
    {
        var path = Path.Combine(_dataDir, "arena_neural_policy.json");
        var policy = ArenaNeuralPolicy.TryLoadFromFile(path, out var error);
        if (policy is null)
        {
            _log.Info($"Militia: neural policy unavailable ({error}); 5-star units use scripted tactics");
        }
        else
        {
            _militiaNeural = new MilitiaNeuralController(policy, _weapons);
            _log.Info($"Militia: neural policy layout {policy.Layout} gen {policy.Generation} drives 5-star units");
        }
        AttachMilitiaNeural();
    }

    /// <summary>Call after every new <see cref="NpcAi.NpcWorld"/> (new game, load).</summary>
    private void AttachMilitiaNeural()
    {
        _militiaNeural?.ForgetAll();
        if (_npcWorld is not null)
            _npcWorld.NeuralMilitia = _militiaNeural;
    }

    /// <summary><c>militia</c> status, <c>militia 5</c> wanted 5 now, <c>militia nn on|off</c> policy vs scripted.</summary>
    private string OnConsoleMilitia(string[] args)
    {
        var status = _militiaNeural is null ? "no neural policy loaded (scripted fallback)" : _militiaNeural.Describe();
        if (args.Length == 0)
            return $"militia: {status}; neural units alive {CountNeuralUnits()}";

        var sub = args[0].ToLowerInvariant();
        if (sub == "nn" && args.Length >= 2)
        {
            if (_militiaNeural is null)
                return "militia: no neural policy loaded";
            _militiaNeural.Enabled = args[1].Equals("on", StringComparison.OrdinalIgnoreCase);
            return $"militia: neural policy {(_militiaNeural.Enabled ? "on" : "off (scripted tactics)")}";
        }

        if (sub is "5" or "on" or "spawn")
        {
            if (_scenes.Current is not WorldScene world)
                return "militia: enter a world first";
            if (IsLanGuest)
                return "militia: the host runs the militia in a LAN game";
            if (!_police.Enabled)
                return "militia: police are disabled ('wanted enable')";
            var px = world.Player.X + Player.BodyWidth * 0.5f;
            var py = world.Player.Y + Player.BodyHeight * 0.5f;
            _police.SetWantedStars(world.Player.PlayerId, PoliceConfig.MaxStars, world.Map.Id, px, py, _npcWorld);
            var s = _police.GetState(world.Player.PlayerId);
            return $"militia: wanted {s.Stars}* ({s.TitleEn}); {status}";
        }

        return "usage: militia [5 | nn on | nn off]";
    }

    private int CountNeuralUnits()
    {
        var n = 0;
        foreach (var agent in _npcWorld.Agents)
            if (agent.Brain.NeuralMilitia && !agent.Entity.IsDead)
                n++;
        return n;
    }
}
