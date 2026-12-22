use crate::common::ArchetypeId;
use crate::common::ReputationGroupId;
use crate::content::VectorSet;
use crate::content::encounters::LootGoal;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct VignetteCriticalLoot {
    pub this: Weak<Self>,
    pub description_index: Cell<i32>,
    pub archetype: Cell<ArchetypeId>,
    pub goals: Rc<VectorSet<LootGoal>>,
    pub all_factions: Cell<bool>,
    pub factions: Rc<VectorSet<ReputationGroupId>>,
}

impl VignetteCriticalLoot {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            description_index: Cell::new(0),
            archetype: Cell::new(Default::default()),
            goals: VectorSet::new(),
            all_factions: Cell::new(false),
            factions: VectorSet::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
