using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Debug;

public sealed class DebugOverlay
{
    private readonly PixelFont _font;
    private readonly SceneManager _scenes;
    private readonly Func<string, NpcAgent?>? _agentLookup;
    private readonly Func<string?>? _inspectedNpcId;
    private readonly Func<string?>? _wantedStatus;
    private readonly Func<string?>? _weatherStatus;
    private float _fps;
    private float _fpsTimer;
    private int _frames;

    public bool Visible { get; set; }

    public DebugOverlay(
        PixelFont font,
        SceneManager scenes,
        Func<string, NpcAgent?>? agentLookup = null,
        Func<string?>? inspectedNpcId = null,
        Func<string?>? wantedStatus = null,
        Func<string?>? weatherStatus = null)
    {
        _font = font;
        _scenes = scenes;
        _agentLookup = agentLookup;
        _inspectedNpcId = inspectedNpcId;
        _wantedStatus = wantedStatus;
        _weatherStatus = weatherStatus;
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

        var pinnedId = _inspectedNpcId?.Invoke();
        Npc? npc = null;
        if (!string.IsNullOrWhiteSpace(pinnedId) && _agentLookup?.Invoke(pinnedId) is { } pinned)
            npc = pinned.Entity;
        else if (_scenes.Current is WorldScene world)
            npc = world.OverlayNpc;

        if (npc is not null)
        {
            var agent = _agentLookup?.Invoke(npc.Id);
            if (agent is not null)
            {
                var b = agent.Brain;
                lines.Add($"NPC:{npc.Id} {b.ActiveGoal}({b.Alert}) {npc.MapId}:{npc.SchedulePlaceId}");
                lines.Add($"AI:{b.DebugReason} PATH:{npc.Path.Count} MEM:{b.Threats.Count}");
            }
            else
            {
                lines.Add($"NPC:{npc.Id} {npc.Mode}/{npc.Activity} {npc.SchedulePlaceId}");
            }
        }

        if (_wantedStatus?.Invoke() is { } wantedLine)
            lines.Add(wantedLine);
        if (_weatherStatus?.Invoke() is { } weatherLine)
            lines.Add(weatherLine);

        var y = 4;
        foreach (var line in lines)
        {
            _font.Draw(spriteBatch, line, 4, y, Palette.Gold, scale: 1);
            y += PixelFont.GlyphHeight + 2;
        }
    }
}
