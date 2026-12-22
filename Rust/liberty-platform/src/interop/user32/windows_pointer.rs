use super::native_window;
use crate::game_window::{MAIN_HANDLE, win32};
use crate::interop::{Point, Rect};

pub fn get_foreground_window() -> isize {
    let window = native_window(MAIN_HANDLE);
    if window != 0 && win32::is_foreground(window) {
        MAIN_HANDLE
    } else {
        0
    }
}

pub fn get_cursor_pos(point: &mut Point) -> bool {
    match win32::cursor_position() {
        Some(position) => {
            *point = position;
            true
        }
        None => false,
    }
}

pub fn set_cursor_pos(x: i32, y: i32) -> bool {
    win32::set_cursor_position(x, y)
}

pub fn clip_cursor(rectangle: &Rect) -> bool {
    win32::clip_cursor(Some(rectangle))
}

pub fn release_cursor_clip() -> bool {
    win32::clip_cursor(None)
}

pub fn show_cursor(show: bool) -> i32 {
    win32::show_cursor(show)
}

pub fn get_double_click_time() -> u32 {
    unsafe { windows_sys::Win32::UI::Input::KeyboardAndMouse::GetDoubleClickTime() }
}
