use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EnableEncounterAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub encounter: RefCell<String>,
}

impl EnableEncounterAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            encounter: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn encounter(&self) -> String {
        self.encounter.borrow().clone()
    }
    pub fn set_encounter(&self, value: String) {
        *self.encounter.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::SHORT_NAME).unwrap_or_default();
    }
}

impl TriggerAction for EnableEncounterAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_encounter(ini.get_string(0));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let randoms = mission.mission_base().random_encounters.borrow().clone();
        for random in randoms {
            if *random.name.borrow() != *self.encounter.borrow() {
                continue;
            }
            let parameterizer = random.parameterizer.borrow().clone();
            let parameters = random.parameters.borrow().clone();
            if let (Some(parameterizer), Some(parameters)) = (parameterizer, parameters) {
                parameterizer.reset(&parameters);
                random.enabled.set(true);
            }
        }
    }
}
