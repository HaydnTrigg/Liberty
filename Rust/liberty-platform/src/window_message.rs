crate::open_enum! {
    pub struct WindowMessage(u32) {
        None = 0x0000,
        Destroy = 0x0002,
        SetFocus = 0x0007,
        KillFocus = 0x0008,
        Close = 0x0010,
        EraseBackground = 0x0014,
        ActivateApp = 0x001C,
        NonClientHitTest = 0x0084,
        ButtonGetCheck = 0x00F0,
        ButtonSetCheck = 0x00F1,
        Input = 0x00FF,
        KeyDown = 0x0100,
        KeyUp = 0x0101,
        Character = 0x0102,
        SystemKeyDown = 0x0104,
        SystemKeyUp = 0x0105,
        InitializeDialog = 0x0110,
        Command = 0x0111,
        SystemCommand = 0x0112,
        MouseMove = 0x0200,
        LeftButtonDown = 0x0201,
        ImeCharacter = 0x0286,
    }
}

crate::open_enum! {
    pub struct SystemCommand(u32) {
        Close = 0xF060,
        ScreenSave = 0xF140,
    }
}
