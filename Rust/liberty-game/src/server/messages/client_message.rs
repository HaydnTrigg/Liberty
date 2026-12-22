use crate::common::ClientId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Default)]
pub struct ClientMessageBase {
    pub base: ControllerMessageBase,
    pub client: Cell<ClientId>,
}

impl ClientMessageBase {
    pub fn new() -> Self {
        Self {
            base: ControllerMessageBase::new(),
            client: Cell::new(Default::default()),
        }
    }
}

pub trait ClientMessage: ControllerMessage {
    fn client_message_base(&self) -> &ClientMessageBase;
    fn client_message_rc(&self) -> Rc<dyn ClientMessage>;
}
