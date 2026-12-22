use crate::common::StateMachineMessage;
use crate::common::StateMachineMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterSpawnGroupMessage {
    pub this: Weak<Self>,
    pub base: StateMachineMessageBase,
    pub group: i32,
}

impl EncounterSpawnGroupMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateMachineMessageBase::new(),
            group: Default::default(),
        })
    }
    pub fn new_group(group: i32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateMachineMessageBase::new(),
            group,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StateMachineMessage for EncounterSpawnGroupMessage {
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
            group: self.group,
        })
    }
}
