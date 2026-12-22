use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::content::ReputationInstance;
use crate::content::ReputationScale;
use crate::content::players::ContentPlayer;
use crate::server::Reputations;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BribeRecord {
    pub this: Weak<Self>,
    pub cost: Cell<u32>,
    pub faction: Cell<ReputationGroupId>,
    pub text_id: Cell<StringId>,
}

impl BribeRecord {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            cost: Cell::new(Default::default()),
            faction: Cell::new(Default::default()),
            text_id: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<BribeRecord> {
        let copy = BribeRecord::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<BribeRecord>) {
        self.cost.set(other.cost.get());
        self.faction.set(other.faction.get());
        self.text_id.set(other.text_id.get());
    }
    pub fn is_available(&self, player: &Rc<ContentPlayer>) -> bool {
        let mut reputation = 0.0f32;
        let reputation_id = player.get_reputation();
        Reputations::get_reputation_group_feelings(
            reputation_id,
            self.faction.get(),
            &mut reputation,
        );
        reputation < ReputationScale::FRIENDLY
    }
    pub fn read(&self, ini: &mut IniReader) -> bool {
        let mut faction = self.faction.get();
        let found = Reputations::get_reputation_group(&mut faction, Some(&ini.get_string(0)));
        self.faction.set(faction);
        if !found {
            return false;
        }

        self.cost.set(ini.get_int(1) as u32);
        if self.cost.get() == 0 {
            return false;
        }

        self.text_id.set(StringId(ini.get_int(2) as u32));
        true
    }
}
