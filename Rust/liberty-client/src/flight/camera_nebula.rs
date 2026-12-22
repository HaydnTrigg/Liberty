use crate::flight::NebulaView;
use crate::flight::NebulaeNebula;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static CAMERA_NEBULA_CURRENT: RefCell<Option<Rc<NebulaeNebula>>> = RefCell::new(Default::default());
    static CAMERA_NEBULA_FADE_DISTANCE_SQUARED: Cell<f32> = Cell::new(Default::default());
    static CAMERA_NEBULA_STATE: Cell<NebulaView> = Cell::new(Default::default());
}

pub struct CameraNebula;

impl CameraNebula {
    pub fn with_current<R>(f: impl FnOnce(&RefCell<Option<Rc<NebulaeNebula>>>) -> R) -> R {
        CAMERA_NEBULA_CURRENT.with(f)
    }
    pub fn fade_distance_squared() -> f32 {
        CAMERA_NEBULA_FADE_DISTANCE_SQUARED.with(Cell::get)
    }
    pub fn set_fade_distance_squared(value: f32) {
        CAMERA_NEBULA_FADE_DISTANCE_SQUARED.with(|cell| cell.set(value));
    }
    pub fn state() -> NebulaView {
        CAMERA_NEBULA_STATE.with(Cell::get)
    }
    pub fn set_state(value: NebulaView) {
        CAMERA_NEBULA_STATE.with(|cell| cell.set(value));
    }
    pub fn required_current() -> Rc<NebulaeNebula> {
        Self::with_current(|current| current.borrow().clone()).expect("The camera is in no nebula.")
    }
}
