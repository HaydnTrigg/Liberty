use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Default)]
pub struct ShipRequestMessageBase {
    pub base: ControllerMessageBase,
    pub ship: Cell<ObjectId>,
    pub target: Cell<ObjectId>,
    pub system: Cell<SystemId>,
}

impl ShipRequestMessageBase {
    pub fn new() -> Self {
        Self {
            base: ControllerMessageBase::new(),
            ship: Cell::new(Default::default()),
            target: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
        }
    }
}

pub trait ShipRequestMessage: ControllerMessage {
    fn ship_request_message_base(&self) -> &ShipRequestMessageBase;
    fn ship_request_message_rc(&self) -> Rc<dyn ShipRequestMessage>;
}
