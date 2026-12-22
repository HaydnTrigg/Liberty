use std::cell::{Cell, RefCell};
use std::sync::Arc;
use std::time::Duration;

use winit::application::ApplicationHandler;
use winit::dpi::{PhysicalPosition, PhysicalSize};
#[cfg(not(windows))]
use winit::event::{DeviceEvent, DeviceId, MouseButton, MouseScrollDelta};
use winit::event::{ElementState, Ime, KeyEvent, WindowEvent};
use winit::event_loop::{ActiveEventLoop, EventLoop};
use winit::keyboard::{Key, ModifiersState, PhysicalKey};
use winit::platform::modifier_supplement::KeyEventExtModifierSupplement;
use winit::platform::pump_events::EventLoopExtPumpEvents;
#[cfg(windows)]
use winit::platform::windows::{IconExtWindows, WindowAttributesExtWindows};
#[cfg(not(windows))]
use winit::window::CursorGrabMode;
use winit::window::Icon;
use winit::window::{Fullscreen, Window, WindowAttributes, WindowId, WindowLevel};

#[cfg(not(windows))]
use super::post_raw;
#[cfg(windows)]
use super::win32;
use super::with_state;
use super::{
    Message, PREVIOUS_STATE_FLAG, TRANSITION_FLAG, VideoMode, WindowIcon, WindowMode, post,
};
use crate::interop::Point;
use crate::interop::user32;
use crate::{Keyboard, VirtualKey, WindowMessage};
#[cfg(not(windows))]
use crate::{SystemCommand, interop::user32::RawMouse};

pub enum SurfaceTarget {
    Window(Arc<Window>),
}

thread_local! {
    static EVENT_LOOP: RefCell<Option<EventLoop<()>>> = const { RefCell::new(None) };
    static MODIFIERS: Cell<ModifiersState> = const { Cell::new(ModifiersState::empty()) };
    #[cfg(not(windows))]
    static MOTION_REMAINDER: Cell<(f64, f64)> = const { Cell::new((0.0, 0.0)) };
}

pub struct Backend {
    window: Arc<Window>,
}

struct Pump {
    pending: Option<WindowAttributes>,
    created: Option<Result<Window, String>>,
}

impl Pump {
    fn create(&mut self, event_loop: &ActiveEventLoop) {
        if let Some(attributes) = self.pending.take() {
            self.created = Some(
                event_loop
                    .create_window(attributes)
                    .map_err(|error| error.to_string()),
            );
        }
    }
}

impl ApplicationHandler for Pump {
    fn resumed(&mut self, event_loop: &ActiveEventLoop) {
        self.create(event_loop);
    }

    fn about_to_wait(&mut self, event_loop: &ActiveEventLoop) {
        self.create(event_loop);
    }

    fn window_event(
        &mut self,
        _event_loop: &ActiveEventLoop,
        _window: WindowId,
        event: WindowEvent,
    ) {
        translate_window_event(event);
    }

    #[cfg(not(windows))]
    fn device_event(
        &mut self,
        _event_loop: &ActiveEventLoop,
        _device: DeviceId,
        event: DeviceEvent,
    ) {
        if let DeviceEvent::MouseMotion { delta } = event {
            let (remainder_x, remainder_y) = MOTION_REMAINDER.get();
            let (x, y) = (delta.0 + remainder_x, delta.1 + remainder_y);
            let (whole_x, whole_y) = (x.trunc(), y.trunc());
            MOTION_REMAINDER.set((x - whole_x, y - whole_y));
            if whole_x != 0.0 || whole_y != 0.0 {
                post_raw(RawMouse {
                    last_x: whole_x as i32,
                    last_y: whole_y as i32,
                    ..RawMouse::default()
                });
            }
        }
    }
}

fn pump(pump: &mut Pump) {
    EVENT_LOOP.with(|event_loop| {
        if let Some(event_loop) = event_loop.borrow_mut().as_mut() {
            let _ = event_loop.pump_app_events(Some(Duration::ZERO), pump);
        }
    });
}

#[cfg(not(windows))]
fn button_index(button: MouseButton) -> Option<u16> {
    match button {
        MouseButton::Left => Some(0),
        MouseButton::Right => Some(1),
        MouseButton::Middle => Some(2),
        MouseButton::Back => Some(3),
        MouseButton::Forward => Some(4),
        MouseButton::Other(_) => None,
    }
}

fn layout_character(event: &KeyEvent) -> Option<char> {
    match event.key_without_modifiers() {
        Key::Character(text) => {
            let mut characters = text.chars();
            match (characters.next(), characters.next()) {
                (Some(character), None) => Some(character),
                _ => None,
            }
        }
        _ => None,
    }
}

fn translate_key(event: KeyEvent) {
    let PhysicalKey::Code(code) = event.physical_key else {
        return;
    };
    let key = Keyboard::virtual_key_from_code(&format!("{code:?}"), layout_character(&event));
    if key == VirtualKey::None {
        return;
    }
    let modifiers = MODIFIERS.get();
    let system = (modifiers.alt_key() && !modifiers.control_key())
        || key == VirtualKey(0x79)
        || (key == VirtualKey::Menu && !modifiers.control_key());
    let scan = (Keyboard::scan_code(key) as isize) << 16;
    let down = event.state == ElementState::Pressed;
    let id = match (down, system) {
        (true, false) => WindowMessage::KeyDown,
        (true, true) => WindowMessage::SystemKeyDown,
        (false, false) => WindowMessage::KeyUp,
        (false, true) => WindowMessage::SystemKeyUp,
    };
    let l_param = if down {
        scan | 1 | if event.repeat { PREVIOUS_STATE_FLAG } else { 0 }
    } else {
        scan | 1 | PREVIOUS_STATE_FLAG | TRANSITION_FLAG
    };
    let mut message = Message::new(id, key.0 as u32 as usize, l_param);
    if down && !system {
        let units: Vec<u16> = event
            .text
            .as_deref()
            .unwrap_or("")
            .chars()
            .filter(|character| !('\u{F700}'..='\u{F8FF}').contains(character))
            .flat_map(|character| {
                let mut buffer = [0u16; 2];
                character.encode_utf16(&mut buffer).to_vec()
            })
            .collect();
        if let Some(&first) = units.first() {
            Keyboard::remember_character(key, first);
        }
        message.text = Some(units);
    }
    post(message);
}

fn translate_window_event(event: WindowEvent) {
    match event {
        WindowEvent::KeyboardInput { event, .. } => translate_key(event),
        WindowEvent::ModifiersChanged(modifiers) => MODIFIERS.set(modifiers.state()),
        WindowEvent::Ime(Ime::Commit(text)) => {
            for unit in text.encode_utf16() {
                post(Message::new(WindowMessage::ImeCharacter, unit as usize, 1));
            }
        }
        #[cfg(not(windows))]
        WindowEvent::Focused(focused) => {
            with_state(|state| state.pointer.focused = focused);
            post(Message::new(
                WindowMessage::ActivateApp,
                focused as usize,
                0,
            ));
            post(Message::new(
                if focused {
                    WindowMessage::SetFocus
                } else {
                    WindowMessage::KillFocus
                },
                0,
                0,
            ));
        }
        WindowEvent::CursorMoved { position, .. } => {
            let point = Point {
                x: position.x.floor() as i32,
                y: position.y.floor() as i32,
            };
            #[cfg(not(windows))]
            with_state(|state| state.pointer.position = point);
            post(Message::new(
                WindowMessage::MouseMove,
                0,
                ((point.y as u16 as isize) << 16) | point.x as u16 as isize,
            ));
        }
        #[cfg(windows)]
        WindowEvent::ScaleFactorChanged {
            mut inner_size_writer,
            ..
        } => {
            if let Some((width, height)) = with_state(|state| state.backend.client_size()) {
                let _ = inner_size_writer
                    .request_inner_size(PhysicalSize::new(width as u32, height as u32));
            }
        }
        #[cfg(not(windows))]
        WindowEvent::MouseInput { state, button, .. } => {
            if let Some(index) = button_index(button) {
                let down_flag = 1u16 << (index * 2);
                let button_flags = if state == ElementState::Pressed {
                    down_flag
                } else {
                    down_flag << 1
                };
                post_raw(RawMouse {
                    button_flags,
                    ..RawMouse::default()
                });
            }
        }
        #[cfg(not(windows))]
        WindowEvent::MouseWheel { delta, .. } => {
            let units = match delta {
                MouseScrollDelta::LineDelta(_, y) => (y * 120.0).round() as i32,
                MouseScrollDelta::PixelDelta(position) => position.y.round() as i32,
            };
            if units != 0 {
                post_raw(RawMouse {
                    button_flags: user32::RAW_MOUSE_WHEEL,
                    button_data: units.clamp(i16::MIN as i32, i16::MAX as i32) as i16,
                    ..RawMouse::default()
                });
            }
        }
        #[cfg(not(windows))]
        WindowEvent::CloseRequested => post(Message::new(
            WindowMessage::SystemCommand,
            SystemCommand::Close.0 as usize,
            0,
        )),
        _ => {}
    }
}

#[cfg(not(windows))]
fn icon_from_ico(ico: &[u8]) -> Option<Icon> {
    let number = |offset: usize, size: usize| {
        ico.get(offset..offset + size).map(|bytes| {
            bytes
                .iter()
                .rev()
                .fold(0, |value, &byte| value << 8 | byte as usize)
        })
    };
    let (width, height, pixels) = (0..number(4, 2)?)
        .filter_map(|index| {
            let start = number(6 + index * 16 + 12, 4)?;
            (number(start + 14, 2)? == 32).then_some((
                number(start + 4, 4)?,
                number(start + 8, 4)? / 2,
                start + number(start, 4)?,
            ))
        })
        .max_by_key(|&(width, _, _)| width)?;
    let row_bytes = width * 4;
    let mut rgba = Vec::with_capacity(row_bytes * height);
    for row in (0..height).rev() {
        let start = pixels + row * row_bytes;
        for [blue, green, red, alpha] in ico.get(start..start + row_bytes)?.as_chunks::<4>().0 {
            rgba.extend([*red, *green, *blue, *alpha]);
        }
    }
    Icon::from_rgba(rgba, width as u32, height as u32).ok()
}

impl Backend {
    pub fn create(
        icon: Option<WindowIcon>,
        mode: WindowMode,
        width: i32,
        height: i32,
    ) -> Result<Backend, String> {
        EVENT_LOOP.with(|event_loop| -> Result<(), String> {
            let mut event_loop = event_loop.borrow_mut();
            if event_loop.is_none() {
                *event_loop = Some(EventLoop::new().map_err(|error| error.to_string())?);
            }
            Ok(())
        })?;
        let show_command = super::GameWindow::show_command();
        let mut attributes = Window::default_attributes()
            .with_title(super::GameWindow::NAME)
            .with_visible(false)
            .with_active(
                !Self::is_minimized(show_command) && show_command != user32::SHOW_NO_ACTIVATE,
            )
            .with_resizable(true)
            .with_inner_size(PhysicalSize::new(width.max(1) as u32, height.max(1) as u32));
        if !mode.is_windowed() {
            attributes = attributes.with_position(PhysicalPosition::new(0, 0));
        }
        #[cfg(not(windows))]
        {
            attributes =
                attributes.with_window_icon(icon.and_then(|icon| icon_from_ico(&icon.image)));
        }
        #[cfg(windows)]
        {
            let icon = icon.and_then(|icon| Icon::from_resource(icon.resource, None).ok());
            attributes = attributes
                .with_window_icon(icon.clone())
                .with_taskbar_icon(icon);
            attributes = attributes
                .with_class_name(super::GameWindow::NAME)
                .with_drag_and_drop(false);
        }
        let mut handler = Pump {
            pending: Some(attributes),
            created: None,
        };
        for _ in 0..1000 {
            pump(&mut handler);
            if handler.created.is_some() {
                break;
            }
            std::thread::sleep(Duration::from_millis(1));
        }
        match handler.created {
            Some(Ok(window)) => {
                let backend = Backend {
                    window: Arc::new(window),
                };
                #[cfg(windows)]
                {
                    win32::watch_messages(backend.native_handle());
                    win32::register_mouse(backend.native_handle());
                }
                Ok(backend)
            }
            Some(Err(error)) => Err(error),
            None => Err("the event loop did not start".to_string()),
        }
    }

    fn is_minimized(show_command: i32) -> bool {
        matches!(
            show_command,
            user32::SHOW_MINIMIZED
                | user32::SHOW_MINIMIZED_NO_ACTIVATE
                | user32::SHOW_MINIMIZED_NOT_ACTIVE
                | user32::SHOW_FORCE_MINIMIZE
        )
    }

    pub fn pump_events() {
        let mut handler = Pump {
            pending: None,
            created: None,
        };
        pump(&mut handler);
    }

    #[cfg(not(windows))]
    pub fn has_focus(&self) -> bool {
        self.window.has_focus()
    }

    pub fn surface_target(&self) -> SurfaceTarget {
        SurfaceTarget::Window(self.window.clone())
    }

    pub fn client_size(&self) -> (i32, i32) {
        let size = self.window.inner_size();
        (size.width as i32, size.height as i32)
    }

    pub fn client_origin(&self) -> (i32, i32) {
        self.window
            .inner_position()
            .map(|position| (position.x, position.y))
            .unwrap_or((0, 0))
    }

    pub fn set_mode(
        &self,
        mode: WindowMode,
        width: i32,
        height: i32,
        hidden: bool,
        show_command: i32,
        active: bool,
    ) {
        let size = PhysicalSize::new(width.max(1) as u32, height.max(1) as u32);
        let monitor = self.window.current_monitor();
        let exclusive = || {
            let modes = monitor
                .as_ref()?
                .video_modes()
                .filter(|video_mode| video_mode.size() == size);
            modes.max_by_key(|video_mode| {
                (video_mode.bit_depth(), video_mode.refresh_rate_millihertz())
            })
        };
        let fullscreen = match mode {
            WindowMode::Windowed => None,
            WindowMode::Borderless => Some(Fullscreen::Borderless(monitor.clone())),
            WindowMode::Fullscreen => Some(exclusive().map_or_else(
                || Fullscreen::Borderless(monitor.clone()),
                Fullscreen::Exclusive,
            )),
        };
        if let Some(fullscreen) = fullscreen {
            self.window.set_fullscreen(Some(fullscreen));
            self.set_topmost(mode == WindowMode::Fullscreen && active);
            self.window.set_visible(true);
            return;
        }
        self.window.set_fullscreen(None);
        self.window.set_decorations(true);
        let _ = self.window.request_inner_size(size);
        self.window.set_window_level(WindowLevel::Normal);
        if hidden || show_command == user32::SHOW_HIDE {
            self.window.set_visible(false);
            return;
        }
        self.window.set_visible(true);
        self.window.set_minimized(Self::is_minimized(show_command));
        if show_command == user32::SHOW_MAXIMIZED {
            self.window.set_maximized(true);
        }
    }

    pub fn set_topmost(&self, topmost: bool) {
        self.window.set_window_level(if topmost {
            WindowLevel::AlwaysOnTop
        } else {
            WindowLevel::Normal
        });
    }

    pub fn set_title(&self, title: &str) {
        self.window.set_title(title);
    }

    #[cfg(not(windows))]
    pub fn set_cursor_visible(&self, visible: bool) {
        self.window.set_cursor_visible(visible);
    }

    #[cfg(not(windows))]
    pub fn set_cursor_clip(&self, clip: bool) -> bool {
        if !clip {
            return self.window.set_cursor_grab(CursorGrabMode::None).is_ok();
        }
        self.window
            .set_cursor_grab(CursorGrabMode::Confined)
            .or_else(|_| self.window.set_cursor_grab(CursorGrabMode::Locked))
            .is_ok()
    }

    #[cfg(not(windows))]
    pub fn set_cursor_position(&self, x: i32, y: i32) -> bool {
        self.window
            .set_cursor_position(PhysicalPosition::new(x, y))
            .is_ok()
    }

    pub fn set_ime_allowed(&self, allowed: bool) {
        self.window.set_ime_allowed(allowed);
    }

    pub fn set_ime_cursor_area(&self, x: i32, y: i32, width: i32, height: i32) {
        self.window.set_ime_cursor_area(
            PhysicalPosition::new(x, y),
            PhysicalSize::new(width.max(0) as u32, height.max(0) as u32),
        );
    }

    pub fn screen_size(&self) -> (i32, i32) {
        self.window
            .primary_monitor()
            .or_else(|| self.window.current_monitor())
            .map(|monitor| (monitor.size().width as i32, monitor.size().height as i32))
            .unwrap_or((0, 0))
    }

    pub fn virtual_screen(&self) -> (i32, i32, i32, i32) {
        let mut bounds: Option<(i32, i32, i32, i32)> = None;
        for monitor in self.window.available_monitors() {
            let (position, size) = (monitor.position(), monitor.size());
            let (left, top, right, bottom) = (
                position.x,
                position.y,
                position.x + size.width as i32,
                position.y + size.height as i32,
            );
            bounds = Some(match bounds {
                None => (left, top, right, bottom),
                Some((l, t, r, b)) => (l.min(left), t.min(top), r.max(right), b.max(bottom)),
            });
        }
        let (left, top, right, bottom) = bounds.unwrap_or((0, 0, 0, 0));
        (left, top, right - left, bottom - top)
    }

    pub fn video_modes(&self) -> Vec<VideoMode> {
        // Wayland reports no current monitor until the window is mapped, so list every monitor then.
        let monitors: Vec<_> = match self
            .window
            .current_monitor()
            .or_else(|| self.window.primary_monitor())
        {
            Some(monitor) => vec![monitor],
            None => self.window.available_monitors().collect(),
        };
        let mut modes = Vec::new();
        for monitor in monitors {
            let mut found = false;
            for mode in monitor.video_modes() {
                found = true;
                let entry = VideoMode {
                    width: mode.size().width,
                    height: mode.size().height,
                    refresh_rate: (mode.refresh_rate_millihertz() as f64 / 1000.0).round() as u32,
                };
                if !modes.contains(&entry) {
                    modes.push(entry);
                }
            }
            if !found {
                // Some compositors report no video modes, so use the monitor's current size.
                let size = monitor.size();
                let refresh_rate = monitor
                    .refresh_rate_millihertz()
                    .map_or(60, |rate| (rate as f64 / 1000.0).round() as u32);
                let entry = VideoMode {
                    width: size.width,
                    height: size.height,
                    refresh_rate,
                };
                if !modes.contains(&entry) {
                    modes.push(entry);
                }
            }
        }
        modes
    }

    pub fn destroy(&self) {
        #[cfg(not(windows))]
        {
            let _ = self.window.set_cursor_grab(CursorGrabMode::None);
            self.window.set_cursor_visible(true);
        }
        self.window.set_visible(false);
    }

    #[cfg(windows)]
    pub fn native_handle(&self) -> isize {
        use winit::raw_window_handle::{HasWindowHandle, RawWindowHandle};
        match self.window.window_handle().map(|handle| handle.as_raw()) {
            Ok(RawWindowHandle::Win32(handle)) => handle.hwnd.get(),
            _ => 0,
        }
    }
}

pub fn take_fullscreen_change() -> Option<bool> {
    None
}

#[cfg(windows)]
pub fn startup_show_command() -> i32 {
    use windows_sys::Win32::System::Threading::{
        GetStartupInfoW, STARTF_USESHOWWINDOW, STARTUPINFOW,
    };
    let mut startup = STARTUPINFOW {
        cb: size_of::<STARTUPINFOW>() as u32,
        ..Default::default()
    };
    unsafe {
        GetStartupInfoW(&mut startup);
    }
    if (startup.dwFlags & STARTF_USESHOWWINDOW) != 0 {
        startup.wShowWindow as i32
    } else {
        user32::SHOW_NORMAL
    }
}

#[cfg(not(windows))]
pub fn startup_show_command() -> i32 {
    user32::SHOW_NORMAL
}
