using Microsoft.Xna.Framework.Input;

namespace FreeTown.Core;

public sealed class Input
{
    private KeyboardState _current;
    private KeyboardState _previous;
    private MouseState _mouseCurrent;
    private MouseState _mousePrevious;

    public void Update()
    {
        _previous = _current;
        _mousePrevious = _mouseCurrent;
        _current = Keyboard.GetState();
        _mouseCurrent = Mouse.GetState();
    }

    public bool IsDown(Keys key) => _current.IsKeyDown(key);

    public bool WasPressed(Keys key) =>
        _current.IsKeyDown(key) && _previous.IsKeyUp(key);

    public bool WasReleased(Keys key) =>
        _current.IsKeyUp(key) && _previous.IsKeyDown(key);

    public KeyboardState KeyboardState => _current;
    public MouseState MouseState => _mouseCurrent;

    public bool IsMouseDown(MouseButton button) => button switch
    {
        MouseButton.Left => _mouseCurrent.LeftButton == ButtonState.Pressed,
        MouseButton.Right => _mouseCurrent.RightButton == ButtonState.Pressed,
        _ => false
    };

    public bool WasMousePressed(MouseButton button) => button switch
    {
        MouseButton.Left =>
            _mouseCurrent.LeftButton == ButtonState.Pressed &&
            _mousePrevious.LeftButton == ButtonState.Released,
        MouseButton.Right =>
            _mouseCurrent.RightButton == ButtonState.Pressed &&
            _mousePrevious.RightButton == ButtonState.Released,
        _ => false
    };
}

public enum MouseButton
{
    Left,
    Right
}
