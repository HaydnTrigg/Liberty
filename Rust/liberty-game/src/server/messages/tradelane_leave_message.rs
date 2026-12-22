use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::messages::TradelaneMessage;
use crate::server::messages::TradelaneMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TradelaneLeaveMessage {
    pub this: Weak<Self>,
    pub base: TradelaneMessageBase,
}

impl TradelaneLeaveMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TradelaneMessageBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for TradelaneLeaveMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl TradelaneMessage for TradelaneLeaveMessage {
    fn tradelane_message_base(&self) -> &TradelaneMessageBase {
        &self.base
    }
    fn tradelane_message_rc(&self) -> Rc<dyn TradelaneMessage> {
        self.rc()
    }
}
