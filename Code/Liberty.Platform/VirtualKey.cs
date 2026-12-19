namespace Liberty.Platform;

public enum VirtualKey
{
    None = 0x00,
    Back = 0x08,
    Tab = 0x09,
    Return = 0x0D,
    Shift = 0x10,
    Control = 0x11,
    Menu = 0x12,
    Escape = 0x1B,
    Prior = 0x21,
    Next = 0x22,
    End = 0x23,
    Home = 0x24,
    Left = 0x25,
    Up = 0x26,
    Right = 0x27,
    Down = 0x28,
    Print = 0x2A,
    Insert = 0x2D,
    Delete = 0x2E,
    D0 = 0x30,
    D9 = 0x39,
    B = 0x42,
    I = 0x49,
    U = 0x55,
    LeftWindows = 0x5B,
    RightWindows = 0x5C,
    Numpad0 = 0x60,
    Numpad9 = 0x69,
    Add = 0x6B,
    Subtract = 0x6D,
    F1 = 0x70,
    F4 = 0x73,
}

public readonly record struct KeyInput(VirtualKey Key, bool Down, bool Repeat, char Character)
{
    public static KeyInput Pressed(VirtualKey key, bool repeat) => new(key, true, repeat, '\0');

    public static KeyInput Released(VirtualKey key) => new(key, false, false, '\0');

    public static KeyInput Typed(char character) => new(VirtualKey.None, true, false, character);
}
