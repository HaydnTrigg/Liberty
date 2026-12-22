use crate::game_window::{self, MAIN_HANDLE, Message, with_live_state, with_state};
use crate::interop::{Point, Rect};
use crate::{GameWindow, WindowMessage};

#[cfg_attr(windows, path = "user32/windows_pointer.rs")]
#[cfg_attr(not(windows), path = "user32/portable_pointer.rs")]
mod pointer;

pub use pointer::*;

pub const SHOW_HIDE: i32 = 0;
pub const SHOW_NORMAL: i32 = 1;
pub const SHOW_MINIMIZED: i32 = 2;
pub const SHOW_MAXIMIZED: i32 = 3;
pub const SHOW_NO_ACTIVATE: i32 = 4;
pub const SHOW_MINIMIZED_NO_ACTIVATE: i32 = 6;
pub const SHOW_MINIMIZED_NOT_ACTIVE: i32 = 7;
pub const SHOW_FORCE_MINIMIZE: i32 = 11;

pub const METRIC_SCREEN_WIDTH: i32 = 0;
pub const METRIC_SCREEN_HEIGHT: i32 = 1;
pub const METRIC_VIRTUAL_SCREEN_LEFT: i32 = 76;
pub const METRIC_VIRTUAL_SCREEN_TOP: i32 = 77;
pub const METRIC_VIRTUAL_SCREEN_WIDTH: i32 = 78;
pub const METRIC_VIRTUAL_SCREEN_HEIGHT: i32 = 79;

pub const RAW_MOUSE_MOVE_ABSOLUTE: u16 = 0x01;
pub const RAW_MOUSE_VIRTUAL_DESKTOP: u16 = 0x02;
pub const RAW_MOUSE_WHEEL: u16 = 0x0400;

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct RawMouse {
    pub flags: u16,
    pub button_flags: u16,
    pub button_data: i16,
    pub last_x: i32,
    pub last_y: i32,
}

impl RawMouse {
    pub(crate) fn is_motion_only(&self) -> bool {
        self.flags == 0 && self.button_flags == 0
    }
}

pub fn post_quit_message(exit_code: i32) {
    game_window::post_quit(exit_code);
}

pub fn destroy_window(window: isize) -> bool {
    let destroyed = with_live_state(window, |state| {
        state.destroyed = true;
        state.backend.destroy();
    });
    if destroyed.is_none() {
        return false;
    }
    game_window::window_procedure(window, WindowMessage::Destroy, 0, 0, None);
    true
}

pub fn get_client_rect(window: isize, rectangle: &mut Rect) -> bool {
    match with_live_state(window, |state| state.backend.client_size()) {
        Some((width, height)) => {
            *rectangle = Rect {
                left: 0,
                top: 0,
                right: width,
                bottom: height,
            };
            true
        }
        None => false,
    }
}

pub fn get_system_metrics(index: i32) -> i32 {
    with_state(|state| match index {
        METRIC_SCREEN_WIDTH => state.backend.screen_size().0,
        METRIC_SCREEN_HEIGHT => state.backend.screen_size().1,
        METRIC_VIRTUAL_SCREEN_LEFT => state.backend.virtual_screen().0,
        METRIC_VIRTUAL_SCREEN_TOP => state.backend.virtual_screen().1,
        METRIC_VIRTUAL_SCREEN_WIDTH => state.backend.virtual_screen().2,
        METRIC_VIRTUAL_SCREEN_HEIGHT => state.backend.virtual_screen().3,
        _ => 0,
    })
    .unwrap_or(0)
}

pub fn set_window_text_w(window: isize, text: &str) -> bool {
    with_live_state(window, |state| state.backend.set_title(text)).is_some()
}

pub fn post_message_w(
    window: isize,
    message: WindowMessage,
    w_param: usize,
    l_param: isize,
) -> bool {
    if window != MAIN_HANDLE || GameWindow::main().is_none() {
        return false;
    }
    game_window::post(Message::new(message, w_param, l_param));
    true
}

pub fn send_message_w(
    window: isize,
    message: WindowMessage,
    w_param: usize,
    l_param: isize,
) -> isize {
    if window != MAIN_HANDLE || GameWindow::main().is_none() {
        return 0;
    }
    game_window::window_procedure(window, message, w_param, l_param, None)
}

pub fn screen_to_client(window: isize, point: &mut Point) -> bool {
    match with_live_state(window, |state| state.backend.client_origin()) {
        Some((x, y)) => {
            point.x -= x;
            point.y -= y;
            true
        }
        None => false,
    }
}

pub fn client_to_screen(window: isize, point: &mut Point) -> bool {
    match with_live_state(window, |state| state.backend.client_origin()) {
        Some((x, y)) => {
            point.x += x;
            point.y += y;
            true
        }
        None => false,
    }
}

pub fn get_message_time() -> i32 {
    game_window::message_time() as i32
}

#[cfg(windows)]
pub(crate) fn native_window(window: isize) -> isize {
    with_live_state(window, |state| state.backend.native_handle()).unwrap_or(0)
}
