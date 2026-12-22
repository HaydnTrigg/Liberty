use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::messages::ClientMessage;
use crate::server::messages::ClientMessageBase;
use crate::server::messages::LocationMessage;
use crate::server::messages::LocationMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LocationExitMessage {
    pub this: Weak<Self>,
    pub base: LocationMessageBase,
}

impl LocationExitMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: LocationMessageBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for LocationExitMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl ClientMessage for LocationExitMessage {
    fn client_message_base(&self) -> &ClientMessageBase {
        &self.base.base
    }
    fn client_message_rc(&self) -> Rc<dyn ClientMessage> {
        self.rc()
    }
}

impl LocationMessage for LocationExitMessage {
    fn location_message_base(&self) -> &LocationMessageBase {
        &self.base
    }
    fn location_message_rc(&self) -> Rc<dyn LocationMessage> {
        self.rc()
    }
}
