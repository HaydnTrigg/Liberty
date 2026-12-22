use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Default)]
pub struct TradelaneMessageBase {
    pub base: ControllerMessageBase,
    pub ship: Cell<ObjectId>,
    pub first_ring: Cell<ObjectId>,
    pub second_ring: Cell<ObjectId>,
    pub system: Cell<SystemId>,
}

impl TradelaneMessageBase {
    pub fn new() -> Self {
        Self {
            base: ControllerMessageBase::new(),
            ship: Cell::new(Default::default()),
            first_ring: Cell::new(Default::default()),
            second_ring: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
        }
    }
}

pub trait TradelaneMessage: ControllerMessage {
    fn tradelane_message_base(&self) -> &TradelaneMessageBase;
    fn tradelane_message_rc(&self) -> Rc<dyn TradelaneMessage>;
}
