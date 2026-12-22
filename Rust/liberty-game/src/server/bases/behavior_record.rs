use crate::common::ClientId;
use crate::common::ScriptBehavior;
use crate::server::ServerModule;
use crate::server::bases::BroadcastRecord;
use crate::server::bases::BroadcastRecordBase;
use crate::server::bases::IBroadcastRecord;
use std::rc::Rc;
use std::rc::Weak;

pub struct BehaviorRecord {
    pub this: Weak<Self>,
    pub base: BroadcastRecordBase,
    pub behavior: Rc<ScriptBehavior>,
}

impl BehaviorRecord {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BroadcastRecordBase::new(),
            behavior: ScriptBehavior::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.behavior.delete();
    }
}

impl BroadcastRecord for BehaviorRecord {
    fn broadcast_record_base(&self) -> &BroadcastRecordBase {
        &self.base
    }
    fn broadcast_record_rc(&self) -> Rc<dyn BroadcastRecord> {
        self.rc()
    }
}

impl IBroadcastRecord for BehaviorRecord {
    fn get_id(&self) -> u32 {
        self.behavior.id.get()
    }
    fn send(&self, recipient: ClientId) {
        ServerModule::current()
            .client()
            .send_script_behavior(recipient, &self.behavior);
    }
    fn unsend(&self, recipient: ClientId) {
        ServerModule::current()
            .client()
            .send_destroy_script_behavior(
                recipient,
                self.behavior.room.get(),
                self.behavior.id.get(),
            );
    }
    fn delete(&self) {
        self.destruct();
    }
}
