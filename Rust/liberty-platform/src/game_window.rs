use std::cell::{Cell, RefCell};
use std::collections::VecDeque;
use std::panic::{AssertUnwindSafe, catch_unwind};

use crate::input::Mouse;
#[cfg(not(windows))]
use crate::interop::Point;
use crate::interop::Rect;
use crate::interop::user32::{self, RawMouse};
use crate::{
    Ime, KeyInput, Keyboard, Log, Rectangle, VirtualKey, WindowMessage, WindowMessageHandler,
};

#[cfg(not(target_arch = "wasm32"))]
#[path = "game_window/native.rs"]
mod backend;

#[cfg(target_arch = "wasm32")]
#[path = "game_window/web_canvas.rs"]
mod backend;

#[cfg(windows)]
#[path = "game_window/win32.rs"]
pub(crate) mod win32;

pub use backend::SurfaceTarget;

pub(crate) use backend::Backend;

#[cfg(target_arch = "wasm32")]
pub(crate) use backend::{
    attach_canvas, fullscreen_changed as backend_fullscreen_changed,
    resize_canvas as backend_resize_canvas, set_screen as backend_set_screen,
};

pub(crate) const MAIN_HANDLE: isize = 1;

pub(crate) const PREVIOUS_STATE_FLAG: isize = 0x40000000;

pub(crate) const TRANSITION_FLAG: isize = 0x80000000_u32 as isize;

pub type KeyHandler = Box<dyn FnMut(KeyInput) -> bool>;

pub type BeforePump = Box<dyn FnMut()>;

pub type KeyDownHandler = Box<dyn FnMut(VirtualKey)>;

#[derive(Clone, PartialEq, Eq, Debug)]
pub struct WindowIcon {
    pub resource: u16,
    pub image: Vec<u8>,
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub enum WindowMode {
    Windowed,
    #[default]
    Borderless,
    Fullscreen,
}

impl WindowMode {
    #[cfg(not(target_arch = "wasm32"))]
    pub const OFFERED: &[WindowMode] = &[
        WindowMode::Windowed,
        WindowMode::Borderless,
        WindowMode::Fullscreen,
    ];

    #[cfg(target_arch = "wasm32")]
    pub const OFFERED: &[WindowMode] = &[WindowMode::Borderless, WindowMode::Fullscreen];

    const ALL: [WindowMode; 3] = [
        WindowMode::Windowed,
        WindowMode::Borderless,
        WindowMode::Fullscreen,
    ];

    pub fn offered(self) -> WindowMode {
        if Self::OFFERED.contains(&self) {
            self
        } else {
            WindowMode::Borderless
        }
    }

    pub fn is_windowed(self) -> bool {
        self == WindowMode::Windowed
    }

    pub fn uses_resolution(self) -> bool {
        self != WindowMode::Borderless
    }

    pub fn name(self) -> &'static str {
        match self {
            WindowMode::Windowed => "windowed",
            WindowMode::Borderless => "borderless",
            WindowMode::Fullscreen => "fullscreen",
        }
    }

    pub fn from_name(name: &str) -> Option<WindowMode> {
        Self::ALL
            .into_iter()
            .find(|mode| mode.name().eq_ignore_ascii_case(name.trim()))
    }
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct VideoMode {
    pub width: u32,
    pub height: u32,
    pub refresh_rate: u32,
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug)]
pub struct KeyDownSubscription(u64);

#[derive(Clone, Debug)]
pub(crate) struct Message {
    pub id: WindowMessage,
    pub w_param: usize,
    pub l_param: isize,
    pub time: u32,
    pub raw: Option<RawMouse>,
    pub text: Option<Vec<u16>>,
}

impl Message {
    pub fn new(id: WindowMessage, w_param: usize, l_param: isize) -> Self {
        Self {
            id,
            w_param,
            l_param,
            time: crate::clock::tick_count(),
            raw: None,
            text: None,
        }
    }
}

pub(crate) struct WindowState {
    pub backend: Backend,
    pub render_width: i32,
    pub render_height: i32,
    pub application_active: bool,
    pub mode: WindowMode,
    pub destroyed: bool,
    #[cfg(not(windows))]
    pub pointer: Pointer,
}

#[cfg(not(windows))]
#[derive(Default)]
pub(crate) struct Pointer {
    pub focused: bool,
    pub position: Point,
    pub show_count: i32,
    pub clipped: bool,
}

#[derive(Default)]
struct Callbacks {
    message: Option<WindowMessageHandler>,
    key: Option<KeyHandler>,
    before_pump: Option<BeforePump>,
    key_down: Vec<(u64, KeyDownHandler)>,
    key_down_removed: Vec<u64>,
    next_key_down: u64,
}

thread_local! {
    static STATE: RefCell<Option<WindowState>> = const { RefCell::new(None) };
    static CALLBACKS: RefCell<Callbacks> = RefCell::new(Callbacks::default());
    static QUEUE: RefCell<VecDeque<Message>> = const { RefCell::new(VecDeque::new()) };
    static QUIT_POSTED: Cell<Option<i32>> = const { Cell::new(None) };
    static QUIT: Cell<bool> = const { Cell::new(false) };
    static EXIT_CODE: Cell<i32> = const { Cell::new(0) };
    static MESSAGE_TIME: Cell<u32> = const { Cell::new(0) };
    static SHOW_COMMAND: Cell<i32> = Cell::new(backend::startup_show_command());
}

pub(crate) fn with_state<R>(action: impl FnOnce(&mut WindowState) -> R) -> Option<R> {
    STATE.with(|state| state.borrow_mut().as_mut().map(action))
}

pub(crate) fn with_live_state<R>(
    window: isize,
    action: impl FnOnce(&mut WindowState) -> R,
) -> Option<R> {
    if window != MAIN_HANDLE {
        return None;
    }
    with_state(|state| {
        if state.destroyed {
            None
        } else {
            Some(action(state))
        }
    })
    .flatten()
}

pub(crate) fn post(message: Message) {
    QUEUE.with(|queue| {
        let mut queue = queue.borrow_mut();
        if let (Some(raw), Some(last)) = (message.raw, queue.back_mut())
            && let Some(last_raw) = last.raw.as_mut()
            && last.id == WindowMessage::Input
            && message.id == WindowMessage::Input
            && raw.is_motion_only()
            && last_raw.is_motion_only()
        {
            last_raw.last_x = last_raw.last_x.wrapping_add(raw.last_x);
            last_raw.last_y = last_raw.last_y.wrapping_add(raw.last_y);
            return;
        }
        queue.push_back(message);
    });
}

pub(crate) fn post_raw(raw: RawMouse) {
    let mut message = Message::new(WindowMessage::Input, 0, 0);
    message.raw = Some(raw);
    post(message);
}

pub(crate) fn post_quit(exit_code: i32) {
    QUIT_POSTED.set(Some(exit_code));
}

pub(crate) fn message_time() -> u32 {
    MESSAGE_TIME.get()
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug)]
pub struct GameWindow {
    handle: isize,
}

impl GameWindow {
    pub const NAME: &str = "Liberty";

    pub const DEFAULT_WIDTH: i32 = 640;

    pub const DEFAULT_HEIGHT: i32 = 480;

    pub fn show_command() -> i32 {
        SHOW_COMMAND.get()
    }

    pub fn set_show_command(command: i32) {
        SHOW_COMMAND.set(command);
    }

    pub fn main() -> Option<GameWindow> {
        STATE.with(|state| {
            state.borrow().as_ref().map(|_| GameWindow {
                handle: MAIN_HANDLE,
            })
        })
    }

    pub fn exit_code() -> i32 {
        EXIT_CODE.get()
    }

    pub fn handle(&self) -> isize {
        self.handle
    }

    pub fn render_width(&self) -> i32 {
        with_state(|state| state.render_width).unwrap_or(0)
    }

    pub fn render_height(&self) -> i32 {
        with_state(|state| state.render_height).unwrap_or(0)
    }

    pub fn render_rectangle(&self) -> Rectangle {
        let client = self.client_rectangle();
        Rectangle::fitted(
            self.render_width(),
            self.render_height(),
            client.right,
            client.bottom,
        )
    }

    pub fn client_size(&self) -> (u32, u32) {
        let client = self.client_rectangle();
        (client.right.max(0) as u32, client.bottom.max(0) as u32)
    }

    pub fn surface_target(&self) -> Option<SurfaceTarget> {
        with_state(|state| state.backend.surface_target())
    }

    pub fn video_modes(&self) -> Vec<VideoMode> {
        with_state(|state| state.backend.video_modes()).unwrap_or_default()
    }

    pub fn take_fullscreen_change(&self) -> Option<bool> {
        backend::take_fullscreen_change()
    }

    pub fn add_key_down(&self, handler: KeyDownHandler) -> KeyDownSubscription {
        CALLBACKS.with(|callbacks| {
            let mut callbacks = callbacks.borrow_mut();
            callbacks.next_key_down += 1;
            let id = callbacks.next_key_down;
            callbacks.key_down.push((id, handler));
            KeyDownSubscription(id)
        })
    }

    pub fn remove_key_down(&self, subscription: KeyDownSubscription) {
        CALLBACKS.with(|callbacks| {
            let mut callbacks = callbacks.borrow_mut();
            let before = callbacks.key_down.len();
            callbacks.key_down.retain(|(id, _)| *id != subscription.0);
            if callbacks.key_down.len() == before {
                callbacks.key_down_removed.push(subscription.0);
            }
        });
    }

    pub fn create(
        icon: Option<WindowIcon>,
        mode: WindowMode,
        width: i32,
        height: i32,
        message: WindowMessageHandler,
        key: KeyHandler,
        before_pump: BeforePump,
    ) -> GameWindow {
        if Self::main().is_some() {
            panic!("The game window exists already.");
        }
        let width = if width != 0 {
            width
        } else {
            Self::DEFAULT_WIDTH
        };
        let height = if height != 0 {
            height
        } else {
            Self::DEFAULT_HEIGHT
        };
        let backend = match Backend::create(icon, mode, width, height) {
            Ok(backend) => backend,
            Err(error) => panic!("The game window could not be made ({error})."),
        };
        #[cfg(not(windows))]
        let pointer = Pointer {
            focused: backend.has_focus(),
            ..Pointer::default()
        };
        STATE.with(|state| {
            *state.borrow_mut() = Some(WindowState {
                backend,
                render_width: 0,
                render_height: 0,
                application_active: true,
                mode: WindowMode::Windowed,
                destroyed: false,
                #[cfg(not(windows))]
                pointer,
            });
        });
        CALLBACKS.with(|callbacks| {
            let mut callbacks = callbacks.borrow_mut();
            callbacks.message = Some(message);
            callbacks.key = Some(key);
            callbacks.before_pump = Some(before_pump);
        });
        let main = GameWindow {
            handle: MAIN_HANDLE,
        };
        Mouse::attach(main);
        Ime::enable(false);
        main
    }

    pub fn set_render_size(&self, width: i32, height: i32) {
        with_state(|state| {
            state.render_width = width;
            state.render_height = height;
        });
    }

    pub fn set_mode(&self, mode: WindowMode, width: i32, height: i32, hidden: bool) {
        let show_command = Self::show_command();
        with_state(|state| {
            state.mode = mode;
            if state.destroyed {
                return;
            }
            state.backend.set_mode(
                mode,
                width,
                height,
                hidden,
                show_command,
                state.application_active,
            );
        });
    }

    pub fn pump() -> bool {
        if QUIT.get() {
            return false;
        }
        if Self::main().is_some() {
            let before_pump = CALLBACKS.with(|callbacks| callbacks.borrow_mut().before_pump.take());
            if let Some(mut before_pump) = before_pump {
                before_pump();
                CALLBACKS.with(|callbacks| {
                    let mut callbacks = callbacks.borrow_mut();
                    if callbacks.before_pump.is_none() {
                        callbacks.before_pump = Some(before_pump);
                    }
                });
            }
        }
        Backend::pump_events();
        loop {
            let Some(message) = QUEUE.with(|queue| queue.borrow_mut().pop_front()) else {
                if let Some(exit_code) = QUIT_POSTED.take() {
                    QUIT.set(true);
                    EXIT_CODE.set(exit_code);
                    return false;
                }
                break;
            };
            MESSAGE_TIME.set(message.time);
            if Self::main().is_some() && filter_message(&message) {
                continue;
            }
            translate_message(&message);
            dispatch_message(&message);
        }
        true
    }
}

fn call_key(input: KeyInput) -> bool {
    let key = CALLBACKS.with(|callbacks| callbacks.borrow_mut().key.take());
    let Some(mut key) = key else {
        return false;
    };
    let result = key(input);
    CALLBACKS.with(|callbacks| {
        let mut callbacks = callbacks.borrow_mut();
        if callbacks.key.is_none() {
            callbacks.key = Some(key);
        }
    });
    result
}

fn call_message(
    message: WindowMessage,
    w_param: usize,
    l_param: isize,
    result: &mut isize,
) -> bool {
    let handler = CALLBACKS.with(|callbacks| callbacks.borrow_mut().message.take());
    let Some(mut handler) = handler else {
        return false;
    };
    let handled = handler(message, w_param, l_param, result);
    CALLBACKS.with(|callbacks| {
        let mut callbacks = callbacks.borrow_mut();
        if callbacks.message.is_none() {
            callbacks.message = Some(handler);
        }
    });
    handled
}

fn raise_key_down(key: VirtualKey) {
    let mut handlers =
        CALLBACKS.with(|callbacks| std::mem::take(&mut callbacks.borrow_mut().key_down));
    for (_, handler) in handlers.iter_mut() {
        handler(key);
    }
    CALLBACKS.with(|callbacks| {
        let mut callbacks = callbacks.borrow_mut();
        let added = std::mem::take(&mut callbacks.key_down);
        let removed = std::mem::take(&mut callbacks.key_down_removed);
        handlers.retain(|(id, _)| !removed.contains(id));
        handlers.extend(added);
        callbacks.key_down = handlers;
    });
}

fn filter_message(message: &Message) -> bool {
    let key = VirtualKey(message.w_param as i32);
    match message.id {
        WindowMessage::KeyDown | WindowMessage::SystemKeyDown => {
            Keyboard::press(key, true);
            raise_key_down(key);
            call_key(KeyInput::pressed(
                key,
                (message.l_param & PREVIOUS_STATE_FLAG) != 0,
            ))
        }
        WindowMessage::KeyUp | WindowMessage::SystemKeyUp => {
            Keyboard::press(key, false);
            call_key(KeyInput::released(key))
        }
        WindowMessage::Character => call_key(KeyInput::typed(message.w_param as u16)),
        _ => false,
    }
}

fn translate_message(message: &Message) {
    if message.id != WindowMessage::KeyDown {
        return;
    }
    let units = match &message.text {
        Some(text) => text.clone(),
        None => {
            let character = Keyboard::character(VirtualKey(message.w_param as i32));
            if character == 0 {
                Vec::new()
            } else {
                vec![character]
            }
        }
    };
    QUEUE.with(|queue| {
        let mut queue = queue.borrow_mut();
        for &unit in units.iter().rev() {
            let mut character =
                Message::new(WindowMessage::Character, unit as usize, message.l_param);
            character.time = message.time;
            queue.push_front(character);
        }
    });
}

fn dispatch_message(message: &Message) {
    window_procedure(
        MAIN_HANDLE,
        message.id,
        message.w_param,
        message.l_param,
        message.raw.as_ref(),
    );
}

pub(crate) fn window_procedure(
    window: isize,
    message: WindowMessage,
    w_param: usize,
    l_param: isize,
    raw: Option<&RawMouse>,
) -> isize {
    match catch_unwind(AssertUnwindSafe(|| {
        window_procedure_core(window, message, w_param, l_param, raw)
    })) {
        Ok(result) => result,
        Err(failure) => {
            let text = failure
                .downcast_ref::<String>()
                .cloned()
                .or_else(|| failure.downcast_ref::<&str>().map(|text| text.to_string()))
                .unwrap_or_default();
            Log::fatal(&format!("The game window's procedure failed: {text}"));
            std::process::abort();
        }
    }
}

fn window_procedure_core(
    window: isize,
    message: WindowMessage,
    w_param: usize,
    l_param: isize,
    raw: Option<&RawMouse>,
) -> isize {
    let main = GameWindow::main();
    if message == WindowMessage::ActivateApp && main.is_some_and(|main| main.handle == window) {
        on_activate_application(w_param != 0);
    }

    let mut handled = 0;
    if main.is_some() && call_message(message, w_param, l_param, &mut handled) {
        return handled;
    }

    match message {
        WindowMessage::ImeCharacter if main.is_some() => {
            call_key(KeyInput::typed(w_param as u16));
            return 0;
        }
        WindowMessage::Input => {
            if let Some(raw) = raw {
                Mouse::on_raw_input(raw);
            }
        }
        WindowMessage::SetFocus => Mouse::on_focus(true),
        WindowMessage::KillFocus => {
            Mouse::on_focus(false);
            Keyboard::release_all();
        }
        WindowMessage::MouseMove => Mouse::on_system_move(),
        WindowMessage::Close => {
            user32::destroy_window(window);
            return 0;
        }
        WindowMessage::Destroy => {
            user32::post_quit_message(0);
            return 0;
        }
        _ => {}
    }
    def_window_procedure(window, message, w_param, l_param)
}

fn def_window_procedure(
    window: isize,
    message: WindowMessage,
    w_param: usize,
    _l_param: isize,
) -> isize {
    if message == WindowMessage::SystemCommand
        && (w_param & 0xFFF0) as u32 == crate::SystemCommand::Close.0
    {
        return window_procedure(window, WindowMessage::Close, 0, 0, None);
    }
    0
}

fn on_activate_application(active: bool) {
    with_state(|state| {
        state.application_active = active;
        if state.mode == WindowMode::Fullscreen && !state.destroyed {
            state.backend.set_topmost(active);
        }
    });
}

impl GameWindow {
    fn client_rectangle(&self) -> Rect {
        let mut client = Rect::default();
        user32::get_client_rect(self.handle, &mut client);
        client
    }
}
