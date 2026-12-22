use crate::bases::LocationBaseState;
use crate::bases::LocationRoomEntry;
use liberty_game::common::BaseData;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LocationBaseEntry {
    pub this: Weak<Self>,
    pub base_data: Rc<BaseData>,
    pub state: RefCell<Option<Rc<LocationBaseState>>>,
    pub reference_count: Cell<i32>,
    pub rooms: RefCell<Vec<Rc<LocationRoomEntry>>>,
}

impl LocationBaseEntry {
    pub fn new(base_data: Rc<BaseData>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base_data,
            state: RefCell::new(None),
            reference_count: Cell::new(0),
            rooms: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
