use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GiveNeuroNetObjectivesAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
}

impl GiveNeuroNetObjectivesAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for GiveNeuroNetObjectivesAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, _ini: &mut IniReader) {}
    fn execute(&self) {
        self.base.mission().update_objectives();
    }
}
