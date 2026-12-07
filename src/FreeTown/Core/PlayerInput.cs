using Microsoft.Xna.Framework.Input;

namespace FreeTown.Core;

public static class PlayerInput
{
    /// <summary>Maps keyboard to player 0 intents. 4-direction; horizontal wins if both axes pressed.</summary>
    public static PlayerIntent FromKeyboard(Input input, int playerId = 0)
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
        return new PlayerIntent(playerId, mx, my, confirm);
    }
}
