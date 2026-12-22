use crate::{DialogResult, WindowMessage};

const CHILD: u32 = 0x40000000 | 0x10000000;

const TAB_STOP: u32 = 0x00010000;

const GROUP: u32 = 0x00020000;

const DEFAULT_PUSH_BUTTON_STYLE: u32 = 0x1;

const AUTO_CHECK_BOX_STYLE: u32 = 0x3;

const LEFT_TEXT_STYLE: u32 = 0x100;

const BUTTON_CLASS: u16 = 0x80;

const STATIC_CLASS: u16 = 0x82;

const NO_MENU: u16 = 0;

const DIALOG_CLASS: u16 = 0;

const NO_CREATION_DATA: u16 = 0;

const CLASS_ATOM_PREFIX: u16 = 0xFFFF;

pub type DialogProcedure = Box<dyn FnMut(isize, WindowMessage, usize) -> bool>;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct DialogRect {
    pub x: i16,
    pub y: i16,
    pub width: i16,
    pub height: i16,
}

impl DialogRect {
    fn write(&self, stream: &mut Vec<u8>) {
        stream.extend_from_slice(&self.x.to_le_bytes());
        stream.extend_from_slice(&self.y.to_le_bytes());
        stream.extend_from_slice(&self.width.to_le_bytes());
        stream.extend_from_slice(&self.height.to_le_bytes());
    }
}

#[derive(Clone, PartialEq, Eq, Debug)]
struct Control {
    style: u32,
    rect: DialogRect,
    id: u16,
    class: u16,
    text: String,
}

#[derive(Clone, PartialEq, Eq, Debug)]
pub struct DialogTemplate {
    style: u32,
    rect: DialogRect,
    caption: String,
    font_size: u16,
    font: String,
    controls: Vec<Control>,
}

impl DialogTemplate {
    pub const MODAL_STYLE: u32 = 0x40 | 0x80 | 0x80000000 | 0x10000000 | 0x00C00000;

    pub fn new(style: u32, rect: DialogRect, caption: &str, font_size: u16, font: &str) -> Self {
        Self {
            style,
            rect,
            caption: caption.to_string(),
            font_size,
            font: font.to_string(),
            controls: Vec::new(),
        }
    }

    pub fn default_push_button(&mut self, text: &str, id: u16, rect: DialogRect) -> &mut Self {
        self.add(
            CHILD | TAB_STOP | DEFAULT_PUSH_BUTTON_STYLE,
            rect,
            id,
            BUTTON_CLASS,
            text,
        )
    }

    pub fn push_button(&mut self, text: &str, id: u16, rect: DialogRect) -> &mut Self {
        self.add(CHILD | TAB_STOP, rect, id, BUTTON_CLASS, text)
    }

    pub fn left_check_box(&mut self, text: &str, id: u16, rect: DialogRect) -> &mut Self {
        self.add(
            CHILD | TAB_STOP | AUTO_CHECK_BOX_STYLE | LEFT_TEXT_STYLE,
            rect,
            id,
            BUTTON_CLASS,
            text,
        )
    }

    pub fn left_text(&mut self, text: &str, id: u16, rect: DialogRect) -> &mut Self {
        self.add(CHILD | GROUP, rect, id, STATIC_CLASS, text)
    }

    fn add(&mut self, style: u32, rect: DialogRect, id: u16, class: u16, text: &str) -> &mut Self {
        self.controls.push(Control {
            style,
            rect,
            id,
            class,
            text: text.to_string(),
        });
        self
    }

    pub fn run(&self, owner: isize, procedure: DialogProcedure) -> DialogResult {
        backend::run(&self.to_array(), owner, procedure)
    }

    pub fn to_array(&self) -> Vec<u8> {
        let mut stream = Vec::new();
        stream.extend_from_slice(&self.style.to_le_bytes());
        stream.extend_from_slice(&0u32.to_le_bytes());
        stream.extend_from_slice(&(self.controls.len() as u16).to_le_bytes());
        self.rect.write(&mut stream);
        stream.extend_from_slice(&NO_MENU.to_le_bytes());
        stream.extend_from_slice(&DIALOG_CLASS.to_le_bytes());
        write_text(&mut stream, &self.caption);
        stream.extend_from_slice(&self.font_size.to_le_bytes());
        write_text(&mut stream, &self.font);
        for control in &self.controls {
            while stream.len() % size_of::<u32>() != 0 {
                stream.push(0);
            }
            stream.extend_from_slice(&control.style.to_le_bytes());
            stream.extend_from_slice(&0u32.to_le_bytes());
            control.rect.write(&mut stream);
            stream.extend_from_slice(&control.id.to_le_bytes());
            stream.extend_from_slice(&CLASS_ATOM_PREFIX.to_le_bytes());
            stream.extend_from_slice(&control.class.to_le_bytes());
            write_text(&mut stream, &control.text);
            stream.extend_from_slice(&NO_CREATION_DATA.to_le_bytes());
        }
        stream
    }
}

fn write_text(stream: &mut Vec<u8>, text: &str) {
    for unit in text.encode_utf16() {
        stream.extend_from_slice(&unit.to_le_bytes());
    }
    stream.extend_from_slice(&0u16.to_le_bytes());
}

#[cfg(windows)]
mod backend {
    use std::cell::RefCell;

    use windows_sys::Win32::Foundation::{HWND, LPARAM, WPARAM};
    use windows_sys::Win32::System::LibraryLoader::GetModuleHandleW;
    use windows_sys::Win32::UI::WindowsAndMessaging::{DLGTEMPLATE, DialogBoxIndirectParamW};

    use super::DialogProcedure;
    use crate::{DialogResult, WindowMessage};

    thread_local! {
        static PROCEDURE: RefCell<Option<DialogProcedure>> = const { RefCell::new(None) };
    }

    unsafe extern "system" fn procedure(
        dialog: HWND,
        message: u32,
        w_param: WPARAM,
        _l_param: LPARAM,
    ) -> isize {
        let taken = PROCEDURE.with(|procedure| procedure.borrow_mut().take());
        let Some(mut handler) = taken else {
            return 0;
        };
        let handled = handler(dialog as isize, WindowMessage(message), w_param);
        PROCEDURE.with(|procedure| {
            let mut procedure = procedure.borrow_mut();
            if procedure.is_none() {
                *procedure = Some(handler);
            }
        });
        handled as isize
    }

    pub fn run(template: &[u8], owner: isize, handler: DialogProcedure) -> DialogResult {
        let mut aligned = vec![0u32; template.len().div_ceil(4)];
        for (index, byte) in template.iter().enumerate() {
            aligned[index / 4] |= (*byte as u32) << ((index % 4) * 8);
        }
        PROCEDURE.with(|procedure| *procedure.borrow_mut() = Some(handler));
        let result = unsafe {
            DialogBoxIndirectParamW(
                GetModuleHandleW(std::ptr::null()),
                aligned.as_ptr() as *const DLGTEMPLATE,
                crate::interop::user32::native_window(owner) as HWND,
                Some(procedure),
                0,
            )
        };
        PROCEDURE.with(|procedure| *procedure.borrow_mut() = None);
        DialogResult(result as i32)
    }
}

#[cfg(not(windows))]
mod backend {
    use super::DialogProcedure;
    use crate::{DialogResult, Log};

    pub fn run(_template: &[u8], _owner: isize, _handler: DialogProcedure) -> DialogResult {
        Log::warning("Dialog templates are only shown on Windows");
        DialogResult::Cancel
    }
}
