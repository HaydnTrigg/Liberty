use crate::common::SystemId;
use crate::server::ChatId;
use std::any::Any;

pub trait IChatServer: Any {
    fn submit_chat(
        &self,
        from: ChatId,
        size: u32,
        rdl: Option<Vec<u8>>,
        recipient: ChatId,
        system: Option<SystemId>,
    );
}
