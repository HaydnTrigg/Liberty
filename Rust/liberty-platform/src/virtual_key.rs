crate::open_enum! {
    pub struct VirtualKey(i32) {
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
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct KeyInput {
    pub key: VirtualKey,
    pub down: bool,
    pub repeat: bool,
    pub character: u16,
}

impl KeyInput {
    pub fn new(key: VirtualKey, down: bool, repeat: bool, character: u16) -> Self {
        Self {
            key,
            down,
            repeat,
            character,
        }
    }

    pub fn pressed(key: VirtualKey, repeat: bool) -> Self {
        Self::new(key, true, repeat, 0)
    }

    pub fn released(key: VirtualKey) -> Self {
        Self::new(key, false, false, 0)
    }

    pub fn typed(character: u16) -> Self {
        Self::new(VirtualKey::None, true, false, character)
    }
}
