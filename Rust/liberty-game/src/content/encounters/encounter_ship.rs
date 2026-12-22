use crate::content::encounters::EncounterObject;
use crate::content::encounters::EncounterObjectBase;
use crate::content::encounters::EncounterShipRole;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterShip {
    pub this: Weak<Self>,
    pub base: EncounterObjectBase,
    pub role: Cell<EncounterShipRole>,
    pub group_id: Cell<i32>,
}

impl EncounterShip {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EncounterObjectBase::new(),
            role: Cell::new(EncounterShipRole::default()),
            group_id: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<EncounterShip> {
        let copy = EncounterShip::new();
        copy.copy_from_encounter_ship(&self.rc());
        copy
    }
    pub fn copy_from_encounter_ship(&self, other: &Rc<EncounterShip>) {
        let object: Rc<dyn EncounterObject> = other.clone();
        self.copy_from(&object);
        self.role.set(other.role.get());
        self.group_id.set(other.group_id.get());
    }
}

impl EncounterObject for EncounterShip {
    fn encounter_object_base(&self) -> &EncounterObjectBase {
        &self.base
    }
    fn encounter_object_rc(&self) -> Rc<dyn EncounterObject> {
        self.rc()
    }
}
