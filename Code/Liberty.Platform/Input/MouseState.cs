namespace Liberty.Platform.Input;

public readonly record struct MouseState(int X, int Y, int Wheel, bool LeftDown, bool RightDown, bool MiddleDown);
