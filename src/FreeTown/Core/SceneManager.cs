using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Core;

public sealed class SceneManager
{
    private IScene? _current;
    private IScene? _pending;

    public IScene? Current => _current;

    public void ChangeScene(IScene next)
    {
        _pending = next;
    }

    public void Update(GameTime gameTime, in FrameInput input)
    {
        if (_pending is not null)
        {
            _current?.Exit();
            _current = _pending;
            _pending = null;
            _current.Enter();
        }

        _current?.Update(gameTime, in input);
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        _current?.Draw(spriteBatch);
    }
}
