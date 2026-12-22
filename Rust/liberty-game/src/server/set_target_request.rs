use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetTargetRequest {
    pub this: Weak<Self>,
    pub ship: Cell<ObjectId>,
    pub slot: Cell<u16>,
    pub target: Cell<ObjectId>,
    pub sub_object_id: Cell<u16>,
}

impl SetTargetRequest {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship: Cell::new(Default::default()),
            slot: Cell::new(Default::default()),
            target: Cell::new(Default::default()),
            sub_object_id: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
