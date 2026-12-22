use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::messages::ScanCargoMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CargoScannedCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub scanner: RefCell<String>,
    pub scanned: RefCell<String>,
    pub scanner_id: Cell<ObjectId>,
    pub scanned_id: Cell<ObjectId>,
}

impl CargoScannedCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            scanner: RefCell::new(String::new()),
            scanned: RefCell::new(String::new()),
            scanner_id: Cell::new(ObjectId::default()),
            scanned_id: Cell::new(ObjectId::default()),
        });
        condition.set_scanner(String::new());
        condition.set_scanned(String::new());
        condition.scanner_id.set(ObjectId::none());
        condition.scanned_id.set(ObjectId::none());
        condition
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn scanner(&self) -> String {
        self.scanner.borrow().clone()
    }
    pub fn set_scanner(&self, value: String) {
        *self.scanner.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn scanned(&self) -> String {
        self.scanned.borrow().clone()
    }
    pub fn set_scanned(&self, value: String) {
        *self.scanned.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for CargoScannedCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        if !ini.is_empty(0) && !ini.is_empty(1) {
            self.set_scanner(ini.get_string(0));
            self.set_scanned(ini.get_string(1));
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(ids) = message.and_then(message_as::<ScanCargoMessage>) else {
            return false;
        };
        let mission = self.base.mission();
        let mut missing = false;
        if self.scanner() != "none" && !self.scanner_id.get().is_valid() {
            self.scanner_id.set(mission.find_ship_id(&self.scanner()));
            if !self.scanner_id.get().is_valid() {
                missing = true;
            }
        }
        if self.scanned() != "none" && !self.scanned_id.get().is_valid() {
            self.scanned_id.set(mission.find_ship_id(&self.scanned()));
            if !self.scanned_id.get().is_valid() {
                return false;
            }
        }
        if missing || !self.scanner_id.get().is_valid() {
            return false;
        }
        if self.scanned_id.get().is_valid() {
            return self.scanner_id.get() == ids.scanner.get()
                && self.scanned_id.get() == ids.target.get();
        }
        self.scanner_id.get() == ids.scanner.get()
    }
    fn activate(&self) {
        let mission = self.base.mission();
        if self.scanner() != "none" {
            self.scanner_id.set(mission.find_ship_id(&self.scanner()));
        }
        if self.scanned() != "none" {
            self.scanned_id.set(mission.find_ship_id(&self.scanned()));
        }
    }
}
