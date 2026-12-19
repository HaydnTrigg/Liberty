namespace Liberty.Platform.Input;

public readonly record struct MouseEvent(bool Moved, int Button, bool Pressed, bool DoubleClick);
