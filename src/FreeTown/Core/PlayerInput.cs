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
        else if (input.WasPressed(Keys.D4) || input.WasPressed(Keys.NumPad4))
            slot = 4;
        else if (input.WasPressed(Keys.D5) || input.WasPressed(Keys.NumPad5))
            slot = 5;
        else if (input.WasPressed(Keys.D6) || input.WasPressed(Keys.NumPad6))
            slot = 6;
        else if (input.WasPressed(Keys.D7) || input.WasPressed(Keys.NumPad7))
            slot = 7;
        else if (input.WasPressed(Keys.D8) || input.WasPressed(Keys.NumPad8))
            slot = 8;
        else if (input.WasPressed(Keys.D9) || input.WasPressed(Keys.NumPad9))
            slot = 9;

        var decorToggle = input.WasPressed(Keys.F);
        var decorRotate = input.WasPressed(Keys.R);
        var decorRemove = input.WasPressed(Keys.X) || input.WasPressed(Keys.Delete);
        var hit = input.WasPressed(Keys.H);
        var inventoryToggle = input.WasPressed(Keys.I);
        var inventoryScroll = 0;
        if (input.WasPressed(Keys.PageUp) || input.WasPressed(Keys.OemOpenBrackets))
            inventoryScroll = -1;
        else if (input.WasPressed(Keys.PageDown) || input.WasPressed(Keys.OemCloseBrackets))
            inventoryScroll = 1;
        var rouletteToggle = input.WasPressed(Keys.G);
        var slotsToggle = input.WasPressed(Keys.V);

        return new PlayerIntent(
            playerId,
            mx,
            my,
            confirm,
            worldAimX,
            worldAimY,
            fire,
            slot,
            decorToggle,
            decorRotate,
            decorRemove,
            hit,
            inventoryToggle,
            inventoryScroll,
            rouletteToggle,
            slotsToggle);
    }
}
