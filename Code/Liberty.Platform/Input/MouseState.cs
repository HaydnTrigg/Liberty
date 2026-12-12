namespace Liberty.Platform.Input;

public readonly struct MouseState(int x, int y, int wheel, int buttons)
{
    public readonly int X = x;

    public readonly int Y = y;

    public readonly int Wheel = wheel;

    public readonly int Buttons = buttons;
}
