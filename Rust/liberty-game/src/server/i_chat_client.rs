use crate::server::ChatId;
use std::any::Any;

pub trait IChatClient: Any {
    fn dispatch_chat(&self, recipient: ChatId, from: ChatId, size: u32, rdl: Option<&mut [u8]>);
}
