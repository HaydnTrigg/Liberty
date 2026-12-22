use crate::common::ReputationGroupId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TimerExpiredMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub id: Cell<u32>,
    pub group: Cell<ReputationGroupId>,
}

impl TimerExpiredMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            id: Cell::new(Default::default()),
            group: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<TimerExpiredMessage>) {
        self.id.set(other.id.get());
        self.group.set(other.group.get());
    }
}

impl ControllerMessage for TimerExpiredMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
