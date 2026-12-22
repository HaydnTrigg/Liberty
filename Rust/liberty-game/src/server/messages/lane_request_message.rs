use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LaneRequestMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub ship: Cell<ObjectId>,
    pub target: Cell<ObjectId>,
    pub next_ring: Cell<ObjectId>,
    pub system: Cell<SystemId>,
}

impl LaneRequestMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            ship: Cell::new(Default::default()),
            target: Cell::new(Default::default()),
            next_ring: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for LaneRequestMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
