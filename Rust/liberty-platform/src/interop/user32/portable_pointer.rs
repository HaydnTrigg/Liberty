use crate::game_window::{MAIN_HANDLE, with_live_state, with_state};
use crate::interop::{Point, Rect};

const DEFAULT_DOUBLE_CLICK_TIME: u32 = 500;

pub fn get_foreground_window() -> isize {
    with_state(|state| {
        if state.pointer.focused && !state.destroyed {
            MAIN_HANDLE
        } else {
            0
        }
    })
    .unwrap_or(0)
}

pub fn get_cursor_pos(point: &mut Point) -> bool {
    match with_state(|state| {
        let (x, y) = state.backend.client_origin();
        Point {
            x: state.pointer.position.x + x,
            y: state.pointer.position.y + y,
        }
    }) {
        Some(position) => {
            *point = position;
            true
        }
        None => false,
    }
}

pub fn set_cursor_pos(x: i32, y: i32) -> bool {
    with_live_state(MAIN_HANDLE, |state| {
        let (origin_x, origin_y) = state.backend.client_origin();
        let moved = state
            .backend
            .set_cursor_position(x - origin_x, y - origin_y);
        if moved {
            state.pointer.position = Point {
                x: x - origin_x,
                y: y - origin_y,
            };
        }
        moved
    })
    .unwrap_or(false)
}

pub fn clip_cursor(_rectangle: &Rect) -> bool {
    with_live_state(MAIN_HANDLE, |state| {
        if !state.pointer.clipped {
            state.pointer.clipped = state.backend.set_cursor_clip(true);
        }
        state.pointer.clipped
    })
    .unwrap_or(false)
}

pub fn release_cursor_clip() -> bool {
    with_live_state(MAIN_HANDLE, |state| {
        if state.pointer.clipped {
            state.pointer.clipped = !state.backend.set_cursor_clip(false);
        }
        !state.pointer.clipped
    })
    .unwrap_or(false)
}

pub fn show_cursor(show: bool) -> i32 {
    with_state(|state| {
        let was_visible = state.pointer.show_count >= 0;
        state.pointer.show_count += if show { 1 } else { -1 };
        let visible = state.pointer.show_count >= 0;
        if visible != was_visible && !state.destroyed {
            state.backend.set_cursor_visible(visible);
        }
        state.pointer.show_count
    })
    .unwrap_or(if show { 0 } else { -1 })
}

pub fn get_double_click_time() -> u32 {
    DEFAULT_DOUBLE_CLICK_TIME
}
