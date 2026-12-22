use crate::content::SolarKind;
use crate::content::encounters::EncounterObject;
use crate::content::encounters::EncounterObjectBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterSolar {
    pub this: Weak<Self>,
    pub base: EncounterObjectBase,
    pub kind: Cell<SolarKind>,
    pub reputation: Cell<i32>,
}

impl EncounterSolar {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EncounterObjectBase::new(),
            kind: Cell::new(SolarKind::None),
            reputation: Cell::new(-1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<EncounterSolar> {
        let copy = EncounterSolar::new();
        copy.copy_from_encounter_solar(&self.rc());
        copy
    }
    pub fn copy_from_encounter_solar(&self, other: &Rc<EncounterSolar>) {
        let object: Rc<dyn EncounterObject> = other.clone();
        self.copy_from(&object);
        self.kind.set(other.kind.get());
        self.reputation.set(other.reputation.get());
    }
}

impl EncounterObject for EncounterSolar {
    fn encounter_object_base(&self) -> &EncounterObjectBase {
        &self.base
    }
    fn encounter_object_rc(&self) -> Rc<dyn EncounterObject> {
        self.rc()
    }
}
