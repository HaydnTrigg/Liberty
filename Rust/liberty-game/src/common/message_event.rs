use crate::common::StateMachineEvent;
use crate::common::StateMachineEventBase;
use crate::common::StateMachineEventType;
use crate::common::StateMachineMessage;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MessageEvent {
    pub this: Weak<Self>,
    pub base: StateMachineEventBase,
    pub message: Option<Rc<dyn StateMachineMessage>>,
}

impl MessageEvent {
    pub fn new(message: Option<Rc<dyn StateMachineMessage>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateMachineEventBase::new(StateMachineEventType::Message),
            message,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StateMachineEvent for MessageEvent {
    fn state_machine_event_base(&self) -> &StateMachineEventBase {
        &self.base
    }
    fn state_machine_event_rc(&self) -> Rc<dyn StateMachineEvent> {
        self.rc()
    }
}
