namespace Liberty.Platform.Input;

public readonly struct MouseState(int x, int y, int wheel, bool leftDown, bool rightDown, bool middleDown)
{
    public readonly int X = x;

    public readonly int Y = y;

    public readonly int Wheel = wheel;

    public readonly bool LeftDown = leftDown;

    public readonly bool RightDown = rightDown;

    public readonly bool MiddleDown = middleDown;
}
