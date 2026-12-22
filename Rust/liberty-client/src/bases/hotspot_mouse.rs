use crate::bases::Hotspot;
use crate::bases::HotspotBase;
use crate::bases::HotspotMouseEvent;
use crate::common::Mouse;
use crate::interface::EventIHandler;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use liberty_platform::WindowMessage;
use liberty_platform::interop::Point;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static HOTSPOT_MOUSE_SUSPENDED: Cell<bool> = Cell::new(Default::default());
    static HOTSPOT_MOUSE_CURRENT: RefCell<Option<Rc<dyn Hotspot>>> = RefCell::new(Default::default());
    static HOTSPOT_MOUSE_TRACKING: Cell<bool> = Cell::new(Default::default());
    static HOTSPOT_MOUSE_LAST_POINT: Cell<Point> = Cell::new(Default::default());
}

pub struct HotspotMouse;

impl HotspotMouse {
    pub fn suspended() -> bool {
        HOTSPOT_MOUSE_SUSPENDED.with(Cell::get)
    }
    pub fn set_suspended(value: bool) {
        HOTSPOT_MOUSE_SUSPENDED.with(|cell| cell.set(value));
    }
    pub fn with_current<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn Hotspot>>>) -> R) -> R {
        HOTSPOT_MOUSE_CURRENT.with(f)
    }
    pub fn tracking() -> bool {
        HOTSPOT_MOUSE_TRACKING.with(Cell::get)
    }
    pub fn set_tracking(value: bool) {
        HOTSPOT_MOUSE_TRACKING.with(|cell| cell.set(value));
    }
    pub fn last_point() -> Point {
        HOTSPOT_MOUSE_LAST_POINT.with(Cell::get)
    }
    pub fn set_last_point(value: Point) {
        HOTSPOT_MOUSE_LAST_POINT.with(|cell| cell.set(value));
    }
    fn current() -> Option<Rc<dyn Hotspot>> {
        Self::with_current(|current| current.borrow().clone())
    }
    fn set_current(value: Option<Rc<dyn Hotspot>>) {
        let previous = Self::with_current(|current| current.replace(value));
        drop(previous);
    }
    fn is_same(first: Option<&Rc<dyn Hotspot>>, second: Option<&Rc<dyn Hotspot>>) -> bool {
        match (first, second) {
            (Some(first), Some(second)) => Rc::ptr_eq(first, second),
            (None, None) => true,
            _ => false,
        }
    }
    pub fn initialize() {
        Self::set_tracking(false);
        Self::set_current(None);
        Self::set_suspended(false);
    }
    pub fn mouse_button(message: WindowMessage, point: Point) -> bool {
        if Self::suspended() {
            return false;
        }
        Self::track(point);
        let Some(current) = Self::current() else {
            return false;
        };
        if message == WindowMessage::LeftButtonDown {
            current.notify(HotspotMouseEvent::Click);
        }
        true
    }
    pub fn mouse_leave() {
        Self::set_tracking(false);
        if let Some(current) = Self::current() {
            current.notify(HotspotMouseEvent::Leave);
        }
        Self::set_current(None);
    }
    pub fn mouse_move(point: Point) -> bool {
        if Self::suspended() {
            return false;
        }
        Self::track(point);
        Self::current().is_some()
    }
    pub fn release_hotspot(hotspot: Option<&Rc<dyn Hotspot>>) {
        if Self::is_same(hotspot, Self::current().as_ref()) {
            Self::set_current(None);
        }
    }
    pub fn reset_hotspot() {
        Self::set_current(None);
    }
    pub fn update() {
        if Self::tracking() {
            Self::mouse_move(Self::last_point());
        }
    }
    pub fn suspend() {
        Self::set_suspended(true);
    }
    pub fn resume() {
        Self::set_suspended(false);
    }
    pub fn track(point: Point) {
        Self::set_tracking(true);
        Self::set_last_point(point);
        let mut found = None;
        HotspotBase::find(point, &mut found);
        if Self::is_same(found.as_ref(), Self::current().as_ref()) {
            return;
        }
        if let Some(current) = Self::current() {
            current.notify(HotspotMouseEvent::Leave);
        }
        Self::set_current(found);
        if let Some(current) = Self::current() {
            current.notify(HotspotMouseEvent::Enter);
        }
    }
}

#[derive(Default)]
pub struct HotspotMouseLocalHandler {
    pub this: Weak<Self>,
}

impl HotspotMouseLocalHandler {
    pub fn new() -> Rc<Self> {
        let handler = Rc::new_cyclic(|this| Self { this: this.clone() });
        handler.add(UserCommand::Move);
        handler.add(UserCommand::Button0);
        handler
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl EventIHandler for HotspotMouseLocalHandler {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        let point = Mouse::position();
        match event {
            UserCommand::Move => {
                let result = HotspotMouse::mouse_move(point);
                if !result {
                    HotspotMouse::mouse_leave();
                }
                return result;
            }
            UserCommand::Button0 if KeyMap::state().key_map_state_base().down.get() => {
                return HotspotMouse::mouse_button(WindowMessage::LeftButtonDown, point);
            }
            _ => {}
        }
        false
    }
}
