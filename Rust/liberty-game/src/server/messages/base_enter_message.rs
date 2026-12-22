use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::messages::ClientMessage;
use crate::server::messages::ClientMessageBase;
use crate::server::messages::PlayerBaseMessage;
use crate::server::messages::PlayerBaseMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BaseEnterMessage {
    pub this: Weak<Self>,
    pub base: PlayerBaseMessageBase,
}

impl BaseEnterMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PlayerBaseMessageBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for BaseEnterMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl ClientMessage for BaseEnterMessage {
    fn client_message_base(&self) -> &ClientMessageBase {
        &self.base.base
    }
    fn client_message_rc(&self) -> Rc<dyn ClientMessage> {
        self.rc()
    }
}

impl PlayerBaseMessage for BaseEnterMessage {
    fn player_base_message_base(&self) -> &PlayerBaseMessageBase {
        &self.base
    }
    fn player_base_message_rc(&self) -> Rc<dyn PlayerBaseMessage> {
        self.rc()
    }
}
