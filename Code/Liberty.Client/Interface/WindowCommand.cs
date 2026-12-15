namespace Liberty.Client.Interface;

public enum WindowCommand
{
    TextMessageButtonClicked = 0x3004,

    ConfirmAccepted = 0x3006,

    ConfirmDeclined = 0x3007,

    TableSelected = 0x300D,

    Show = 0xEF01,

    Hide = 0xEF02,

    ItemClicked = 0xF001,

    ItemDoubleClicked = 0xF002,

    EditCancelled = 0xF003,

    EditEntered = 0xF004,

    ScrollMoved = 0xF005,
}
