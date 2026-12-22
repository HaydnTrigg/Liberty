use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::mission_scripts::AttitudeComparison;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::missions::MissionObjectiveBase;
use crate::server::ControllerMessage;
use crate::server::Reputations;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct WatchVibeCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub comparison: Cell<AttitudeComparison>,
    pub object: RefCell<String>,
    pub other_object: RefCell<String>,
    pub object_id: Cell<ObjectId>,
    pub other_object_id: Cell<ObjectId>,
    pub value: Cell<f32>,
}

impl WatchVibeCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            comparison: Cell::new(AttitudeComparison::default()),
            object: RefCell::new(String::new()),
            other_object: RefCell::new(String::new()),
            object_id: Cell::new(ObjectId::default()),
            other_object_id: Cell::new(ObjectId::default()),
            value: Cell::new(0.0),
        });
        condition.set_object(String::new());
        condition.set_other_object(String::new());
        condition.object_id.set(ObjectId::none());
        condition.other_object_id.set(ObjectId::none());
        condition.value.set(0.0);
        condition
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn object(&self) -> String {
        self.object.borrow().clone()
    }
    pub fn set_object(&self, value: String) {
        *self.object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn other_object(&self) -> String {
        self.other_object.borrow().clone()
    }
    pub fn set_other_object(&self, value: String) {
        *self.other_object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for WatchVibeCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_object(ini.get_string(0));
        self.set_other_object(ini.get_string(1));
        if MissionObjectiveBase::starts_like_number(&ini.get_string(2)) {
            self.value.set(ini.get_float(2));
        } else {
            let name = NameLimits::cut(Some(&ini.get_string(2)), NameLimits::LONG_NAME)
                .unwrap_or_default();
            self.value
                .set(self.base.mission().get_reputation_value(&name));
        }
        if !ini.is_empty(3) {
            if eq_ignore_case(&ini.get_string(3), "lt") {
                self.comparison.set(AttitudeComparison::AtMost);
            } else if eq_ignore_case(&ini.get_string(3), "gt") {
                self.comparison.set(AttitudeComparison::AtLeast);
            } else if eq_ignore_case(&ini.get_string(3), "eq") {
                self.comparison.set(AttitudeComparison::Exactly);
            }
        }
    }
    fn test(&self, _message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        if !self.object_id.get().is_valid() {
            self.object_id.set(mission.find_object_id(&self.object()));
        }
        if !self.other_object_id.get().is_valid() {
            self.other_object_id
                .set(mission.find_object_id(&self.other_object()));
        }
        if !self.object_id.get().is_valid() || !self.other_object_id.get().is_valid() {
            return false;
        }
        let mut reputation = 0;
        let mut other_reputation = 0;
        let mut attitude = 0.0;
        SpaceObjects::get_reputation(self.object_id.get(), &mut reputation);
        SpaceObjects::get_reputation(self.other_object_id.get(), &mut other_reputation);
        Reputations::get_attitude(reputation, other_reputation, &mut attitude);
        match self.comparison.get() {
            AttitudeComparison::AtMost => attitude <= self.value.get(),
            AttitudeComparison::AtLeast => attitude >= self.value.get(),
            AttitudeComparison::Exactly => attitude == self.value.get(),
        }
    }
    fn activate(&self) {
        let mission = self.base.mission();
        self.object_id.set(mission.find_object_id(&self.object()));
        self.other_object_id
            .set(mission.find_object_id(&self.other_object()));
    }
}
