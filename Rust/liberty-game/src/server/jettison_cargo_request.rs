use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct JettisonCargoRequest {
    pub this: Weak<Self>,
    pub ship: Cell<ObjectId>,
    pub slot: Cell<u16>,
    pub count: Cell<u32>,
}

impl JettisonCargoRequest {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship: Cell::new(Default::default()),
            slot: Cell::new(Default::default()),
            count: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
