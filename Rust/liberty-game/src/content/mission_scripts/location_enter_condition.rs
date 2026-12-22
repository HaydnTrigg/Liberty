use crate::common::BaseId;
use crate::common::RoomId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::server::ControllerMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LocationEnterCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub location: Cell<RoomId>,
    pub base_2: Cell<BaseId>,
}

impl LocationEnterCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            location: Cell::new(RoomId::default()),
            base_2: Cell::new(BaseId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for LocationEnterCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut base = self.base_2.get();
        let mut location = self.location.get();
        TriggerConditionBase::read_room(ini, &mut base, &mut location);
        self.base_2.set(base);
        self.location.set(location);
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        TriggerConditionBase::is_in_room(
            &self.base.mission(),
            message,
            self.base_2.get(),
            self.location.get(),
        )
    }
}
