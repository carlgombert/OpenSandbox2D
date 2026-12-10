using FreeTown.Aquarium;
using FreeTown.Audio;
using FreeTown.Entities;
using FreeTown.Rendering;
using FreeTown.Ui.Aquarium;
using FreeTown.World;

namespace FreeTown.Scenes;

/// <summary>Aquarium exhibits: walk up to a tank's glass panel (or the octopus tank) and watch.</summary>
public sealed partial class WorldScene
{
    /// <summary>How close (px) to an exhibit's glass the player must stand: about a step from the wall.</summary>
    private const float ExhibitReach = 14f;

    private AquariumCatalog? _aquarium;
    private AquariumScreen? _aquariumScreen;
    private bool _aquariumMode;
    private ExhibitDef? _nearbyExhibit;

    private void InitAquarium(AquariumCatalog? aquarium, SpriteFactory sprites, ISfxSink? sfx)
    {
        if (aquarium is null || !aquarium.OffersMap(_map.Id))
            return;
        _aquarium = aquarium;
        _aquariumScreen = new AquariumScreen(aquarium, sprites, sfx);
    }

    /// <summary>The exhibit whose panel or tank the player is standing at, nearest first.</summary>
    private ExhibitDef? FindNearbyExhibit()
    {
        if (_aquarium is null || _aquariumScreen is null)
            return null;

        ExhibitDef? best = null;
        var bestDist = float.MaxValue;
        var pcx = _player.X + Player.BodyWidth / 2f;
        var pcy = _player.Y + Player.BodyHeight / 2f;
        foreach (var prop in _map.Objects)
        {
            if (!_aquarium.TryGetByProp(prop.PropId, out var exhibit))
                continue;
            var def = _props.TryGet(prop.PropId, out var d, out _) ? d : null;
            if (!ReadablePropProbe.IsNear(prop, def, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight, ExhibitReach, requireReadable: false))
                continue;
            var dx = prop.X - pcx;
            var dy = prop.Y - pcy;
            var dist = dx * dx + dy * dy;
            if (dist >= bestDist)
                continue;
            bestDist = dist;
            best = exhibit;
        }

        return best;
    }

    private void OpenAquarium(ExhibitDef exhibit)
    {
        if (_aquariumScreen is null)
            return;
        _readMode = false;
        _ticketMode = false;
        _shopMode = false;
        _decorateMode = false;
        _blackjackMode = false;
        _rouletteMode = false;
        _vendorMode = false;
        _slotsMode = false;
        _factoryMode = false;
        _aquariumMode = true;
        _aquariumScreen.Open(exhibit);
    }

    /// <summary>Screenshot harness: open exhibit <paramref name="id"/> and run <paramref name="step"/>.</summary>
    private bool DebugStageAquarium(string id, string step)
    {
        if (_aquarium?.Find(id) is not { } exhibit || _aquariumScreen is null)
            return false;
        OpenAquarium(exhibit);
        _aquariumScreen.DebugStage(step);
        return true;
    }
}
