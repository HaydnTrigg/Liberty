use crate::content::MissionShip;
use crate::content::MissionShipBase;
use crate::content::NpcReputationInfo;
use crate::content::SpaceNpc;
use crate::content::encounters::EncounterObjectBase;
use crate::content::encounters::EncounterObjectPart;
use crate::content::encounters::EncounterShipRole;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterShipSpawn {
    pub this: Weak<Self>,
    pub base: MissionShipBase,
    pub npc: Rc<SpaceNpc>,
    pub name: RefCell<Option<Rc<NpcReputationInfo>>>,
    pub is_target: Cell<bool>,
    pub role: Cell<EncounterShipRole>,
    pub parts: RefCell<Vec<Rc<EncounterObjectPart>>>,
}

impl EncounterShipSpawn {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionShipBase::new(),
            npc: SpaceNpc::new(),
            name: RefCell::new(None),
            is_target: Cell::new(true),
            role: Cell::new(EncounterShipRole::Defensive),
            parts: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clone_default(&self) -> Rc<EncounterShipSpawn> {
        let copy = EncounterShipSpawn::new();
        copy.copy_from_encounter_ship_spawn(&self.rc());
        copy
    }
    pub fn copy_from_encounter_ship_spawn(&self, other: &Rc<EncounterShipSpawn>) {
        let ship: Rc<dyn MissionShip> = other.clone();
        self.copy_from(&ship);
        self.npc.copy_from(&other.npc);
        let name = other.name.borrow().clone();
        *self.name.borrow_mut() = name;
        self.is_target.set(other.is_target.get());
        self.role.set(other.role.get());
        let parts = other.parts.borrow().clone();
        EncounterObjectBase::copy_parts(&mut self.parts.borrow_mut(), &parts);
    }
}

impl MissionShip for EncounterShipSpawn {
    fn mission_ship_base(&self) -> &MissionShipBase {
        &self.base
    }
    fn mission_ship_rc(&self) -> Rc<dyn MissionShip> {
        self.rc()
    }
}
