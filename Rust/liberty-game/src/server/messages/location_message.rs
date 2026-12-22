use crate::common::RoomId;
use crate::server::messages::ClientMessage;
use crate::server::messages::ClientMessageBase;
use std::rc::Rc;

#[derive(Default)]
pub struct LocationMessageBase {
    pub base: ClientMessageBase,
    pub location: RoomId,
}

impl LocationMessageBase {
    pub fn new() -> Self {
        Self {
            base: ClientMessageBase::new(),
            location: Default::default(),
        }
    }
}

pub trait LocationMessage: ClientMessage {
    fn location_message_base(&self) -> &LocationMessageBase;
    fn location_message_rc(&self) -> Rc<dyn LocationMessage>;
}
