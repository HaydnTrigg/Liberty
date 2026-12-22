use crate::common::ObjectId;
use crate::common::ObjectType;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DockMessage {
    pub this: Weak<Self>,
    pub target_type: Cell<ObjectType>,
    pub ship: Cell<ObjectId>,
    pub docking: Cell<bool>,
}

impl DockMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            target_type: Cell::new(Default::default()),
            ship: Cell::new(Default::default()),
            docking: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
