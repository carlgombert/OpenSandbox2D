using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Core;

public interface IScene
{
    string Name { get; }
    void Enter();
    void Exit();
    void Update(GameTime gameTime, in FrameInput input);
    void Draw(SpriteBatch spriteBatch);
}
