use crate::common::SystemId;
use crate::content::KillableSolar;
use crate::content::MissionSolar;
use crate::content::MissionSolarBase;
use crate::content::SolarKind;
use crate::content::encounters::EncounterGroupBase;
use crate::content::encounters::EncounterObjectPart;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterSolarGroup {
    pub this: Weak<Self>,
    pub base: MissionSolarBase,
    pub attitude: Cell<f32>,
    pub solar: RefCell<Option<Rc<KillableSolar>>>,
    pub kind: Cell<SolarKind>,
    pub system: Cell<SystemId>,
    pub is_target: Cell<bool>,
    pub hit_points: Cell<i32>,
    pub parts: RefCell<Vec<Rc<EncounterObjectPart>>>,
}

impl EncounterSolarGroup {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionSolarBase::new(),
            attitude: Cell::new(EncounterGroupBase::NO_ATTITUDE),
            solar: RefCell::new(None),
            kind: Cell::new(SolarKind::None),
            system: Cell::new(SystemId::default()),
            is_target: Cell::new(false),
            hit_points: Cell::new(-1),
            parts: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn solar(&self) -> Rc<KillableSolar> {
        self.solar
            .borrow()
            .clone()
            .expect("The solar group has no killable solar.")
    }
    pub fn set_solar(&self, value: Rc<KillableSolar>) {
        *self.solar.borrow_mut() = Some(value);
    }
}

impl MissionSolar for EncounterSolarGroup {
    fn mission_solar_base(&self) -> &MissionSolarBase {
        &self.base
    }
    fn mission_solar_rc(&self) -> Rc<dyn MissionSolar> {
        self.rc()
    }
}
