use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::server::ControllerMessage;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TrueCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
}

impl TrueCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for TrueCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, _ini: &mut IniReader) {}
    fn test(&self, _message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        true
    }
}
