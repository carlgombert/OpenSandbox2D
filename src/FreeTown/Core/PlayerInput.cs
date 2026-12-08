using Microsoft.Xna.Framework.Input;

namespace FreeTown.Core;

public static class PlayerInput
{
    /// <summary>Maps keyboard/mouse to player intents. Aim is already in world pixels.</summary>
    public static PlayerIntent FromDevices(
        Input input,
        float worldAimX,
        float worldAimY,
        bool allowFire,
        int playerId = 0)
    {
        var mx = 0;
        var my = 0;

        if (input.IsDown(Keys.A) || input.IsDown(Keys.Left))
            mx = -1;
        else if (input.IsDown(Keys.D) || input.IsDown(Keys.Right))
            mx = 1;

        if (mx == 0)
        {
            if (input.IsDown(Keys.W) || input.IsDown(Keys.Up))
                my = -1;
            else if (input.IsDown(Keys.S) || input.IsDown(Keys.Down))
                my = 1;
        }

        var confirm = input.WasPressed(Keys.Enter) || input.WasPressed(Keys.Space);
        var fire = allowFire && input.IsMouseDown(MouseButton.Left);
        var slot = 0;
        if (input.WasPressed(Keys.D1) || input.WasPressed(Keys.NumPad1))
            slot = 1;
        else if (input.WasPressed(Keys.D2) || input.WasPressed(Keys.NumPad2))
            slot = 2;
        else if (input.WasPressed(Keys.D3) || input.WasPressed(Keys.NumPad3))
            slot = 3;

        return new PlayerIntent(playerId, mx, my, confirm, worldAimX, worldAimY, fire, slot);
    }
}
