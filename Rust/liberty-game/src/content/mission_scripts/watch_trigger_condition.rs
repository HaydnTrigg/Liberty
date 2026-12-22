use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::MissionTriggerState;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::server::ControllerMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct WatchTriggerCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub watched_trigger: Cell<IdString>,
    pub watched_state: Cell<IdString>,
}

impl WatchTriggerCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            watched_trigger: Cell::new(IdString::new()),
            watched_state: Cell::new(IdString::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for WatchTriggerCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut watched_trigger = self.watched_trigger.get();
        watched_trigger.id = NicknameId::create(Some(&ini.get_string(0)));
        self.watched_trigger.set(watched_trigger);
        let mut watched_state = self.watched_state.get();
        watched_state.id = NicknameId::create(Some(&ini.get_string(1)));
        self.watched_state.set(watched_state);
    }
    fn test(&self, _message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        let Some(trigger) = mission
            .mission_base_base()
            .triggers
            .borrow()
            .get(&self.watched_trigger.get().id)
            .cloned()
        else {
            return false;
        };
        let current = trigger.state.get();
        let state = self.watched_state.get().id;
        (state == TriggerConditionBase::active_state_id() && current == MissionTriggerState::Active)
            || (state == TriggerConditionBase::inactive_state_id()
                && current == MissionTriggerState::Inactive)
            || (state == TriggerConditionBase::complete_state_id()
                && current == MissionTriggerState::Complete)
            || (state == TriggerConditionBase::on_state_id()
                && current == MissionTriggerState::Active)
            || (state == TriggerConditionBase::off_state_id()
                && (current == MissionTriggerState::Inactive
                    || current == MissionTriggerState::Complete))
    }
}
