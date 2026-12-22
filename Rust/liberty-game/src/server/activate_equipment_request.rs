use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ActivateEquipmentRequest {
    pub this: Weak<Self>,
    pub ship: Cell<ObjectId>,
    pub id: Cell<u16>,
    pub activate: Cell<bool>,
}

impl ActivateEquipmentRequest {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship: Cell::new(Default::default()),
            id: Cell::new(Default::default()),
            activate: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
