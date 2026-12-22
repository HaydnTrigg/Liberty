use crate::common::SystemId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::messages::SystemExitMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SystemExitCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub system: Cell<SystemId>,
    pub to_system: Cell<SystemId>,
}

impl SystemExitCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            system: Cell::new(SystemId::default()),
            to_system: Cell::new(SystemId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for SystemExitCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut system = self.system.get();
        TriggerConditionBase::read_system(&ini.get_string(0), &mut system);
        self.system.set(system);
        if !ini.is_empty(1) {
            let mut to_system = self.to_system.get();
            TriggerConditionBase::read_system(&ini.get_string(1), &mut to_system);
            self.to_system.set(to_system);
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(exit) = message.and_then(message_as::<SystemExitMessage>) else {
            return false;
        };
        TriggerConditionBase::matches(&exit.system.get(), &self.system.get())
            && TriggerConditionBase::matches(&exit.to_system.get(), &self.to_system.get())
    }
}
