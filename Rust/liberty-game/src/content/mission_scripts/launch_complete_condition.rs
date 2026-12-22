use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::messages::LaunchCompleteMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LaunchCompleteCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub from: RefCell<String>,
    pub ship: RefCell<String>,
    pub from_id: Cell<ObjectId>,
    pub ship_id: Cell<ObjectId>,
}

impl LaunchCompleteCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            from: RefCell::new(String::new()),
            ship: RefCell::new(String::new()),
            from_id: Cell::new(ObjectId::default()),
            ship_id: Cell::new(ObjectId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn from(&self) -> String {
        self.from.borrow().clone()
    }
    pub fn set_from(&self, value: String) {
        *self.from.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn ship(&self) -> String {
        self.ship.borrow().clone()
    }
    pub fn set_ship(&self, value: String) {
        *self.ship.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for LaunchCompleteCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_ship(ini.get_string(0));
        if !ini.is_empty(1) {
            self.set_from(ini.get_string(1));
            self.from_id
                .set(ObjectId::from_nickname(Some(&self.from())));
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(launch) = message.and_then(message_as::<LaunchCompleteMessage>) else {
            return false;
        };
        if !self.ship_id.get().is_valid() {
            self.ship_id
                .set(self.base.mission().find_ship_id(&self.ship()));
        }
        self.ship_id.get().is_valid()
            && launch.base.ship.get() == self.ship_id.get()
            && TriggerConditionBase::matches(&launch.from.get(), &self.from_id.get())
    }
    fn activate(&self) {
        self.ship_id
            .set(self.base.mission().find_ship_id(&self.ship()));
    }
}
