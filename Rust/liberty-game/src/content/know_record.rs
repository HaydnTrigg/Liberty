use crate::common::StringId;
use crate::content::OfferReputationLevel;
use crate::content::ReputationLevels;
use crate::content::bases::IOfferContent;
use crate::content::players::ContentPlayer;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct KnowRecord {
    pub this: Weak<Self>,
    pub cost: Cell<u32>,
    pub knowledge: Cell<StringId>,
    pub text: Cell<StringId>,
    pub reputation_level: Cell<OfferReputationLevel>,
}

impl KnowRecord {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            cost: Cell::new(Default::default()),
            knowledge: Cell::new(Default::default()),
            text: Cell::new(Default::default()),
            reputation_level: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn equal(&self, other: &Rc<KnowRecord>) -> bool {
        self.cost.get() == other.cost.get()
            && self.knowledge.get() == other.knowledge.get()
            && self.text.get() == other.text.get()
            && self.reputation_level.get() == other.reputation_level.get()
    }
    pub fn duplicate(&self) -> Rc<KnowRecord> {
        let copy = KnowRecord::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<KnowRecord>) {
        self.cost.set(other.cost.get());
        self.knowledge.set(other.knowledge.get());
        self.text.set(other.text.get());
        self.reputation_level.set(other.reputation_level.get());
    }
    pub fn is_available(&self, player: &Rc<ContentPlayer>, reputation: f32) -> bool {
        reputation >= ReputationLevels::required()[self.reputation_level.get().0 as usize]
            && !player.knows(self.knowledge.get())
    }
    pub fn read(&self, ini: &mut IniReader) -> bool {
        self.text.set(StringId(ini.get_int(0) as u32));
        self.knowledge.set(StringId(ini.get_int(1) as u32));
        self.cost.set(ini.get_int(2) as u32);
        self.reputation_level
            .set(OfferReputationLevel(ini.get_int(3)));
        self.reputation_level.get() >= OfferReputationLevel::Level0
            && self.reputation_level.get() <= OfferReputationLevel::Level3
    }
}

impl IOfferContent for KnowRecord {}
