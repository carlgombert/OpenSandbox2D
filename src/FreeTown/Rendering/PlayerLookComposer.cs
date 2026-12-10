using FreeTown.Looks;
using Microsoft.Xna.Framework;

namespace FreeTown.Rendering;

/// <summary>
/// Builds a player's walk sheet from look layers (tools/artgen/player_looks.py) and registers it
/// as a character sprite, so every renderer that draws "player" picks up the new look.
/// Rule: outfit body, then the haircut's outline over it (it replaces the bare head's skin
/// outline where hair now meets the edge), then the haircut on top; finally the skin and hair colour swaps, each looked up on the layer colour.
/// </summary>
public sealed class PlayerLookComposer
{
    private readonly SpriteFactory _sprites;
    private readonly LookCatalog _catalog;
    private readonly Dictionary<LookOption, Dictionary<Color, Color>> _maps = new(ReferenceEqualityComparer.Instance);

    public PlayerLookComposer(SpriteFactory sprites, LookCatalog catalog)
    {
        _sprites = sprites;
        _catalog = catalog;
    }

    /// <summary>Sprite id the given player is drawn with.</summary>
    public static string SpriteIdFor(int playerId) => playerId == 0 ? "player" : $"player_{playerId}";

    /// <summary>Compose and register the sheet; false (and the old sheet kept) if a layer is missing.</summary>
    public bool Apply(int playerId, PlayerAppearance look)
    {
        look = _catalog.Normalize(look);
        var haircut = _catalog.Selected(look, LookSlot.Haircut);
        var outfit = _catalog.Selected(look, LookSlot.Outfit);
        if (outfit.Sprite is null || haircut.Sprite is null ||
            !_sprites.Characters.TryGetValue(outfit.Sprite, out var body) ||
            !_sprites.Characters.TryGetValue(haircut.Sprite, out var hair))
            return false;

        CharacterDef? edge = null;
        if (haircut.EdgeSprite is { } edgeId)
            _sprites.Characters.TryGetValue(edgeId, out edge);
        if (hair.Pixels.Length != body.Pixels.Length || (edge is not null && edge.Pixels.Length != body.Pixels.Length))
            return false;

        var skin = MapFor(_catalog.Selected(look, LookSlot.Skin));
        var hairColor = MapFor(_catalog.Selected(look, LookSlot.HairColor));
        var pixels = Compose(body.Pixels, edge?.Pixels, hair.Pixels, skin, hairColor);
        _sprites.Register(new CharacterDef(
            SpriteIdFor(playerId), body.FrameWidth, body.FrameHeight, body.FrameCount, body.DirOrder, pixels));
        return true;
    }

    /// <summary>The layering and colour swap rule, shared with player_looks.py.</summary>
    public static Color[] Compose(
        Color[] body,
        Color[]? edge,
        Color[] hair,
        IReadOnlyDictionary<Color, Color> skinMap,
        IReadOnlyDictionary<Color, Color> hairMap)
    {
        var result = new Color[body.Length];
        for (var i = 0; i < body.Length; i++)
        {
            var c = hair[i].A > 0 ? hair[i]
                : edge is not null && edge[i].A > 0 ? edge[i]
                : body[i];
            if (c.A > 0)
            {
                if (skinMap.TryGetValue(c, out var s))
                    c = s;
                else if (hairMap.TryGetValue(c, out var h))
                    c = h;
            }

            result[i] = c;
        }

        return result;
    }

    private Dictionary<Color, Color> MapFor(LookOption option)
    {
        if (_maps.TryGetValue(option, out var map))
            return map;

        map = new Dictionary<Color, Color>();
        foreach (var (from, to) in option.Colors)
        {
            if (Palette.TryNamed(from, out var a) && Palette.TryNamed(to, out var b))
                map[a] = b;
        }

        _maps[option] = map;
        return map;
    }
}
