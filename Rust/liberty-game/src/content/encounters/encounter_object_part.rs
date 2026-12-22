use crate::content::MissionLoot;
use crate::content::MissionLootBase;
use crate::content::encounters::EncounterPartKind;
use crate::content::encounters::LootGoal;
use crate::content::random_missions::VignetteCriticalLoot;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterObjectPart {
    pub this: Weak<Self>,
    pub base: MissionLootBase,
    pub kind: Cell<EncounterPartKind>,
    pub goal: Cell<LootGoal>,
    pub critical_loot: RefCell<Option<Rc<VignetteCriticalLoot>>>,
}

impl EncounterObjectPart {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionLootBase::new(),
            kind: Cell::new(EncounterPartKind::default()),
            goal: Cell::new(LootGoal::default()),
            critical_loot: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_critical_loot(&self) -> Rc<VignetteCriticalLoot> {
        self.critical_loot
            .borrow()
            .clone()
            .expect("The part has no critical loot.")
    }
    pub fn clone_default(&self) -> Rc<EncounterObjectPart> {
        let copy = EncounterObjectPart::new();
        copy.copy_from_encounter_object_part(&self.rc());
        copy
    }
    pub fn copy_from_encounter_object_part(&self, other: &Rc<EncounterObjectPart>) {
        let loot: Rc<dyn MissionLoot> = other.clone();
        self.copy_from(&loot);
        self.kind.set(other.kind.get());
        self.goal.set(other.goal.get());
        let critical_loot = other.critical_loot.borrow().clone();
        *self.critical_loot.borrow_mut() = critical_loot;
    }
}

impl MissionLoot for EncounterObjectPart {
    fn mission_loot_base(&self) -> &MissionLootBase {
        &self.base
    }
    fn mission_loot_rc(&self) -> Rc<dyn MissionLoot> {
        self.rc()
    }
}
