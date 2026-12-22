use crate::common::BaseId;
use crate::server::messages::ClientMessage;
use crate::server::messages::ClientMessageBase;
use std::rc::Rc;

#[derive(Default)]
pub struct PlayerBaseMessageBase {
    pub base: ClientMessageBase,
    pub base_2: BaseId,
}

impl PlayerBaseMessageBase {
    pub fn new() -> Self {
        Self {
            base: ClientMessageBase::new(),
            base_2: Default::default(),
        }
    }
}

pub trait PlayerBaseMessage: ClientMessage {
    fn player_base_message_base(&self) -> &PlayerBaseMessageBase;
    fn player_base_message_rc(&self) -> Rc<dyn PlayerBaseMessage>;
}
