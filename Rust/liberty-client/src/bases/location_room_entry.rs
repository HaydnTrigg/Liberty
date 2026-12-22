use crate::bases::LocationRoomState;
use crate::bases::RoomObject;
use liberty_game::common::RoomData;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LocationRoomEntry {
    pub this: Weak<Self>,
    pub room_data: Rc<RoomData>,
    pub state: RefCell<Option<Rc<LocationRoomState>>>,
    pub control: RefCell<Option<Rc<RoomObject>>>,
    pub reference_count: Cell<i32>,
}

impl LocationRoomEntry {
    pub fn new(room_data: Rc<RoomData>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            room_data,
            state: RefCell::new(None),
            control: RefCell::new(None),
            reference_count: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
