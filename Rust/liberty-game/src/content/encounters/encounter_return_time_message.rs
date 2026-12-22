use crate::common::StateMachineMessage;
use crate::common::StateMachineMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterReturnTimeMessage {
    pub this: Weak<Self>,
    pub base: StateMachineMessageBase,
}

impl EncounterReturnTimeMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateMachineMessageBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StateMachineMessage for EncounterReturnTimeMessage {
    fn state_machine_message_base(&self) -> &StateMachineMessageBase {
        &self.base
    }
    fn state_machine_message_rc(&self) -> Rc<dyn StateMachineMessage> {
        self.rc()
    }
    fn memberwise_clone(&self) -> Rc<dyn StateMachineMessage> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: self.base.clone(),
        })
    }
}
