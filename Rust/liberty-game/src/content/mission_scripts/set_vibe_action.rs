use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetVibeAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub first_object: RefCell<String>,
    pub second_object: RefCell<String>,
    pub min: Cell<f32>,
    pub max: Cell<f32>,
}

impl SetVibeAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            first_object: RefCell::new(String::new()),
            second_object: RefCell::new(String::new()),
            min: Cell::new(0.0),
            max: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn first_object(&self) -> String {
        self.first_object.borrow().clone()
    }
    pub fn set_first_object(&self, value: String) {
        *self.first_object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn second_object(&self) -> String {
        self.second_object.borrow().clone()
    }
    pub fn set_second_object(&self, value: String) {
        *self.second_object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for SetVibeAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_first_object(ini.get_string(0));
        self.set_second_object(ini.get_string(1));
        let mission = self.base.mission();
        self.min
            .set(TriggerActionBase::read_reputation_value(ini, 2, &mission));
        self.max.set(self.min.get());
        if !ini.is_empty(3) {
            self.max
                .set(TriggerActionBase::read_reputation_value(ini, 3, &mission));
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let first_object_id = mission.find_object_id(&self.first_object());
        let second_object_id = mission.find_object_id(&self.second_object());
        if first_object_id.is_valid() && second_object_id.is_valid() {
            mission.set_vibe(
                first_object_id,
                second_object_id,
                self.min.get(),
                self.max.get(),
            );
        }
    }
}
