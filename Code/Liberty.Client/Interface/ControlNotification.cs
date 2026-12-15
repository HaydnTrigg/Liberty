namespace Liberty.Client.Interface;

public enum ControlNotification
{
    StaticClicked = 0x1A,

    StaticDoubleClicked = 0x1B,

    MouseOver = 0x25,

    Clicked = 0x26,

    DoubleClicked = 0x27,

    ReleasedOutside = 0x29,

    MouseEnter = 0x2C,

    MouseLeave = 0x2D,

    ToggleChanged = 0x30,

    ScrollChanged = 0x3E,

    TextMouseOver = 0x46,

    HandlesToolTip = 0x4F,
}
