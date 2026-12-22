use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Default)]
pub struct ShipObjectMessageBase {
    pub base: ControllerMessageBase,
    pub ship: Cell<ObjectId>,
    pub object: Cell<ObjectId>,
    pub system: Cell<SystemId>,
}

impl ShipObjectMessageBase {
    pub fn new() -> Self {
        Self {
            base: ControllerMessageBase::new(),
            ship: Cell::new(Default::default()),
            object: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
        }
    }
}

pub trait ShipObjectMessage: ControllerMessage {
    fn ship_object_message_base(&self) -> &ShipObjectMessageBase;
    fn ship_object_message_rc(&self) -> Rc<dyn ShipObjectMessage>;
}
