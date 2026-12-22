use crate::common::CharacterProperties;
use crate::common::ClientId;
use crate::server::ServerModule;
use crate::server::bases::BroadcastRecord;
use crate::server::bases::BroadcastRecordBase;
use crate::server::bases::IBroadcastRecord;
use std::rc::Rc;
use std::rc::Weak;

pub struct CharacterRecord {
    pub this: Weak<Self>,
    pub base: BroadcastRecordBase,
    pub properties: Rc<CharacterProperties>,
}

impl CharacterRecord {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BroadcastRecordBase::new(),
            properties: CharacterProperties::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl BroadcastRecord for CharacterRecord {
    fn broadcast_record_base(&self) -> &BroadcastRecordBase {
        &self.base
    }
    fn broadcast_record_rc(&self) -> Rc<dyn BroadcastRecord> {
        self.rc()
    }
}

impl IBroadcastRecord for CharacterRecord {
    fn get_id(&self) -> u32 {
        self.properties.id.get()
    }
    fn send(&self, recipient: ClientId) {
        ServerModule::current()
            .client()
            .send_update_character(recipient, &self.properties);
    }
    fn unsend(&self, recipient: ClientId) {
        ServerModule::current().client().send_destroy_character(
            recipient,
            self.properties.room.get(),
            self.properties.id.get(),
        );
    }
}
