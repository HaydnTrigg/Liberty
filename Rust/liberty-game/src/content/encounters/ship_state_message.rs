use crate::common::ObjectId;
use crate::common::StateMachineMessage;
use crate::common::StateMachineMessageBase;
use std::rc::Rc;

#[derive(Clone, Default)]
pub struct ShipStateMessageBase {
    pub base: StateMachineMessageBase,
    pub object: ObjectId,
}

impl ShipStateMessageBase {
    pub fn new() -> Self {
        Self {
            base: StateMachineMessageBase::new(),
            object: Default::default(),
        }
    }
}

pub trait ShipStateMessage: StateMachineMessage {
    fn ship_state_message_base(&self) -> &ShipStateMessageBase;
    fn ship_state_message_rc(&self) -> Rc<dyn ShipStateMessage>;
}
