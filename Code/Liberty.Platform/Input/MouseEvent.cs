namespace Liberty.Platform.Input;

public readonly struct MouseEvent(bool moved, int button, bool pressed, bool doubleClick)
{
    public readonly bool Moved = moved;

    public readonly int Button = button;

    public readonly bool Pressed = pressed;

    public readonly bool DoubleClick = doubleClick;
}
