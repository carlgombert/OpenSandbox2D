using FreeTown.Core;
using FreeTown.Entities;
using FreeTown.Rendering;
using FreeTown.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Debug;

public sealed class DebugOverlay
{
    private readonly PixelFont _font;
    private readonly SceneManager _scenes;
    private float _fps;
    private float _fpsTimer;
    private int _frames;

    public bool Visible { get; set; }

    public DebugOverlay(PixelFont font, SceneManager scenes)
    {
        _font = font;
        _scenes = scenes;
    }

    public void Update(GameTime gameTime)
    {
        _frames++;
        _fpsTimer += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_fpsTimer >= 0.5f)
        {
            _fps = _frames / _fpsTimer;
            _frames = 0;
            _fpsTimer = 0f;
        }
    }

    public void Draw(SpriteBatch spriteBatch, int virtualWidth, int virtualHeight, Point? playerTile)
    {
        if (!Visible)
            return;

        var scene = _scenes.Current?.Name ?? "(none)";
        var tile = playerTile is { } t ? $"{t.X},{t.Y}" : "-,-";
        var lines = new List<string>
        {
            $"FPS:{_fps:0}",
            $"SCENE:{scene}",
            $"TILE:{tile}",
            $"RES:{virtualWidth}x{virtualHeight}",
            "F1 OVERLAY  F2 SHOT  ` CONSOLE"
        };

        if (_scenes.Current is WorldScene world && world.OverlayNpc is { } npc)
            lines.Add($"NPC:{npc.Id} {npc.Mode}/{npc.Activity} {npc.SchedulePlaceId}");

        var y = 4;
        foreach (var line in lines)
        {
            _font.Draw(spriteBatch, line, 4, y, Palette.Gold, scale: 1);
            y += PixelFont.GlyphHeight + 2;
        }
    }
}
