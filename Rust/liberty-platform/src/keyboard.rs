use std::cell::RefCell;

use crate::game_window::{PREVIOUS_STATE_FLAG, TRANSITION_FLAG};
use crate::interop::user32;
use crate::{VirtualKey, WindowMessage};

const EXTENDED_KEY_FLAG: i32 = 0x01000000;

thread_local! {
    static DOWN: RefCell<[bool; 256]> = const { RefCell::new([false; 256]) };
}

pub struct Keyboard;

impl Keyboard {
    pub fn is_down(key: VirtualKey) -> bool {
        (key.0 as u32) < 256 && DOWN.with(|down| down.borrow()[key.0 as usize])
    }

    pub fn character(key: VirtualKey) -> u16 {
        layout::character(key)
    }

    pub fn key_name(key: VirtualKey, size: i32) -> String {
        let scan = (Self::scan_code(key) as i32) << 16;
        if scan == 0 {
            return String::new();
        }
        let name = if matches!(
            key,
            VirtualKey::Up
                | VirtualKey::End
                | VirtualKey::Home
                | VirtualKey::Left
                | VirtualKey::Right
                | VirtualKey::Down
                | VirtualKey::Insert
                | VirtualKey::Delete
                | VirtualKey::Prior
                | VirtualKey::Next
        ) {
            String::new()
        } else {
            key_name_text(key, scan, size)
        };
        if !name.is_empty() {
            name
        } else {
            key_name_text(key, scan | EXTENDED_KEY_FLAG, size)
        }
    }

    pub fn post_press(window: isize, key: VirtualKey) {
        Self::post_down(window, key, false);
        Self::post_up(window, key);
    }

    pub fn post_down(window: isize, key: VirtualKey, repeat: bool) {
        let scan = (Self::scan_code(key) as isize) << 16;
        let previous = if repeat { PREVIOUS_STATE_FLAG } else { 0 };
        user32::post_message_w(
            window,
            WindowMessage::KeyDown,
            key.0 as u32 as usize,
            scan | previous | 1,
        );
    }

    pub fn post_up(window: isize, key: VirtualKey) {
        let scan = (Self::scan_code(key) as isize) << 16;
        user32::post_message_w(
            window,
            WindowMessage::KeyUp,
            key.0 as u32 as usize,
            scan | TRANSITION_FLAG | PREVIOUS_STATE_FLAG | 1,
        );
    }

    pub(crate) fn press(key: VirtualKey, down: bool) {
        if (key.0 as u32) < 256 {
            DOWN.with(|keys| keys.borrow_mut()[key.0 as usize] = down);
        }
    }

    pub(crate) fn release_all() {
        DOWN.with(|keys| *keys.borrow_mut() = [false; 256]);
    }

    pub(crate) fn remember_character(key: VirtualKey, character: u16) {
        layout::remember(key, character);
    }

    pub(crate) fn scan_code(key: VirtualKey) -> u32 {
        layout::scan_code(key)
    }

    pub(crate) fn virtual_key_from_code(code: &str, layout_character: Option<char>) -> VirtualKey {
        let physical = physical_key(code);
        if (code.starts_with("Key") || code.starts_with("Digit"))
            && let Some(character @ ('A'..='Z' | '0'..='9')) =
                layout_character.map(|character| character.to_ascii_uppercase())
        {
            return VirtualKey(character as i32);
        }
        physical
    }
}

fn key_name_text(key: VirtualKey, l_param: i32, size: i32) -> String {
    if size <= 0 {
        return String::new();
    }
    let name: Vec<u16> = layout::key_name_text(key, l_param)
        .encode_utf16()
        .take((size - 1) as usize)
        .collect();
    String::from_utf16_lossy(&name)
}

fn physical_key(code: &str) -> VirtualKey {
    let value = match code {
        "Backquote" => 0xC0,
        "Backslash" => 0xDC,
        "BracketLeft" => 0xDB,
        "BracketRight" => 0xDD,
        "Comma" => 0xBC,
        "Equal" => 0xBB,
        "IntlBackslash" => 0xE2,
        "IntlRo" => 0xC1,
        "IntlYen" => 0xDC,
        "Minus" => 0xBD,
        "Period" => 0xBE,
        "Quote" => 0xDE,
        "Semicolon" => 0xBA,
        "Slash" => 0xBF,
        "AltLeft" | "AltRight" => 0x12,
        "Backspace" => 0x08,
        "CapsLock" => 0x14,
        "ContextMenu" => 0x5D,
        "ControlLeft" | "ControlRight" => 0x11,
        "Enter" | "NumpadEnter" => 0x0D,
        "SuperLeft" | "MetaLeft" | "OSLeft" => 0x5B,
        "SuperRight" | "MetaRight" | "OSRight" => 0x5C,
        "ShiftLeft" | "ShiftRight" => 0x10,
        "Space" => 0x20,
        "Tab" => 0x09,
        "Convert" => 0x1C,
        "KanaMode" | "Lang1" => 0x15,
        "Lang2" => 0x19,
        "NonConvert" => 0x1D,
        "Delete" => 0x2E,
        "End" => 0x23,
        "Help" => 0x2F,
        "Home" => 0x24,
        "Insert" => 0x2D,
        "PageDown" => 0x22,
        "PageUp" => 0x21,
        "ArrowDown" => 0x28,
        "ArrowLeft" => 0x25,
        "ArrowRight" => 0x27,
        "ArrowUp" => 0x26,
        "NumLock" => 0x90,
        "NumpadAdd" => 0x6B,
        "NumpadComma" => 0x6C,
        "NumpadDecimal" => 0x6E,
        "NumpadDivide" => 0x6F,
        "NumpadMultiply" | "NumpadStar" => 0x6A,
        "NumpadSubtract" => 0x6D,
        "NumpadClear" => 0x0C,
        "Escape" => 0x1B,
        "PrintScreen" => 0x2C,
        "ScrollLock" => 0x91,
        "Pause" => 0x13,
        "BrowserBack" => 0xA6,
        "BrowserForward" => 0xA7,
        "BrowserRefresh" => 0xA8,
        "BrowserStop" => 0xA9,
        "BrowserSearch" => 0xAA,
        "BrowserFavorites" => 0xAB,
        "BrowserHome" => 0xAC,
        "AudioVolumeMute" => 0xAD,
        "AudioVolumeDown" => 0xAE,
        "AudioVolumeUp" => 0xAF,
        "MediaTrackNext" => 0xB0,
        "MediaTrackPrevious" => 0xB1,
        "MediaStop" => 0xB2,
        "MediaPlayPause" => 0xB3,
        "LaunchMail" => 0xB4,
        "MediaSelect" => 0xB5,
        "LaunchApp1" => 0xB6,
        "LaunchApp2" => 0xB7,
        "Sleep" => 0x5F,
        _ => {
            if let Some(letter) = code
                .strip_prefix("Key")
                .filter(|letter| letter.len() == 1 && letter.as_bytes()[0].is_ascii_uppercase())
            {
                letter.as_bytes()[0] as i32
            } else if let Some(digit) = code
                .strip_prefix("Digit")
                .filter(|digit| digit.len() == 1 && digit.as_bytes()[0].is_ascii_digit())
            {
                digit.as_bytes()[0] as i32
            } else if let Some(digit) = code
                .strip_prefix("Numpad")
                .and_then(|digit| digit.parse::<i32>().ok())
                .filter(|digit| (0..=9).contains(digit))
            {
                0x60 + digit
            } else if let Some(number) = code
                .strip_prefix('F')
                .and_then(|number| number.parse::<i32>().ok())
                .filter(|number| (1..=24).contains(number))
            {
                0x6F + number
            } else {
                0
            }
        }
    };
    VirtualKey(value)
}

#[cfg(windows)]
mod layout {
    use windows_sys::Win32::UI::Input::KeyboardAndMouse::{
        GetKeyNameTextW, GetKeyboardState, MAPVK_VK_TO_VSC, MapVirtualKeyW, ToUnicode,
    };

    use crate::VirtualKey;

    const KEEP_KEYBOARD_STATE: u32 = 4;

    pub fn remember(_key: VirtualKey, _character: u16) {}

    pub fn scan_code(key: VirtualKey) -> u32 {
        unsafe { MapVirtualKeyW(key.0 as u32, MAPVK_VK_TO_VSC) }
    }

    pub fn character(key: VirtualKey) -> u16 {
        let mut keys = [0u8; 256];
        let mut characters = [0u16; 2];
        unsafe {
            if GetKeyboardState(keys.as_mut_ptr()) != 0
                && ToUnicode(
                    key.0 as u32,
                    scan_code(key),
                    keys.as_ptr(),
                    characters.as_mut_ptr(),
                    characters.len() as i32,
                    KEEP_KEYBOARD_STATE,
                ) == 1
            {
                return characters[0];
            }
        }
        0
    }

    pub fn key_name_text(_key: VirtualKey, l_param: i32) -> String {
        let mut buffer = [0u16; 256];
        let length = unsafe { GetKeyNameTextW(l_param, buffer.as_mut_ptr(), buffer.len() as i32) };
        if length > 0 {
            String::from_utf16_lossy(&buffer[..length as usize])
        } else {
            String::new()
        }
    }
}

#[cfg(not(windows))]
mod layout {
    use std::cell::RefCell;

    use super::{DOWN, EXTENDED_KEY_FLAG};
    use crate::VirtualKey;

    thread_local! {
        static CHARACTERS: RefCell<[u16; 256]> = const { RefCell::new([0; 256]) };
    }

    pub fn remember(key: VirtualKey, character: u16) {
        if (key.0 as u32) < 256 {
            CHARACTERS.with(|characters| characters.borrow_mut()[key.0 as usize] = character);
        }
    }

    pub fn scan_code(key: VirtualKey) -> u32 {
        match key.0 {
            0x1B => 0x01,
            0x31..=0x39 => 0x02 + (key.0 - 0x31) as u32,
            0x30 => 0x0B,
            0xBD => 0x0C,
            0xBB => 0x0D,
            0x08 => 0x0E,
            0x09 => 0x0F,
            0x51 => 0x10,
            0x57 => 0x11,
            0x45 => 0x12,
            0x52 => 0x13,
            0x54 => 0x14,
            0x59 => 0x15,
            0x55 => 0x16,
            0x49 => 0x17,
            0x4F => 0x18,
            0x50 => 0x19,
            0xDB => 0x1A,
            0xDD => 0x1B,
            0x0D => 0x1C,
            0x11 => 0x1D,
            0x41 => 0x1E,
            0x53 => 0x1F,
            0x44 => 0x20,
            0x46 => 0x21,
            0x47 => 0x22,
            0x48 => 0x23,
            0x4A => 0x24,
            0x4B => 0x25,
            0x4C => 0x26,
            0xBA => 0x27,
            0xDE => 0x28,
            0xC0 => 0x29,
            0x10 => 0x2A,
            0xDC => 0x2B,
            0x5A => 0x2C,
            0x58 => 0x2D,
            0x43 => 0x2E,
            0x56 => 0x2F,
            0x42 => 0x30,
            0x4E => 0x31,
            0x4D => 0x32,
            0xBC => 0x33,
            0xBE => 0x34,
            0xBF => 0x35,
            0x6A => 0x37,
            0x12 => 0x38,
            0x20 => 0x39,
            0x14 => 0x3A,
            0x70..=0x79 => 0x3B + (key.0 - 0x70) as u32,
            0x90 => 0x45,
            0x91 => 0x46,
            0x24 | 0x67 => 0x47,
            0x26 | 0x68 => 0x48,
            0x21 | 0x69 => 0x49,
            0x6D => 0x4A,
            0x25 | 0x64 => 0x4B,
            0x0C | 0x65 => 0x4C,
            0x27 | 0x66 => 0x4D,
            0x6B => 0x4E,
            0x23 | 0x61 => 0x4F,
            0x28 | 0x62 => 0x50,
            0x22 | 0x63 => 0x51,
            0x2D | 0x60 => 0x52,
            0x2E | 0x6E => 0x53,
            0xE2 => 0x56,
            0x7A => 0x57,
            0x7B => 0x58,
            0x5B => 0x5B,
            0x5C => 0x5C,
            0x5D => 0x5D,
            0x13 => 0x45,
            0x2C => 0x37,
            0x6F => 0x35,
            _ => 0,
        }
    }

    pub fn character(key: VirtualKey) -> u16 {
        if (key.0 as u32) < 256 {
            let remembered = CHARACTERS.with(|characters| characters.borrow()[key.0 as usize]);
            if remembered != 0 {
                return remembered;
            }
        }
        let shift = DOWN.with(|down| down.borrow()[0x10]);
        let character = match key.0 {
            0x41..=0x5A => {
                if shift {
                    key.0 as u8 as char
                } else {
                    (key.0 as u8 as char).to_ascii_lowercase()
                }
            }
            0x30..=0x39 => {
                if shift {
                    b")!@#$%^&*("[(key.0 - 0x30) as usize] as char
                } else {
                    key.0 as u8 as char
                }
            }
            0x60..=0x69 => (b'0' + (key.0 - 0x60) as u8) as char,
            0x20 => ' ',
            0x08 => '\u{8}',
            0x09 => '\t',
            0x0D => '\r',
            0x1B => '\u{1b}',
            0x6A => '*',
            0x6B => '+',
            0x6D => '-',
            0x6E => '.',
            0x6F => '/',
            0xBA => {
                if shift {
                    ':'
                } else {
                    ';'
                }
            }
            0xBB => {
                if shift {
                    '+'
                } else {
                    '='
                }
            }
            0xBC => {
                if shift {
                    '<'
                } else {
                    ','
                }
            }
            0xBD => {
                if shift {
                    '_'
                } else {
                    '-'
                }
            }
            0xBE => {
                if shift {
                    '>'
                } else {
                    '.'
                }
            }
            0xBF => {
                if shift {
                    '?'
                } else {
                    '/'
                }
            }
            0xC0 => {
                if shift {
                    '~'
                } else {
                    '`'
                }
            }
            0xDB => {
                if shift {
                    '{'
                } else {
                    '['
                }
            }
            0xDC => {
                if shift {
                    '|'
                } else {
                    '\\'
                }
            }
            0xDD => {
                if shift {
                    '}'
                } else {
                    ']'
                }
            }
            0xDE => {
                if shift {
                    '"'
                } else {
                    '\''
                }
            }
            _ => '\0',
        };
        character as u16
    }

    pub fn key_name_text(key: VirtualKey, l_param: i32) -> String {
        let extended = (l_param & EXTENDED_KEY_FLAG) != 0;
        let name = match key.0 {
            0x08 => "Backspace",
            0x09 => "Tab",
            0x0D => {
                if extended {
                    "Num Enter"
                } else {
                    "Enter"
                }
            }
            0x10 => "Shift",
            0x11 => {
                if extended {
                    "Right Ctrl"
                } else {
                    "Ctrl"
                }
            }
            0x12 => {
                if extended {
                    "Right Alt"
                } else {
                    "Alt"
                }
            }
            0x13 => "Pause",
            0x14 => "Caps Lock",
            0x1B => "Esc",
            0x20 => "Space",
            0x21 | 0x69 => {
                if extended {
                    "Page Up"
                } else {
                    "Num 9"
                }
            }
            0x22 | 0x63 => {
                if extended {
                    "Page Down"
                } else {
                    "Num 3"
                }
            }
            0x23 | 0x61 => {
                if extended {
                    "End"
                } else {
                    "Num 1"
                }
            }
            0x24 | 0x67 => {
                if extended {
                    "Home"
                } else {
                    "Num 7"
                }
            }
            0x25 | 0x64 => {
                if extended {
                    "Left"
                } else {
                    "Num 4"
                }
            }
            0x26 | 0x68 => {
                if extended {
                    "Up"
                } else {
                    "Num 8"
                }
            }
            0x27 | 0x66 => {
                if extended {
                    "Right"
                } else {
                    "Num 6"
                }
            }
            0x28 | 0x62 => {
                if extended {
                    "Down"
                } else {
                    "Num 2"
                }
            }
            0x2C => "Prnt Scrn",
            0x2D | 0x60 => {
                if extended {
                    "Insert"
                } else {
                    "Num 0"
                }
            }
            0x2E | 0x6E => {
                if extended {
                    "Delete"
                } else {
                    "Num Del"
                }
            }
            0x30..=0x39 | 0x41..=0x5A => return (key.0 as u8 as char).to_string(),
            0x5B => "Left Windows",
            0x5C => "Right Windows",
            0x5D => "Application",
            0x65 | 0x0C => "Num 5",
            0x6A => "Num *",
            0x6B => "Num +",
            0x6D => "Num -",
            0x6F => {
                if extended {
                    "Num /"
                } else {
                    "/"
                }
            }
            0x70..=0x87 => return format!("F{}", key.0 - 0x6F),
            0x90 => "Num Lock",
            0x91 => "Scroll Lock",
            0xBA => ";",
            0xBB => "=",
            0xBC => ",",
            0xBD => "-",
            0xBE => ".",
            0xBF => "/",
            0xC0 => "`",
            0xDB => "[",
            0xDC => "\\",
            0xDD => "]",
            0xDE => "'",
            0xE2 => "\\",
            _ => "",
        };
        name.to_string()
    }
}
