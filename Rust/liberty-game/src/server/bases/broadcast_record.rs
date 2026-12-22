use crate::common::ClientId;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Default)]
pub struct BroadcastRecordBase {
    pub client: Cell<ClientId>,
    pub changed: Cell<bool>,
}

impl BroadcastRecordBase {
    pub fn new() -> Self {
        Self {
            client: Cell::new(Default::default()),
            changed: Cell::new(false),
        }
    }
}

pub trait BroadcastRecord: Any {
    fn broadcast_record_base(&self) -> &BroadcastRecordBase;
    fn broadcast_record_rc(&self) -> Rc<dyn BroadcastRecord>;
    fn is_for(&self, recipient: ClientId) -> bool {
        let client = self.broadcast_record_base().client.get();
        recipient == ClientId::none() || client == ClientId::all() || client == recipient
    }
}
