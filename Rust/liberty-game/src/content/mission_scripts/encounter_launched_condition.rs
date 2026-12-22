use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::messages::EncounterLaunchedMessage;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterLaunchedCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub encounter: Cell<IdString>,
}

impl EncounterLaunchedCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            encounter: Cell::new(IdString::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for EncounterLaunchedCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut encounter = self.encounter.get();
        encounter.id = NicknameId::create(Some(&ini.get_string(0)));
        self.encounter.set(encounter);
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(encounter) = message.and_then(message_as::<EncounterLaunchedMessage>) else {
            return false;
        };
        for &launched in &encounter.wings {
            if launched == self.encounter.get().id {
                return true;
            }
        }
        false
    }
}
