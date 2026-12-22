use crate::common::ObjectId;
use crate::common::StateMachineMessage;
use crate::common::StateMachineMessageBase;
use std::rc::Rc;

#[derive(Clone, Default)]
pub struct LootStateMessageBase {
    pub base: StateMachineMessageBase,
    pub object: ObjectId,
    pub ship: ObjectId,
}

impl LootStateMessageBase {
    pub fn new() -> Self {
        Self {
            base: StateMachineMessageBase::new(),
            object: Default::default(),
            ship: Default::default(),
        }
    }
}

pub trait LootStateMessage: StateMachineMessage {
    fn loot_state_message_base(&self) -> &LootStateMessageBase;
    fn loot_state_message_rc(&self) -> Rc<dyn LootStateMessage>;
}
