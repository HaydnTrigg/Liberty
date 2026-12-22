use crate::common::HotspotBehavior;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RoomButtonInfo {
    pub this: Weak<Self>,
    pub name: RefCell<Option<String>>,
    pub room_switch: RefCell<Option<String>>,
    pub virtual_room: RefCell<Option<String>>,
    pub set_virtual_room: RefCell<Option<String>>,
    pub behavior: Cell<HotspotBehavior>,
    pub state_read: Cell<u32>,
    pub state_transitions: RefCell<Vec<Option<String>>>,
}

impl RoomButtonInfo {
    pub fn new() -> Rc<Self> {
        let info = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            state_transitions: RefCell::new(vec![None; 4]),
            ..Default::default()
        });
        info.clear();
        info
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.destroy();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn clear(&self) {
        *self.name.borrow_mut() = None;
        self.behavior.set(HotspotBehavior::None);
        *self.room_switch.borrow_mut() = None;
        *self.virtual_room.borrow_mut() = None;
        *self.set_virtual_room.borrow_mut() = None;
        self.state_read.set(0);
        for transition in self.state_transitions.borrow_mut().iter_mut() {
            *transition = None;
        }
    }
    pub fn destroy(&self) {
        *self.name.borrow_mut() = None;
        *self.room_switch.borrow_mut() = None;
        *self.virtual_room.borrow_mut() = None;
        *self.set_virtual_room.borrow_mut() = None;
        for transition in self.state_transitions.borrow_mut().iter_mut() {
            *transition = None;
        }
        self.clear();
    }
}
