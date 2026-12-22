use crate::common::IdString;
use crate::common::ObjectId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionWingGroup {
    pub this: Weak<Self>,
    pub label: Cell<IdString>,
    pub leader: Cell<i32>,
    pub member_label: Cell<IdString>,
    pub ships: RefCell<Vec<ObjectId>>,
}

impl MissionWingGroup {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            label: Cell::new(Default::default()),
            leader: Cell::new(Default::default()),
            member_label: Cell::new(Default::default()),
            ships: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
