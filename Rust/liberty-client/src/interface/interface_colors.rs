use crate::common::Rgba;
use crate::interface::WindowManager;
use liberty_platform::FloatConversion;
use std::cell::Cell;

thread_local! {
    static INTERFACE_COLORS_LIGHT_BLUE_ALPHA: Cell<Rgba> = const { Cell::new(rgba(135, 195, 224, 192)) };
    static INTERFACE_COLORS_LIGHT_BLUE: Cell<Rgba> = const { Cell::new(rgba(135, 195, 224, 255)) };
    static INTERFACE_COLORS_GREEN: Cell<Rgba> = const { Cell::new(rgba(59, 191, 29, 255)) };
    static INTERFACE_COLORS_RED: Cell<Rgba> = const { Cell::new(rgba(191, 29, 29, 255)) };
    static INTERFACE_COLORS_YELLOW: Cell<Rgba> = const { Cell::new(rgba(245, 234, 82, 255)) };
    static INTERFACE_COLORS_PURPLE: Cell<Rgba> = const { Cell::new(rgba(136, 0, 194, 255)) };
    static INTERFACE_COLORS_BLUE: Cell<Rgba> = const { Cell::new(rgba(72, 72, 224, 255)) };
    static INTERFACE_COLORS_GRAY: Cell<Rgba> = const { Cell::new(rgba(128, 128, 128, 255)) };
    static INTERFACE_COLORS_LIGHT_GREEN: Cell<Rgba> = const { Cell::new(rgba(168, 251, 197, 255)) };
    static INTERFACE_COLORS_PINK: Cell<Rgba> = const { Cell::new(rgba(255, 126, 253, 255)) };
    static INTERFACE_COLORS_WHITE: Cell<Rgba> = const { Cell::new(rgba(255, 255, 255, 255)) };
    static INTERFACE_COLORS_WAYPOINT: Cell<Rgba> = const { Cell::new(rgba(206, 90, 255, 255)) };
    static INTERFACE_COLORS_BLINK_GRAY: Cell<Rgba> = const { Cell::new(rgba(185, 185, 185, 255)) };
}

const fn rgba(r: u8, g: u8, b: u8, a: u8) -> Rgba {
    Rgba { r, g, b, a }
}

pub struct InterfaceColors;

impl InterfaceColors {
    pub fn light_blue_alpha() -> Rgba {
        INTERFACE_COLORS_LIGHT_BLUE_ALPHA.with(Cell::get)
    }
    pub fn set_light_blue_alpha(value: Rgba) {
        INTERFACE_COLORS_LIGHT_BLUE_ALPHA.with(|cell| cell.set(value));
    }
    pub fn light_blue() -> Rgba {
        INTERFACE_COLORS_LIGHT_BLUE.with(Cell::get)
    }
    pub fn set_light_blue(value: Rgba) {
        INTERFACE_COLORS_LIGHT_BLUE.with(|cell| cell.set(value));
    }
    pub fn green() -> Rgba {
        INTERFACE_COLORS_GREEN.with(Cell::get)
    }
    pub fn set_green(value: Rgba) {
        INTERFACE_COLORS_GREEN.with(|cell| cell.set(value));
    }
    pub fn red() -> Rgba {
        INTERFACE_COLORS_RED.with(Cell::get)
    }
    pub fn set_red(value: Rgba) {
        INTERFACE_COLORS_RED.with(|cell| cell.set(value));
    }
    pub fn yellow() -> Rgba {
        INTERFACE_COLORS_YELLOW.with(Cell::get)
    }
    pub fn set_yellow(value: Rgba) {
        INTERFACE_COLORS_YELLOW.with(|cell| cell.set(value));
    }
    pub fn purple() -> Rgba {
        INTERFACE_COLORS_PURPLE.with(Cell::get)
    }
    pub fn set_purple(value: Rgba) {
        INTERFACE_COLORS_PURPLE.with(|cell| cell.set(value));
    }
    pub fn blue() -> Rgba {
        INTERFACE_COLORS_BLUE.with(Cell::get)
    }
    pub fn set_blue(value: Rgba) {
        INTERFACE_COLORS_BLUE.with(|cell| cell.set(value));
    }
    pub fn gray() -> Rgba {
        INTERFACE_COLORS_GRAY.with(Cell::get)
    }
    pub fn set_gray(value: Rgba) {
        INTERFACE_COLORS_GRAY.with(|cell| cell.set(value));
    }
    pub fn light_green() -> Rgba {
        INTERFACE_COLORS_LIGHT_GREEN.with(Cell::get)
    }
    pub fn set_light_green(value: Rgba) {
        INTERFACE_COLORS_LIGHT_GREEN.with(|cell| cell.set(value));
    }
    pub fn pink() -> Rgba {
        INTERFACE_COLORS_PINK.with(Cell::get)
    }
    pub fn set_pink(value: Rgba) {
        INTERFACE_COLORS_PINK.with(|cell| cell.set(value));
    }
    pub fn white() -> Rgba {
        INTERFACE_COLORS_WHITE.with(Cell::get)
    }
    pub fn set_white(value: Rgba) {
        INTERFACE_COLORS_WHITE.with(|cell| cell.set(value));
    }
    pub fn waypoint() -> Rgba {
        INTERFACE_COLORS_WAYPOINT.with(Cell::get)
    }
    pub fn set_waypoint(value: Rgba) {
        INTERFACE_COLORS_WAYPOINT.with(|cell| cell.set(value));
    }
    pub fn blink_gray() -> Rgba {
        INTERFACE_COLORS_BLINK_GRAY.with(Cell::get)
    }
    pub fn set_blink_gray(value: Rgba) {
        INTERFACE_COLORS_BLINK_GRAY.with(|cell| cell.set(value));
    }
    pub fn blink() -> Rgba {
        Self::blink_first_middle_last(Self::light_blue(), Self::blink_gray(), Self::yellow())
    }
    pub fn blink_color(color: Rgba) -> Rgba {
        let yellow = Self::yellow();
        let half = |color: u8, yellow: u8| {
            (color as i32
                - FloatConversion::float_to_int((yellow as i32 - color as i32) as f32 * -0.5))
                as u8
        };
        let red = half(color.r, yellow.r);
        let green = half(color.g, yellow.g);
        let blue = half(color.b, yellow.b);
        let level = ((red as i32 + green as i32 + blue as i32) / 3) as u8;
        Self::blink_first_middle_last(color, rgba(level, level, level, 255), yellow)
    }
    pub fn blend(start: Rgba, end: Rgba, amount: f32) -> Rgba {
        let channel = |start: u8, end: u8| {
            (start as i32
                + FloatConversion::float_to_int((end as i32 - start as i32) as f32 * amount))
                as u8
        };
        rgba(
            channel(start.r, end.r),
            channel(start.g, end.g),
            channel(start.b, end.b),
            channel(start.a, end.a),
        )
    }
    pub fn blink_first_middle_last(first: Rgba, middle: Rgba, last: Rgba) -> Rgba {
        let blink_time = WindowManager::get_blink_time();
        if !WindowManager::blink() {
            if blink_time < 0.5 {
                return Self::blend(first, middle, blink_time * 2.0);
            }
            return Self::blend(middle, last, (blink_time - 0.5) * 2.0);
        }

        if blink_time < 0.5 {
            return Self::blend(last, middle, blink_time * 2.0);
        }
        Self::blend(middle, first, (blink_time - 0.5) * 2.0)
    }
}
