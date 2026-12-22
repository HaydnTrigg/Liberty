use crate::common::SystemId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::content::players::ContentPlayer;
use crate::server::ControllerMessage;
use crate::server::messages::JumpInCompleteMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct JumpInCompleteCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub system: Cell<SystemId>,
}

impl JumpInCompleteCondition {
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

impl TriggerCondition for JumpInCompleteCondition {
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
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(jump) = message.and_then(message_as::<JumpInCompleteMessage>) else {
            return false;
        };
        let mission = self.base.mission();
        TriggerConditionBase::matches(&jump.system.get(), &self.system.get())
            && ContentPlayer::find(mission.mission_base().owner_client.get()).is_some()
            && jump.base.ship.get() == mission.required_owner_player().get_ship_id()
    }
}
