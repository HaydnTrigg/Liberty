use crate::common::SystemId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::messages::SystemEnterMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SystemEnterCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub from_system: Cell<SystemId>,
    pub system: Cell<SystemId>,
}

impl SystemEnterCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            from_system: Cell::new(SystemId::default()),
            system: Cell::new(SystemId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for SystemEnterCondition {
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
            let mut from_system = self.from_system.get();
            TriggerConditionBase::read_system(&ini.get_string(1), &mut from_system);
            self.from_system.set(from_system);
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        if let Some(enter) = message.and_then(message_as::<SystemEnterMessage>) {
            return TriggerConditionBase::matches(&enter.system.get(), &self.system.get())
                && TriggerConditionBase::matches(
                    &enter.from_system.get(),
                    &self.from_system.get(),
                );
        }
        self.base.mission().required_owner_player().get_system_id() == self.system.get()
    }
}
