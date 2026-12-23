using Microsoft.Xna.Framework.Input;
using OpenSandbox2D.Core.Pad;

namespace OpenSandbox2D.Core;

public static class PlayerInput
{
    /// <summary>
    /// Maps keyboard/mouse plus this frame's mapped gamepad (<paramref name="pad"/>; default = none) to player
    /// intents. Aim and pointer are already resolved by the host from whichever device is in use.
    /// </summary>
    public static PlayerIntent FromDevices(
        Input input,
        float worldAimX,
        float worldAimY,
        bool allowFire,
        int playerId = 0,
        float pointerX = 0f,
        float pointerY = 0f,
        bool pointerActive = false,
        in PadIntent pad = default)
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

        if (mx == 0 && my == 0)
        {
            mx = pad.MoveX;
            my = pad.MoveY;
        }

        var confirm = input.WasPressed(Keys.Enter) || input.WasPressed(Keys.Space) || pad.Confirm;
        var fire = (allowFire && input.IsMouseDown(MouseButton.Left)) || pad.Fire;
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

        var decorToggle = input.WasPressed(Keys.F) || pad.DecorToggle;
        var decorRotate = input.WasPressed(Keys.R) || pad.DecorRotate;
        var decorRemove = input.WasPressed(Keys.X) || input.WasPressed(Keys.Delete) || pad.DecorRemove;
        var hit = input.WasPressed(Keys.H) || pad.Hit;
        var inventoryToggle = input.WasPressed(Keys.I) || pad.InventoryToggle;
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

        if (navX == 0)
            navX = pad.NavX;
        if (navY == 0)
            navY = pad.NavY;

        var click = (pointerActive && input.WasMousePressed(MouseButton.Left)) || (pointerActive && pad.Click);
        var undo = input.WasPressed(Keys.Back) ||
                   (pointerActive && input.WasMousePressed(MouseButton.Right)) || pad.Undo;
        var doubleDown = input.WasPressed(Keys.D) || pad.Double;
        var cancel = input.WasPressed(Keys.Escape) || pad.Cancel;
        var wheelScroll = -input.WheelNotches;
        var hotbarScroll = wheelScroll != 0 ? wheelScroll : pad.HotbarScroll;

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
            hotbarScroll: hotbarScroll,
            quickMove: input.ShiftDown || pad.QuickMove,
            drop: input.WasPressed(Keys.Q) || pad.Drop,
            reload: input.WasPressed(Keys.R) || pad.Reload,
            hold: input.IsDown(Keys.Space) || input.IsDown(Keys.Enter) || input.IsMouseDown(MouseButton.Left) || pad.Hold,
            journalToggle: input.WasPressed(Keys.J) || pad.JournalToggle,
            mapToggle: input.WasPressed(Keys.M) || pad.MapToggle,
            menuTab: input.WasPressed(Keys.Tab) || pad.MenuTab,
            sprint: input.ShiftDown || pad.Sprint,
            surrender: input.WasPressed(Keys.E) || pad.Surrender,
            quickMelee: input.WasPressed(Keys.V) || pad.QuickMelee,
            activateStreak: input.WasPressed(Keys.X) || pad.ActivateStreak,
            scoreboard: input.IsDown(Keys.Tab) || pad.Scoreboard,
            loadoutSwap: input.WasPressed(Keys.L) || pad.LoadoutSwap,
            interactHeld: input.IsDown(Keys.E) || pad.InteractHeld,
            meleeAttack: allowFire && (input.WasMousePressed(MouseButton.Left) || pad.Click),
            meleeGrab: allowFire && input.WasMousePressed(MouseButton.Right),
            meleeGuard: input.IsDown(Keys.C) || input.IsDown(Keys.LeftControl) || input.IsDown(Keys.RightControl),
            // E (or the pad's Use), or right mouse (melee's grab ignores bodies on the ground, so it lifts them and loose things here)
            grab: input.WasPressed(Keys.E) || pad.Surrender || (pointerActive && input.WasMousePressed(MouseButton.Right)));
    }
}
