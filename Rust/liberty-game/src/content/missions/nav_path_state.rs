use crate::server::ObjectiveKind;
use crate::server::ObjectiveState;
use std::cell::Cell;

thread_local! {
    static NAV_PATH_STATE_CURRENT: Cell<ObjectiveState> = Cell::new(ObjectiveState { kind: ObjectiveKind::Step, ..Default::default() });
    static NAV_PATH_STATE_NEXT: Cell<ObjectiveState> = Cell::new(ObjectiveState { kind: ObjectiveKind::Hidden, ..Default::default() });
    static NAV_PATH_STATE_NEW_PATH: Cell<ObjectiveState> = Cell::new(ObjectiveState { kind: ObjectiveKind::Step, queued: true, logged: true, ..Default::default() });
    static NAV_PATH_STATE_ARRIVED: Cell<ObjectiveState> = Cell::new(ObjectiveState { kind: ObjectiveKind::Step, queued: true, ..Default::default() });
    static NAV_PATH_STATE_FIRST: Cell<ObjectiveState> = Cell::new(ObjectiveState { kind: ObjectiveKind::Listed, ..Default::default() });
}

pub struct NavPathState;

impl NavPathState {
    pub fn current() -> ObjectiveState {
        NAV_PATH_STATE_CURRENT.with(Cell::get)
    }
    pub fn set_current(value: ObjectiveState) {
        NAV_PATH_STATE_CURRENT.with(|cell| cell.set(value));
    }
    pub fn next() -> ObjectiveState {
        NAV_PATH_STATE_NEXT.with(Cell::get)
    }
    pub fn set_next(value: ObjectiveState) {
        NAV_PATH_STATE_NEXT.with(|cell| cell.set(value));
    }
    pub fn new_path() -> ObjectiveState {
        NAV_PATH_STATE_NEW_PATH.with(Cell::get)
    }
    pub fn set_new_path(value: ObjectiveState) {
        NAV_PATH_STATE_NEW_PATH.with(|cell| cell.set(value));
    }
    pub fn arrived() -> ObjectiveState {
        NAV_PATH_STATE_ARRIVED.with(Cell::get)
    }
    pub fn set_arrived(value: ObjectiveState) {
        NAV_PATH_STATE_ARRIVED.with(|cell| cell.set(value));
    }
    pub fn first() -> ObjectiveState {
        NAV_PATH_STATE_FIRST.with(Cell::get)
    }
    pub fn set_first(value: ObjectiveState) {
        NAV_PATH_STATE_FIRST.with(|cell| cell.set(value));
    }
}
