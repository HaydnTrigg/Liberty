use crate::common::StateMachineEventType;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StateMachineEventBase {
    pub this: Weak<Self>,
    pub event_type: StateMachineEventType,
}

impl StateMachineEventBase {
    pub fn new(r#type: StateMachineEventType) -> Self {
        Self {
            this: Weak::new(),
            event_type: r#type,
        }
    }
    pub fn new_rc(r#type: StateMachineEventType) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(r#type);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait StateMachineEvent: Any {
    fn state_machine_event_base(&self) -> &StateMachineEventBase;
    fn state_machine_event_rc(&self) -> Rc<dyn StateMachineEvent>;
    fn get_event_type(&self) -> StateMachineEventType {
        state_machine_event_get_event_type(self)
    }
    fn is_machine_event(&self) -> bool {
        self.get_event_type() < StateMachineEventType::User
    }
}

pub fn state_machine_event_get_event_type<This: StateMachineEvent + ?Sized>(
    this: &This,
) -> StateMachineEventType {
    this.state_machine_event_base().event_type
}

impl StateMachineEvent for StateMachineEventBase {
    fn state_machine_event_base(&self) -> &StateMachineEventBase {
        self
    }
    fn state_machine_event_rc(&self) -> Rc<dyn StateMachineEvent> {
        self.rc()
    }
}
