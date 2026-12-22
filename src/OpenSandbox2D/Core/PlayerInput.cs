using Microsoft.Xna.Framework.Input;

namespace OpenSandbox2D.Core;

public static class PlayerInput
{
    /// <summary>Maps keyboard/mouse to player intents. Aim is already in world pixels.</summary>
    public static PlayerIntent FromDevices(
        Input input,
        float worldAimX,
        float worldAimY,
        bool allowFire,
        int playerId = 0,
        float pointerX = 0f,
        float pointerY = 0f,
        bool pointerActive = false)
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

        var navX = 0;
        if (input.WasPressed(Keys.Left) || input.WasPressed(Keys.A))
            navX = -1;
        else if (input.WasPressed(Keys.Right) || input.WasPressed(Keys.D))
            navX = 1;
        var navY = 0;
        if (input.WasPressed(Keys.Up) || input.WasPressed(Keys.W))
            navY = -1;
        else if (input.WasPressed(Keys.Down) || input.WasPressed(Keys.S))
            navY = 1;

        var click = pointerActive && input.WasMousePressed(MouseButton.Left);
        var undo = input.WasPressed(Keys.Back) ||
                   (pointerActive && input.WasMousePressed(MouseButton.Right));
        var doubleDown = input.WasPressed(Keys.D);
        var cancel = input.WasPressed(Keys.Escape);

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
            slotsToggle,
            navX,
            navY,
            pointerX,
            pointerY,
            pointerActive,
            click,
            undo,
            doubleDown,
            cancel,
            hotbarScroll: -input.WheelNotches,
            quickMove: input.ShiftDown,
            drop: input.WasPressed(Keys.Q),
            reload: input.WasPressed(Keys.R),
            hold: input.IsDown(Keys.Space) || input.IsDown(Keys.Enter) || input.IsMouseDown(MouseButton.Left),
            journalToggle: input.WasPressed(Keys.J),
            mapToggle: input.WasPressed(Keys.M),
            menuTab: input.WasPressed(Keys.Tab),
            sprint: input.ShiftDown,
            surrender: input.WasPressed(Keys.E),
            quickMelee: input.WasPressed(Keys.V),
            activateStreak: input.WasPressed(Keys.X),
            scoreboard: input.IsDown(Keys.Tab),
            loadoutSwap: input.WasPressed(Keys.L),
            interactHeld: input.IsDown(Keys.E),
            meleeAttack: allowFire && input.WasMousePressed(MouseButton.Left),
            meleeGrab: allowFire && input.WasMousePressed(MouseButton.Right),
            meleeGuard: input.IsDown(Keys.C) || input.IsDown(Keys.LeftControl) || input.IsDown(Keys.RightControl),
            // E, or right mouse (melee's grab ignores bodies on the ground, so it lifts them and loose things here)
            grab: input.WasPressed(Keys.E) || (pointerActive && input.WasMousePressed(MouseButton.Right)));
    }
}
