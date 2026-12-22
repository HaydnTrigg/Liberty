use crate::common::ObjectId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Default)]
pub struct ShipEventMessageBase {
    pub base: ControllerMessageBase,
    pub ship: Cell<ObjectId>,
}

impl ShipEventMessageBase {
    pub fn new() -> Self {
        Self {
            base: ControllerMessageBase::new(),
            ship: Cell::new(Default::default()),
        }
    }
}

pub trait ShipEventMessage: ControllerMessage {
    fn ship_event_message_base(&self) -> &ShipEventMessageBase;
    fn ship_event_message_rc(&self) -> Rc<dyn ShipEventMessage>;
}
