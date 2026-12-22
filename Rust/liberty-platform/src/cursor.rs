use crate::interop::user32;

pub struct Cursor;

impl Cursor {
    pub fn show(show: bool) {
        if show {
            while user32::show_cursor(true) < 0 {}
        } else {
            while user32::show_cursor(false) >= 0 {}
        }
    }
}
