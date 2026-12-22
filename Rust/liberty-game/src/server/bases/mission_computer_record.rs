use crate::common::ClientId;
use crate::common::MissionVendorProperties;
use crate::server::ServerModule;
use crate::server::bases::BroadcastRecord;
use crate::server::bases::BroadcastRecordBase;
use crate::server::bases::IBroadcastRecord;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionComputerRecord {
    pub this: Weak<Self>,
    pub base: BroadcastRecordBase,
    pub properties: Rc<MissionVendorProperties>,
}

impl MissionComputerRecord {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BroadcastRecordBase::new(),
            properties: MissionVendorProperties::new(),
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

impl BroadcastRecord for MissionComputerRecord {
    fn broadcast_record_base(&self) -> &BroadcastRecordBase {
        &self.base
    }
    fn broadcast_record_rc(&self) -> Rc<dyn BroadcastRecord> {
        self.rc()
    }
}

impl IBroadcastRecord for MissionComputerRecord {
    fn get_id(&self) -> u32 {
        self.properties.id.get()
    }
    fn send(&self, recipient: ClientId) {
        ServerModule::current()
            .client()
            .send_update_mission_computer(recipient, &self.properties);
    }
    fn unsend(&self, recipient: ClientId) {
        ServerModule::current()
            .client()
            .send_destroy_mission_computer(
                recipient,
                self.properties.base_2.get(),
                self.properties.id.get(),
            );
    }
    fn delete(&self) {
        self.destruct();
    }
}
