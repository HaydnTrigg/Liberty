use crate::common::StateMachineEvent;
use crate::common::StateMachineEventBase;
use crate::common::StateMachineEventType;
use crate::server::ControllerMessage;
use std::rc::Rc;
use std::rc::Weak;

pub struct ControllerEvent {
    pub this: Weak<Self>,
    pub base: StateMachineEventBase,
    pub message: Rc<dyn ControllerMessage>,
}

impl ControllerEvent {
    pub fn new(message: Rc<dyn ControllerMessage>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateMachineEventBase::new(StateMachineEventType::User),
            message,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StateMachineEvent for ControllerEvent {
    fn state_machine_event_base(&self) -> &StateMachineEventBase {
        &self.base
    }
    fn state_machine_event_rc(&self) -> Rc<dyn StateMachineEvent> {
        self.rc()
    }
}
