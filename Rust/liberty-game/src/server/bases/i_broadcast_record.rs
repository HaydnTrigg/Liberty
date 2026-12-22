use crate::common::ClientId;
use std::any::Any;

pub trait IBroadcastRecord: Any {
    fn get_id(&self) -> u32;
    fn send(&self, recipient: ClientId);
    fn unsend(&self, recipient: ClientId);
    fn delete(&self) {}
}
