use crate::common::NicknameId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::players::ContentPlayer;
use crate::server::ControllerMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct HasMissionCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub expects_mission: Cell<bool>,
}

impl HasMissionCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            expects_mission: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for HasMissionCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let name =
            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::LONG_NAME).unwrap_or_default();
        if name == "yes" {
            self.expects_mission.set(true);
        } else if name == "no" {
            self.expects_mission.set(false);
        }
    }
    fn test(&self, _message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some() {
            if NicknameId::is_null(mission.required_owner_player().mission.get()) {
                return !self.expects_mission.get();
            }
            return self.expects_mission.get();
        }
        false
    }
}
