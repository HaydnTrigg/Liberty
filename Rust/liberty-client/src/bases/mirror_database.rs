use crate::LoginManager;
use crate::WaitResult;
use liberty_game::common::AmbientScriptProperties;
use liberty_game::common::CharacterProperties;
use liberty_game::common::MissionVendorProperties;
use liberty_game::common::NewsBroadcastProperties;
use liberty_game::common::ScriptBehavior;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MirrorDatabase<TRecord: ?Sized> {
    pub this: Weak<Self>,
    pub records: RefCell<Vec<Rc<TRecord>>>,
    pub synchronized: Cell<bool>,
}

impl<TRecord: MirrorRecord> MirrorDatabase<TRecord> {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            records: RefCell::new(Default::default()),
            synchronized: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn get_key(record: &Rc<TRecord>) -> u32 {
        record.record_key()
    }
    fn copy_of(record: &Rc<TRecord>) -> Rc<TRecord> {
        record.record_copy()
    }
    pub fn reset(&self) {
        self.synchronized.set(false);
    }
    pub fn find(&self, key: u32) -> Option<Rc<TRecord>> {
        self.records
            .borrow()
            .iter()
            .find(|record| Self::get_key(record) == key)
            .cloned()
    }
    pub fn count(&self) -> i32 {
        self.records.borrow().len() as i32
    }
    pub fn record_at(&self, index: i32) -> Option<Rc<TRecord>> {
        if index < 0 || index >= self.count() {
            return None;
        }
        Some(self.records.borrow()[index as usize].clone())
    }
    pub fn require_record_at(&self, index: i32) -> Rc<TRecord> {
        self.record_at(index)
            .expect("MirrorDatabase: no record at the index")
    }
    pub fn remove(&self, key: u32) -> bool {
        let index = self
            .records
            .borrow()
            .iter()
            .position(|record| Self::get_key(record) == key);
        if let Some(index) = index {
            self.records.borrow_mut().remove(index);
        }
        index.is_some()
    }
    pub fn update(&self, record: &Rc<TRecord>) {
        self.remove(Self::get_key(record));
        self.records.borrow_mut().push(Self::copy_of(record));
    }
    pub fn destroy(&self, key: u32) {
        if !self.remove(key) {
            Log::warning("Cannot find record to remove");
        }
    }
    pub fn complete(&self) {
        self.synchronized.set(true);
    }
    pub async fn synchronize(&self) -> bool {
        if LoginManager::wait_for_answer(&|| self.synchronized.get(), 5.0, 60.0).await
            != WaitResult::Received
        {
            Log::warning("Synchronization failed");
            self.synchronized.set(false);
        }
        self.synchronized.get()
    }
}

pub trait MirrorRecord: 'static {
    fn record_key(&self) -> u32;
    fn record_copy(&self) -> Rc<Self>;
}

impl MirrorRecord for MissionVendorProperties {
    fn record_key(&self) -> u32 {
        self.get_key()
    }
    fn record_copy(&self) -> Rc<Self> {
        MissionVendorProperties::duplicate(self)
    }
}

impl MirrorRecord for NewsBroadcastProperties {
    fn record_key(&self) -> u32 {
        self.get_key()
    }
    fn record_copy(&self) -> Rc<Self> {
        NewsBroadcastProperties::duplicate(self)
    }
}

impl MirrorRecord for CharacterProperties {
    fn record_key(&self) -> u32 {
        self.get_key()
    }
    fn record_copy(&self) -> Rc<Self> {
        CharacterProperties::duplicate(self)
    }
}

impl MirrorRecord for ScriptBehavior {
    fn record_key(&self) -> u32 {
        self.get_key()
    }
    fn record_copy(&self) -> Rc<Self> {
        ScriptBehavior::duplicate(self)
    }
}

impl MirrorRecord for AmbientScriptProperties {
    fn record_key(&self) -> u32 {
        self.get_key()
    }
    fn record_copy(&self) -> Rc<Self> {
        AmbientScriptProperties::duplicate(self)
    }
}
