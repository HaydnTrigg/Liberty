use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::messages::ClientMessage;
use crate::server::messages::ClientMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GroupMemberRemovedMessage {
    pub this: Weak<Self>,
    pub base: ClientMessageBase,
}

impl GroupMemberRemovedMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientMessageBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for GroupMemberRemovedMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl ClientMessage for GroupMemberRemovedMessage {
    fn client_message_base(&self) -> &ClientMessageBase {
        &self.base
    }
    fn client_message_rc(&self) -> Rc<dyn ClientMessage> {
        self.rc()
    }
}
