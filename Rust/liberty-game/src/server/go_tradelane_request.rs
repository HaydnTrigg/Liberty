use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GoTradelaneRequest {
    pub this: Weak<Self>,
    pub ship: Cell<ObjectId>,
    pub first_ring: Cell<ObjectId>,
    pub second_ring: Cell<ObjectId>,
    pub instant: Cell<bool>,
}

impl GoTradelaneRequest {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship: Cell::new(Default::default()),
            first_ring: Cell::new(Default::default()),
            second_ring: Cell::new(Default::default()),
            instant: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
