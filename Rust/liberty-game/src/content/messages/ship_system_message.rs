use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Default)]
pub struct ShipSystemMessageBase {
    pub base: ControllerMessageBase,
    pub ship: Cell<ObjectId>,
    pub system: Cell<SystemId>,
}

impl ShipSystemMessageBase {
    pub fn new() -> Self {
        Self {
            base: ControllerMessageBase::new(),
            ship: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
        }
    }
}

pub trait ShipSystemMessage: ControllerMessage {
    fn ship_system_message_base(&self) -> &ShipSystemMessageBase;
    fn ship_system_message_rc(&self) -> Rc<dyn ShipSystemMessage>;
}
