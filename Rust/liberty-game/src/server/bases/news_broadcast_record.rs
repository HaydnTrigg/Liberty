use crate::common::ClientId;
use crate::common::NewsBroadcastProperties;
use crate::server::ServerModule;
use crate::server::bases::BroadcastRecord;
use crate::server::bases::BroadcastRecordBase;
use crate::server::bases::IBroadcastRecord;
use std::rc::Rc;
use std::rc::Weak;

pub struct NewsBroadcastRecord {
    pub this: Weak<Self>,
    pub base: BroadcastRecordBase,
    pub properties: Rc<NewsBroadcastProperties>,
}

impl NewsBroadcastRecord {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BroadcastRecordBase::new(),
            properties: NewsBroadcastProperties::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.properties.delete();
    }
}

impl BroadcastRecord for NewsBroadcastRecord {
    fn broadcast_record_base(&self) -> &BroadcastRecordBase {
        &self.base
    }
    fn broadcast_record_rc(&self) -> Rc<dyn BroadcastRecord> {
        self.rc()
    }
}

impl IBroadcastRecord for NewsBroadcastRecord {
    fn get_id(&self) -> u32 {
        self.properties.id.get()
    }
    fn send(&self, recipient: ClientId) {
        ServerModule::current()
            .client()
            .send_update_news_broadcast(recipient, &self.properties);
    }
    fn unsend(&self, recipient: ClientId) {
        ServerModule::current()
            .client()
            .send_destroy_news_broadcast(
                recipient,
                self.properties.base_2.get(),
                self.properties.id.get(),
            );
    }
    fn delete(&self) {
        self.destruct();
    }
}
