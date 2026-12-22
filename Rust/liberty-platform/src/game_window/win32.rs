use std::cell::Cell;

use windows_sys::Win32::Foundation::{HWND, LPARAM, LRESULT, POINT, RECT, WPARAM};
use windows_sys::Win32::UI::Input::{
    GetRawInputData, HRAWINPUT, RAWINPUT, RAWINPUTDEVICE, RAWINPUTHEADER, RID_INPUT, RIM_TYPEMOUSE,
    RegisterRawInputDevices,
};
use windows_sys::Win32::UI::WindowsAndMessaging::{
    CallWindowProcW, ClipCursor, GWLP_WNDPROC, GetCursorPos, GetForegroundWindow, SetCursorPos,
    SetWindowLongPtrW, ShowCursor, WM_ACTIVATEAPP, WM_CLOSE, WM_INPUT, WM_KILLFOCUS, WM_SETFOCUS,
    WM_SYSCOMMAND, WNDPROC,
};

use super::{Message, post, post_raw};
use crate::interop::user32::RawMouse;
use crate::interop::{Point, Rect};
use crate::{Log, SystemCommand, WindowMessage};

const SYSTEM_COMMAND_MASK: u32 = 0xFFF0;

const GENERIC_DESKTOP_USAGE_PAGE: u16 = 1;

const MOUSE_USAGE: u16 = 2;

thread_local! {
    static WINIT_PROCEDURE: Cell<WNDPROC> = const { Cell::new(None) };
}

pub fn watch_messages(window: isize) {
    unsafe {
        let previous = SetWindowLongPtrW(
            window as HWND,
            GWLP_WNDPROC,
            procedure as *const () as isize,
        );
        WINIT_PROCEDURE.set(std::mem::transmute::<isize, WNDPROC>(previous));
    }
}

pub fn register_mouse(window: isize) {
    let device = RAWINPUTDEVICE {
        usUsagePage: GENERIC_DESKTOP_USAGE_PAGE,
        usUsage: MOUSE_USAGE,
        dwFlags: 0,
        hwndTarget: window as HWND,
    };
    if unsafe { RegisterRawInputDevices(&device, 1, size_of::<RAWINPUTDEVICE>() as u32) } == 0 {
        Log::error("The mouse's raw input could not be registered");
    }
}

fn read_mouse(handle: LPARAM) -> Option<RawMouse> {
    let mut input = RAWINPUT::default();
    let mut size = size_of::<RAWINPUT>() as u32;
    let header_size = size_of::<RAWINPUTHEADER>() as u32;
    let read = unsafe {
        GetRawInputData(
            handle as HRAWINPUT,
            RID_INPUT,
            (&raw mut input).cast(),
            &mut size,
            header_size,
        )
    };
    if read == u32::MAX || input.header.dwType != RIM_TYPEMOUSE {
        return None;
    }
    let mouse = unsafe { input.data.mouse };
    let buttons = unsafe { mouse.Anonymous.Anonymous };
    Some(RawMouse {
        flags: mouse.usFlags,
        button_flags: buttons.usButtonFlags,
        button_data: buttons.usButtonData as i16,
        last_x: mouse.lLastX,
        last_y: mouse.lLastY,
    })
}

unsafe extern "system" fn procedure(
    window: HWND,
    message: u32,
    w_param: WPARAM,
    l_param: LPARAM,
) -> LRESULT {
    if message == WM_INPUT
        && let Some(mouse) = read_mouse(l_param)
    {
        post_raw(mouse);
    }
    let kept = match message {
        WM_CLOSE => true,
        WM_SYSCOMMAND => matches!(
            SystemCommand(w_param as u32 & SYSTEM_COMMAND_MASK),
            SystemCommand::Close | SystemCommand::ScreenSave
        ),
        _ => false,
    };
    if kept || matches!(message, WM_ACTIVATEAPP | WM_SETFOCUS | WM_KILLFOCUS) {
        post(Message::new(WindowMessage(message), w_param, l_param));
    }
    if kept {
        0
    } else {
        unsafe { CallWindowProcW(WINIT_PROCEDURE.get(), window, message, w_param, l_param) }
    }
}

pub fn is_foreground(window: isize) -> bool {
    unsafe { GetForegroundWindow() as isize == window }
}

pub fn cursor_position() -> Option<Point> {
    let mut point = POINT::default();
    let found = unsafe { GetCursorPos(&mut point) } != 0;
    found.then_some(Point {
        x: point.x,
        y: point.y,
    })
}

pub fn set_cursor_position(x: i32, y: i32) -> bool {
    unsafe { SetCursorPos(x, y) != 0 }
}

pub fn clip_cursor(area: Option<&Rect>) -> bool {
    let area = area.map(|area| RECT {
        left: area.left,
        top: area.top,
        right: area.right,
        bottom: area.bottom,
    });
    unsafe { ClipCursor(area.as_ref().map_or(std::ptr::null(), |area| area)) != 0 }
}

pub fn show_cursor(show: bool) -> i32 {
    unsafe { ShowCursor(show as i32) }
}
