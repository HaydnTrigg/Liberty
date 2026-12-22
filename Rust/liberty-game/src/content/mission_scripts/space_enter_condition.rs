use crate::common::SystemId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use crate::server::messages::PlayerLaunchedMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SpaceEnterCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub system: Cell<SystemId>,
}

impl SpaceEnterCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            system: Cell::new(SystemId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for SpaceEnterCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let name =
            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::LONG_NAME).unwrap_or_default();
        if !ini.is_empty(0) && name != "no_params" {
            let mut system = self.system.get();
            GameApi::get_system_id(&mut system, Some(&ini.get_string(0)));
            self.system.set(system);
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        message
            .and_then(message_as::<PlayerLaunchedMessage>)
            .is_some_and(|launched| {
                TriggerConditionBase::matches(&launched.system.get(), &self.system.get())
            })
    }
}
