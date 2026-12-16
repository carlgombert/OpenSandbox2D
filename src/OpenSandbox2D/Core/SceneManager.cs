using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Core;

public sealed class SceneManager
{
    private IScene? _current;
    private IScene? _pending;

    public IScene? Current => _current;

    public void ChangeScene(IScene next)
    {
        _pending = next;
    }

    /// <summary>Applies a pending scene change immediately (harness / load paths).</summary>
    public void ApplyPending()
    {
        if (_pending is null)
            return;

        _current?.Exit();
        _current = _pending;
        _pending = null;
        _current.Enter();
    }

    public void Update(GameTime gameTime, in FrameInput input)
    {
        ApplyPending();
        _current?.Update(gameTime, in input);
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        _current?.Draw(spriteBatch);
    }
}
