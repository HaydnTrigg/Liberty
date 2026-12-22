use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DisableFriendlyFireAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub names: RefCell<Vec<String>>,
}

impl DisableFriendlyFireAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            names: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for DisableFriendlyFireAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut value_index = 0;
        while !ini.is_empty(value_index) {
            self.names.borrow_mut().push(
                NameLimits::cut(Some(&ini.get_string(value_index)), NameLimits::NICKNAME)
                    .unwrap_or_default(),
            );
            value_index += 1;
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let mut excused = mission
            .mission_base_base()
            .friendly_fire_excused
            .borrow_mut();
        for name in self.names.borrow().iter() {
            if !excused.contains(name) {
                excused.push(name.clone());
            }
        }
    }
}
