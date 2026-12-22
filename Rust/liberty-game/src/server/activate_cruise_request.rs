use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ActivateCruiseRequest {
    pub this: Weak<Self>,
    pub ship: Cell<ObjectId>,
    pub activate: Cell<bool>,
    pub disrupted: Cell<bool>,
}

impl ActivateCruiseRequest {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship: Cell::new(Default::default()),
            activate: Cell::new(Default::default()),
            disrupted: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
