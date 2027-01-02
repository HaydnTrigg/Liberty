use std::cell::{Cell, RefCell};

use wasm_bindgen::JsCast;
use wasm_bindgen::prelude::*;
use web_sys::{DedicatedWorkerGlobalScope, OffscreenCanvas};

use crate::game_window::{self, Message, PREVIOUS_STATE_FLAG, TRANSITION_FLAG, with_state};
use crate::interop::Point;
use crate::interop::user32::{RAW_MOUSE_WHEEL, RawMouse};
use crate::{Keyboard, Settings, SystemCommand, VirtualKey, WindowMessage, clock};

const HIDDEN_FRAME_MILLISECONDS: i32 = 33;
const MAXIMUM_FRAMES_IN_FLIGHT: u32 = 2;
const LONGEST_HOLD_SECONDS: f64 = 1.0;
const NUDGE_MILLISECONDS: i32 = 2;

struct FrameLoop {
    frame: Closure<dyn FnMut()>,
    scheduled: i32,
}

thread_local! {
    static FRAMES: RefCell<Option<FrameLoop>> = const { RefCell::new(None) };
    static HIDDEN: Cell<bool> = const { Cell::new(false) };
    static FRAMES_IN_FLIGHT: Cell<u32> = const { Cell::new(0) };
    static LAST_SUBMITTED: Cell<f64> = const { Cell::new(0.0) };
    static NUDGE: RefCell<Option<Box<dyn Fn()>>> = const { RefCell::new(None) };
    static NUDGE_SCHEDULED: Cell<bool> = const { Cell::new(false) };
    static NUDGE_TIMER: Closure<dyn FnMut()> = Closure::new(|| {
        NUDGE_SCHEDULED.set(false);
        if FRAMES_IN_FLIGHT.get() > 0 {
            NUDGE.with_borrow(|nudge| {
                if let Some(nudge) = nudge {
                    nudge();
                }
            });
            schedule_nudge();
        }
    });
}

fn scope() -> DedicatedWorkerGlobalScope {
    js_sys::global().unchecked_into()
}

pub fn post_to_page(action: &str, values: &[(&str, JsValue)]) {
    let message = js_sys::Object::new();
    let _ = js_sys::Reflect::set(&message, &"type".into(), &"platform".into());
    let _ = js_sys::Reflect::set(&message, &"action".into(), &action.into());
    for (name, value) in values {
        let _ = js_sys::Reflect::set(&message, &(*name).into(), value);
    }
    let _ = scope().post_message(&message);
}

pub fn download(name: &str, bytes: &[u8]) {
    post_to_page(
        "downloadFile",
        &[
            ("name", name.into()),
            ("bytes", js_sys::Uint8Array::from(bytes).into()),
        ],
    );
}

pub fn attach_canvas(canvas: OffscreenCanvas) {
    game_window::attach_canvas(canvas);
}

pub fn provide_settings(overrides: Option<&str>, file_text: Option<&str>) -> bool {
    Settings::provide(overrides, file_text)
}

pub fn screen(width: i32, height: i32) {
    game_window::backend_set_screen(width, height);
}

pub fn resize(width: u32, height: u32) {
    game_window::backend_resize_canvas(width, height);
}

fn key_text(key: &str) -> Option<Vec<u16>> {
    let text = match key {
        "Enter" => "\r",
        "Tab" => "\t",
        "Backspace" => "\u{8}",
        "Escape" => "\u{1b}",
        _ => {
            let mut characters = key.chars();
            match (characters.next(), characters.next()) {
                (Some(_), None) => key,
                _ => return None,
            }
        }
    };
    Some(text.encode_utf16().collect())
}

fn layout_character(key: &str) -> Option<char> {
    let mut characters = key.chars();
    match (characters.next(), characters.next()) {
        (Some(character), None) => Some(character.to_ascii_lowercase()),
        _ => None,
    }
}

pub fn key(code: &str, key: &str, down: bool, repeat: bool, alt: bool, control: bool) {
    let virtual_key = Keyboard::virtual_key_from_code(code, layout_character(key));
    if virtual_key == VirtualKey::None {
        return;
    }
    let system = (alt && !control)
        || virtual_key == VirtualKey(0x79)
        || (virtual_key == VirtualKey::Menu && !control);
    let scan = (Keyboard::scan_code(virtual_key) as isize) << 16;
    let id = match (down, system) {
        (true, false) => WindowMessage::KeyDown,
        (true, true) => WindowMessage::SystemKeyDown,
        (false, false) => WindowMessage::KeyUp,
        (false, true) => WindowMessage::SystemKeyUp,
    };
    let l_param = if down {
        scan | 1 | if repeat { PREVIOUS_STATE_FLAG } else { 0 }
    } else {
        scan | 1 | PREVIOUS_STATE_FLAG | TRANSITION_FLAG
    };
    let mut message = Message::new(id, virtual_key.0 as u32 as usize, l_param);
    if down && !system {
        let units = if control { None } else { key_text(key) }.unwrap_or_default();
        if let Some(&first) = units.first() {
            Keyboard::remember_character(virtual_key, first);
        }
        message.text = Some(units);
    }
    game_window::post(message);
}

pub fn ime_commit(text: &str) {
    for unit in text.encode_utf16() {
        game_window::post(Message::new(WindowMessage::ImeCharacter, unit as usize, 1));
    }
}

pub fn mouse_move(x: f64, y: f64) {
    let point = Point {
        x: x.floor() as i32,
        y: y.floor() as i32,
    };
    with_state(|state| state.pointer.position = point);
    game_window::post(Message::new(
        WindowMessage::MouseMove,
        0,
        ((point.y as u16 as isize) << 16) | point.x as u16 as isize,
    ));
}

pub fn mouse_button(button: i32, down: bool) {
    let index = match button {
        0 => 0,
        2 => 1,
        1 => 2,
        3 => 3,
        4 => 4,
        _ => return,
    };
    let down_flag = 1u16 << (index * 2);
    game_window::post_raw(RawMouse {
        button_flags: if down { down_flag } else { down_flag << 1 },
        ..RawMouse::default()
    });
}

pub fn mouse_wheel(delta_y: f64, delta_mode: u32) {
    let units = match delta_mode {
        0 => -delta_y * 120.0 / 100.0,
        1 => -delta_y * 120.0 / 3.0,
        _ => -delta_y * 120.0,
    }
    .round() as i32;
    if units != 0 {
        game_window::post_raw(RawMouse {
            button_flags: RAW_MOUSE_WHEEL,
            button_data: units.clamp(i16::MIN as i32, i16::MAX as i32) as i16,
            ..RawMouse::default()
        });
    }
}

pub fn focus(focused: bool) {
    with_state(|state| state.pointer.focused = focused);
    game_window::post(Message::new(
        WindowMessage::ActivateApp,
        focused as usize,
        0,
    ));
    game_window::post(Message::new(
        if focused {
            WindowMessage::SetFocus
        } else {
            WindowMessage::KillFocus
        },
        0,
        0,
    ));
}

pub fn close() {
    game_window::post(Message::new(
        WindowMessage::SystemCommand,
        SystemCommand::Close.0 as usize,
        0,
    ));
}

fn text(event: &JsValue, name: &str) -> String {
    js_sys::Reflect::get(event, &name.into())
        .ok()
        .and_then(|value| value.as_string())
        .unwrap_or_default()
}

fn number(event: &JsValue, name: &str) -> f64 {
    js_sys::Reflect::get(event, &name.into())
        .ok()
        .and_then(|value| value.as_f64())
        .unwrap_or(0.0)
}

fn flag(event: &JsValue, name: &str) -> bool {
    js_sys::Reflect::get(event, &name.into())
        .ok()
        .is_some_and(|value| value.is_truthy())
}

pub fn handle_page_event(event: &JsValue) -> bool {
    match text(event, "kind").as_str() {
        "keydown" | "keyup" => key(
            &text(event, "code"),
            &text(event, "key"),
            text(event, "kind") == "keydown",
            flag(event, "repeat"),
            flag(event, "altKey"),
            flag(event, "ctrlKey"),
        ),
        "ime" => ime_commit(&text(event, "text")),
        "mousemove" => mouse_move(number(event, "x"), number(event, "y")),
        "mousedown" | "mouseup" => mouse_button(
            number(event, "button") as i32,
            text(event, "kind") == "mousedown",
        ),
        "wheel" => mouse_wheel(number(event, "deltaY"), number(event, "deltaMode") as u32),
        "focus" => focus(true),
        "blur" => focus(false),
        "resize" => resize(
            number(event, "width") as u32,
            number(event, "height") as u32,
        ),
        "screen" => screen(
            number(event, "width") as i32,
            number(event, "height") as i32,
        ),
        "fullscreen" => game_window::backend_fullscreen_changed(flag(event, "active")),
        "close" => close(),
        "visible" => set_visible(flag(event, "visible")),
        _ => return false,
    }
    true
}

pub fn run_frames(mut frame: impl FnMut() -> bool + 'static) {
    let frame = Closure::<dyn FnMut()>::new(move || {
        if is_graphics_behind() || frame() {
            schedule_frame();
        } else {
            FRAMES.take();
        }
    });
    FRAMES.set(Some(FrameLoop {
        frame,
        scheduled: 0,
    }));
    schedule_frame();
}

pub fn set_visible(visible: bool) {
    if HIDDEN.get() != visible {
        return;
    }
    FRAMES.with_borrow(|frames| {
        if let Some(frames) = frames {
            if visible {
                scope().clear_timeout_with_handle(frames.scheduled);
            } else {
                let _ = scope().cancel_animation_frame(frames.scheduled);
            }
        }
    });
    HIDDEN.set(!visible);
    schedule_frame();
}

/**
 * Counts a frame given to the graphics processor, until `frame_finished`. The frame loop holds while
 * too many are unfinished: Firefox does not hold it by itself, and shows hardly any frame once they
 * pile up. Firefox also looks for finished work only every 100 ms or on a submit, so `nudge` has to
 * submit nothing.
 */
pub fn frame_submitted(nudge: impl Fn() + 'static) {
    FRAMES_IN_FLIGHT.set(FRAMES_IN_FLIGHT.get() + 1);
    LAST_SUBMITTED.set(clock::timestamp());
    NUDGE.set(Some(Box::new(nudge)));
    schedule_nudge();
}

pub fn frame_finished() {
    FRAMES_IN_FLIGHT.set(FRAMES_IN_FLIGHT.get().saturating_sub(1));
}

fn is_graphics_behind() -> bool {
    FRAMES_IN_FLIGHT.get() >= MAXIMUM_FRAMES_IN_FLIGHT
        && clock::elapsed_seconds(LAST_SUBMITTED.get()) < LONGEST_HOLD_SECONDS
}

fn schedule_nudge() {
    if NUDGE_SCHEDULED.replace(true) {
        return;
    }
    NUDGE_TIMER.with(|timer| {
        let _ = scope().set_timeout_with_callback_and_timeout_and_arguments_0(
            timer.as_ref().unchecked_ref(),
            NUDGE_MILLISECONDS,
        );
    });
}

fn schedule_frame() {
    FRAMES.with_borrow_mut(|frames| {
        let Some(frames) = frames else {
            return;
        };
        let callback = frames.frame.as_ref().unchecked_ref();
        let scheduled = if HIDDEN.get() {
            scope().set_timeout_with_callback_and_timeout_and_arguments_0(
                callback,
                HIDDEN_FRAME_MILLISECONDS,
            )
        } else {
            scope().request_animation_frame(callback)
        };
        frames.scheduled = scheduled.expect("The browser takes no more frames.");
    });
}
