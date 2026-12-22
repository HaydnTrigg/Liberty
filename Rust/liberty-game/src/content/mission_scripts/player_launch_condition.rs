use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::messages::PlayerLaunchMessage;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerLaunchCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
}

impl PlayerLaunchCondition {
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

impl TriggerCondition for PlayerLaunchCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, _ini: &mut IniReader) {}
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        message
            .and_then(message_as::<PlayerLaunchMessage>)
            .is_some_and(|launch| {
                launch.client.get() == self.base.mission().mission_base().owner_client.get()
            })
    }
}
