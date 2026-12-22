use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct FormationInfo {
    pub this: Weak<Self>,
    pub ring: Cell<ObjectId>,
    pub next_ring: Cell<ObjectId>,
    pub in_lane: Cell<bool>,
    pub instant: Cell<bool>,
}

impl FormationInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ring: Cell::new(Default::default()),
            next_ring: Cell::new(Default::default()),
            in_lane: Cell::new(Default::default()),
            instant: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
