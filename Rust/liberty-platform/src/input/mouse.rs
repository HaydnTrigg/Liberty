use std::cell::RefCell;
use std::collections::VecDeque;
use std::sync::LazyLock;

use crate::interop::user32::{
    self, RAW_MOUSE_MOVE_ABSOLUTE, RAW_MOUSE_VIRTUAL_DESKTOP, RAW_MOUSE_WHEEL, RawMouse,
};
use crate::interop::{Point, Rect};
use crate::{Cursor, GameWindow, Rectangle, Settings};

use super::{MouseEvent, MouseState};

const RAW_UNITS_PER_NOTCH: i32 = 120;

const DOUBLE_CLICK_DISTANCE: i32 = 4;

const ABSOLUTE_RANGE: i32 = 65535;

const NO_CLICK_POSITION: i32 = -777;

static TEST_MODE: LazyLock<bool> = LazyLock::new(|| {
    std::env::var("LIBERTY_TEST").is_ok_and(|value| !value.is_empty())
        && !Settings::flag("Input", "RealMouse", false)
});

struct MouseData {
    events: VecDeque<MouseEvent>,
    pending_buttons: Vec<(i32, bool, u32)>,
    press_times: [u32; Mouse::BUTTON_COUNT as usize],
    buttons: [bool; Mouse::BUTTON_COUNT as usize],
    window: Option<GameWindow>,
    has_mouse: bool,
    mouse_given: bool,
    cursor_hidden: bool,
    fullscreen: bool,
    screen_width: i32,
    screen_height: i32,
    move_width: i32,
    x: i32,
    y: i32,
    wheel_position: i32,
    fraction_x: f32,
    fraction_y: f32,
    fraction_wheel: f32,
    wheel: i32,
    pending_x: i64,
    pending_y: i64,
    pending_wheel: i32,
    last_absolute: Option<Point>,
    pointed_at: Option<Point>,
    last_click_x: i32,
    last_click_y: i32,
    double_click_time: u32,
    speed: f32,
}

thread_local! {
    static DATA: RefCell<MouseData> = const { RefCell::new(MouseData {
        events: VecDeque::new(),
        pending_buttons: Vec::new(),
        press_times: [0; Mouse::BUTTON_COUNT as usize],
        buttons: [false; Mouse::BUTTON_COUNT as usize],
        window: None,
        has_mouse: false,
        mouse_given: false,
        cursor_hidden: false,
        fullscreen: false,
        screen_width: GameWindow::DEFAULT_WIDTH,
        screen_height: GameWindow::DEFAULT_HEIGHT,
        move_width: GameWindow::DEFAULT_WIDTH,
        x: 0,
        y: 0,
        wheel_position: 0,
        fraction_x: 0.0,
        fraction_y: 0.0,
        fraction_wheel: 0.0,
        wheel: 0,
        pending_x: 0,
        pending_y: 0,
        pending_wheel: 0,
        last_absolute: None,
        pointed_at: None,
        last_click_x: NO_CLICK_POSITION,
        last_click_y: NO_CLICK_POSITION,
        double_click_time: 0,
        speed: 1.0,
    }) };
}

fn test_mode() -> bool {
    *TEST_MODE
}

fn with<R>(action: impl FnOnce(&mut MouseData) -> R) -> R {
    DATA.with(|data| action(&mut data.borrow_mut()))
}

pub struct Mouse;

impl Mouse {
    pub const WHEEL_BUTTON: i32 = 8;

    pub const BUTTON_COUNT: i32 = 5;

    pub fn set_speed(speed: f32) {
        with(|data| data.speed = speed);
    }

    pub fn set_move_width(width: i32) {
        with(|data| data.move_width = width);
    }

    pub fn pixels_per_count() -> f32 {
        with(|data| move_scale(data))
    }

    pub(crate) fn attach(game_window: GameWindow) {
        with(|data| {
            data.window = Some(game_window);
            data.double_click_time = user32::get_double_click_time();
        });
    }

    pub fn set_area(area_active: bool, width: i32, height: i32, is_fullscreen: bool) {
        with(|data| {
            let shown = data.window.map(|window| {
                let (client_width, client_height) = window.client_size();
                let area = Rectangle::fitted(
                    data.screen_width,
                    data.screen_height,
                    client_width as i32,
                    client_height as i32,
                );
                game_to_window(data, area, data.x, data.y)
            });
            data.screen_width = width;
            data.screen_height = height;
            if let Some(point) = shown {
                (data.x, data.y) = window_to_game(data, point);
            }
            let Some(window) = data.window else {
                return;
            };
            if test_mode() {
                data.fullscreen = is_fullscreen;
                set_has_mouse(data, true);
                data.mouse_given = true;
                return;
            }
            if !area_active {
                set_has_mouse(data, false);
                data.mouse_given = false;
                return;
            }
            if is_fullscreen || user32::get_foreground_window() == window.handle() {
                data.fullscreen = is_fullscreen;
                set_has_mouse(data, true);
                data.mouse_given = true;
            }
        });
    }

    pub fn update() -> MouseState {
        with(|data| {
            if !data.has_mouse {
                data.wheel = 0;
                return state(data);
            }
            if !test_mode()
                && let Some(window) = data.window
                && user32::get_foreground_window() == window.handle()
            {
                confine(data);
            }

            let start_x = data.x;
            let start_y = data.y;
            let start_wheel = data.wheel_position;
            let pending = std::mem::take(&mut data.pending_buttons);
            for &(button, pressed, time) in &pending {
                if pressed == data.buttons[button as usize] {
                    continue;
                }
                data.buttons[button as usize] = pressed;
                let double_click = pressed && is_double_click(data, button, time);
                data.events
                    .push_back(MouseEvent::new(false, button, pressed, double_click));
            }

            let move_scale = move_scale(data);
            let (mut x, mut fraction_x) = (data.x, data.fraction_x);
            axis(&mut x, &mut fraction_x, data.pending_x, move_scale);
            let (mut y, mut fraction_y) = (data.y, data.fraction_y);
            axis(&mut y, &mut fraction_y, data.pending_y, move_scale);
            let (mut wheel_position, mut fraction_wheel) =
                (data.wheel_position, data.fraction_wheel);
            axis(
                &mut wheel_position,
                &mut fraction_wheel,
                data.pending_wheel as i64,
                1.0 / RAW_UNITS_PER_NOTCH as f32,
            );
            (data.x, data.fraction_x, data.y, data.fraction_y) = (x, fraction_x, y, fraction_y);
            (data.wheel_position, data.fraction_wheel) = (wheel_position, fraction_wheel);
            data.pending_x = 0;
            data.pending_y = 0;
            data.pending_wheel = 0;
            if let Some(point) = data.pointed_at.take() {
                let (x, y) = window_to_game(data, point);
                let area = area(data);
                data.x = clamp(x, area.left, area.right);
                data.y = clamp(y, area.top, area.bottom);
            }

            let moved_x = data.x - start_x;
            let moved_y = data.y - start_y;
            if moved_x != 0 || moved_y != 0 {
                if clip(data, moved_x, moved_y) {
                    set_has_mouse(data, false);
                }
                data.events
                    .push_back(MouseEvent::new(true, 0, false, false));
            }

            data.wheel = data.wheel_position - start_wheel;
            let towards_user = data.wheel < 0;
            let mut notch = data.wheel.abs();
            while notch > 0 {
                data.events.push_back(MouseEvent::new(
                    false,
                    Self::WHEEL_BUTTON,
                    towards_user,
                    false,
                ));
                notch -= 1;
            }
            state(data)
        })
    }

    pub fn next_event(mouse_event: &mut MouseEvent) -> bool {
        match with(|data| data.events.pop_front()) {
            Some(event) => {
                *mouse_event = event;
                true
            }
            None => false,
        }
    }

    pub fn inject(counts_x: i32, counts_y: i32, notches: i32) {
        with(|data| {
            if !data.has_mouse {
                return;
            }
            data.pending_x += counts_x as i64;
            data.pending_y += counts_y as i64;
            data.pending_wheel += notches * RAW_UNITS_PER_NOTCH;
        });
    }

    pub fn inject_button(button: i32, pressed: bool) {
        with(|data| {
            if data.has_mouse {
                data.pending_buttons
                    .push((button, pressed, crate::clock::tick_count()));
            }
        });
    }

    pub(crate) fn on_focus(focused: bool) {
        with(|data| {
            if data.window.is_none() || test_mode() {
                return;
            }
            set_has_mouse(data, focused);
            data.mouse_given = focused;
        });
    }

    pub(crate) fn on_system_move() {
        with(|data| {
            if data.window.is_some() && !test_mode() && data.mouse_given && !data.has_mouse {
                set_has_mouse(data, true);
            }
            if cfg!(target_arch = "wasm32") && data.has_mouse {
                let mut point = Point::default();
                data.pointed_at = user32::get_cursor_pos(&mut point).then_some(point);
            }
        });
    }

    pub(crate) fn on_raw_input(mouse: &RawMouse) {
        with(|data| {
            if data.window.is_none() || test_mode() || !data.has_mouse {
                return;
            }

            if (mouse.flags & RAW_MOUSE_MOVE_ABSOLUTE) != 0 {
                let desktop = (mouse.flags & RAW_MOUSE_VIRTUAL_DESKTOP) != 0;
                let left = if desktop {
                    user32::get_system_metrics(user32::METRIC_VIRTUAL_SCREEN_LEFT)
                } else {
                    0
                };
                let top = if desktop {
                    user32::get_system_metrics(user32::METRIC_VIRTUAL_SCREEN_TOP)
                } else {
                    0
                };
                let width = user32::get_system_metrics(if desktop {
                    user32::METRIC_VIRTUAL_SCREEN_WIDTH
                } else {
                    user32::METRIC_SCREEN_WIDTH
                });
                let height = user32::get_system_metrics(if desktop {
                    user32::METRIC_VIRTUAL_SCREEN_HEIGHT
                } else {
                    user32::METRIC_SCREEN_HEIGHT
                });
                let point = Point {
                    x: left + (mouse.last_x as i64 * width as i64 / ABSOLUTE_RANGE as i64) as i32,
                    y: top + (mouse.last_y as i64 * height as i64 / ABSOLUTE_RANGE as i64) as i32,
                };
                if let Some(last) = data.last_absolute {
                    data.pending_x += (point.x - last.x) as i64;
                    data.pending_y += (point.y - last.y) as i64;
                }
                data.last_absolute = Some(point);
            } else {
                data.pending_x += mouse.last_x as i64;
                data.pending_y += mouse.last_y as i64;
            }

            let time = user32::get_message_time() as u32;
            for button in 0..Self::BUTTON_COUNT {
                let down_flag = 1u16 << (button * 2);
                if (mouse.button_flags & down_flag) != 0 {
                    data.pending_buttons.push((button, true, time));
                }
                if (mouse.button_flags & (down_flag << 1)) != 0 {
                    data.pending_buttons.push((button, false, time));
                }
            }
            if (mouse.button_flags & RAW_MOUSE_WHEEL) != 0 {
                data.pending_wheel += mouse.button_data as i32;
            }
        });
    }
}

fn move_scale(data: &MouseData) -> f32 {
    data.move_width as f32 * 0.00125 * data.speed
}

fn state(data: &MouseData) -> MouseState {
    MouseState::new(
        data.x,
        data.y,
        data.wheel,
        data.buttons[0],
        data.buttons[1],
        data.buttons[2],
    )
}

fn set_has_mouse(data: &mut MouseData, active: bool) {
    data.pending_buttons.clear();
    data.pending_x = 0;
    data.pending_y = 0;
    data.pending_wheel = 0;
    data.last_absolute = None;
    if active {
        if data.has_mouse {
            return;
        }
        data.has_mouse = true;
        data.fraction_x = 0.0;
        data.fraction_y = 0.0;
        if !test_mode()
            && let Some(window) = data.window
            && !data.fullscreen
            && data.screen_width > 0
            && data.screen_height > 0
        {
            let mut point = Point::default();
            if user32::get_cursor_pos(&mut point)
                && user32::screen_to_client(window.handle(), &mut point)
            {
                (data.x, data.y) = window_to_game(data, point);
                data.wheel_position = 0;
            }
        }
        let area = area(data);
        data.x = clamp(data.x, area.left, area.right);
        data.y = clamp(data.y, area.top, area.bottom);
        if !test_mode() {
            Cursor::show(false);
            data.cursor_hidden = true;
            confine(data);
        }
        return;
    }

    data.has_mouse = false;
    data.events.clear();
    if !test_mode()
        && data.cursor_hidden
        && let Some(window) = data.window
    {
        user32::release_cursor_clip();
        let mut point = game_to_window(data, window.render_rectangle(), data.x, data.y);
        if user32::client_to_screen(window.handle(), &mut point) {
            user32::set_cursor_pos(point.x, point.y);
        }
        Cursor::show(true);
        data.cursor_hidden = false;
    }
}

fn confine(data: &MouseData) {
    let Some(window) = data.window else {
        return;
    };
    let (width, height) = window.client_size();
    let mut top_left = Point { x: 0, y: 0 };
    let mut bottom_right = Point {
        x: width as i32,
        y: height as i32,
    };
    user32::client_to_screen(window.handle(), &mut top_left);
    user32::client_to_screen(window.handle(), &mut bottom_right);
    let clip = Rect {
        left: top_left.x,
        top: top_left.y,
        right: bottom_right.x,
        bottom: bottom_right.y,
    };
    user32::clip_cursor(&clip);
}

fn require_window(data: &MouseData) -> GameWindow {
    data.window
        .unwrap_or_else(|| panic!("The mouse has no window yet."))
}

fn area(data: &MouseData) -> Rect {
    let (width, height) = data.window.map_or((0, 0), |window| window.client_size());
    if width == 0 || height == 0 {
        return Rect {
            left: 0,
            top: 0,
            right: data.screen_width,
            bottom: data.screen_height,
        };
    }
    let (left, top) = window_to_game(data, Point { x: 0, y: 0 });
    let (right, bottom) = window_to_game(
        data,
        Point {
            x: width as i32,
            y: height as i32,
        },
    );
    Rect {
        left,
        top,
        right,
        bottom,
    }
}

fn window_to_game(data: &MouseData, point: Point) -> (i32, i32) {
    let area = require_window(data).render_rectangle();
    if area.width <= 0 || area.height <= 0 {
        return (point.x, point.y);
    }
    (
        ((point.x - area.left()) as f64 * data.screen_width as f64 / area.width as f64).floor()
            as i32,
        ((point.y - area.top()) as f64 * data.screen_height as f64 / area.height as f64).floor()
            as i32,
    )
}

fn game_to_window(data: &MouseData, area: Rectangle, game_x: i32, game_y: i32) -> Point {
    if data.screen_width <= 0 || data.screen_height <= 0 {
        return Point {
            x: game_x,
            y: game_y,
        };
    }
    Point {
        x: area.left()
            + (game_x as f64 * area.width as f64 / data.screen_width as f64).floor() as i32,
        y: area.top()
            + (game_y as f64 * area.height as f64 / data.screen_height as f64).floor() as i32,
    }
}

fn axis(position: &mut i32, fraction: &mut f32, counts: i64, factor: f32) {
    let movement = counts as f32 * factor + *fraction;
    let whole = movement as i32;
    *fraction = movement - whole as f32;
    *position += whole;
}

fn clip(data: &mut MouseData, moved_x: i32, moved_y: i32) -> bool {
    let area = area(data);
    let outside = (moved_x != 0 && (data.x < area.left || data.x >= area.right))
        || (moved_y != 0 && (data.y < area.top || data.y >= area.bottom));
    if !data.fullscreen && !test_mode() {
        return outside;
    }
    if moved_x != 0 {
        data.x = clamp(data.x, area.left, area.right);
    }
    if moved_y != 0 {
        data.y = clamp(data.y, area.top, area.bottom);
    }
    false
}

fn clamp(position: i32, start: i32, end: i32) -> i32 {
    position.clamp(start, (end - 1).max(start))
}

fn is_double_click(data: &mut MouseData, button: i32, time: u32) -> bool {
    let index = button as usize;
    let elapsed = time.saturating_sub(data.press_times[index]);
    let distance_x = data.x - data.last_click_x;
    let distance_y = data.y - data.last_click_y;
    data.last_click_x = data.x;
    data.last_click_y = data.y;
    let double_click = elapsed < data.double_click_time
        && distance_x.abs() <= DOUBLE_CLICK_DISTANCE
        && distance_y.abs() <= DOUBLE_CLICK_DISTANCE;
    data.press_times[index] = if double_click {
        time.wrapping_sub(data.double_click_time)
    } else {
        time
    };
    double_click
}
