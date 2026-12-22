use crate::common::ReputationGroupId;
use crate::common::WeightedVector;
use crate::content::NpcMission;
use crate::content::VectorSet;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BaseFaction {
    pub this: Weak<Self>,
    pub faction: Cell<ReputationGroupId>,
    pub npcs: Rc<VectorSet<u32>>,
    pub missions: Rc<WeightedVector<Rc<NpcMission>>>,
}

impl BaseFaction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            faction: Cell::new(ReputationGroupId::none()),
            npcs: VectorSet::new(),
            missions: WeightedVector::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<BaseFaction> {
        let copy = BaseFaction::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<BaseFaction>) {
        self.faction.set(other.faction.get());
        let npcs = other.npcs.base.borrow().clone();
        self.npcs.base.borrow_mut().clear();
        self.npcs.base.borrow_mut().extend(npcs);

        let missions = other.missions.base.borrow().clone();
        self.missions.base.borrow_mut().clear();
        for (mission, weight) in missions {
            self.missions
                .base
                .borrow_mut()
                .push((NpcMission::duplicate(&mission), weight));
        }
    }
}
