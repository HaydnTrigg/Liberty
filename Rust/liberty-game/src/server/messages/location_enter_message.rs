use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::messages::ClientMessage;
use crate::server::messages::ClientMessageBase;
use crate::server::messages::LocationMessage;
use crate::server::messages::LocationMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LocationEnterMessage {
    pub this: Weak<Self>,
    pub base: LocationMessageBase,
}

impl LocationEnterMessage {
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

impl ControllerMessage for LocationEnterMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl ClientMessage for LocationEnterMessage {
    fn client_message_base(&self) -> &ClientMessageBase {
        &self.base.base
    }
    fn client_message_rc(&self) -> Rc<dyn ClientMessage> {
        self.rc()
    }
}

impl LocationMessage for LocationEnterMessage {
    fn location_message_base(&self) -> &LocationMessageBase {
        &self.base
    }
    fn location_message_rc(&self) -> Rc<dyn LocationMessage> {
        self.rc()
    }
}
