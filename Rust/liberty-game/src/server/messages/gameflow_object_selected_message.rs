use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::messages::ClientMessage;
use crate::server::messages::ClientMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GameflowObjectSelectedMessage {
    pub this: Weak<Self>,
    pub base: ClientMessageBase,
    pub object: Cell<u32>,
}

impl GameflowObjectSelectedMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientMessageBase::new(),
            object: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for GameflowObjectSelectedMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl ClientMessage for GameflowObjectSelectedMessage {
    fn client_message_base(&self) -> &ClientMessageBase {
        &self.base
    }
    fn client_message_rc(&self) -> Rc<dyn ClientMessage> {
        self.rc()
    }
}
