use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::messages::TradelaneLeaveMessage;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TradelaneExitedCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub ship: RefCell<String>,
    pub ring: RefCell<String>,
    pub other_ring: RefCell<String>,
    pub ship_id: Cell<ObjectId>,
    pub other_ring_id: Cell<ObjectId>,
    pub ring_id: Cell<ObjectId>,
}

impl TradelaneExitedCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            ship: RefCell::new(String::new()),
            ring: RefCell::new(String::new()),
            other_ring: RefCell::new(String::new()),
            ship_id: Cell::new(ObjectId::default()),
            other_ring_id: Cell::new(ObjectId::default()),
            ring_id: Cell::new(ObjectId::default()),
        });
        condition.set_ship(String::new());
        condition.set_ring(String::new());
        condition.ship_id.set(ObjectId::none());
        condition.other_ring_id.set(ObjectId::none());
        condition.ring_id.set(ObjectId::none());
        condition
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn ship(&self) -> String {
        self.ship.borrow().clone()
    }
    pub fn set_ship(&self, value: String) {
        *self.ship.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn ring(&self) -> String {
        self.ring.borrow().clone()
    }
    pub fn set_ring(&self, value: String) {
        *self.ring.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn other_ring(&self) -> String {
        self.other_ring.borrow().clone()
    }
    pub fn set_other_ring(&self, value: String) {
        *self.other_ring.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for TradelaneExitedCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_ship(ini.get_string(0));
        self.set_ring(ini.get_string(1));
        if !eq_ignore_case(&self.ring.borrow(), "ANY") {
            self.ring_id
                .set(ObjectId::from_nickname(Some(&self.ring())));
        }
        if !ini.is_empty(2) {
            self.set_other_ring(ini.get_string(2));
            self.other_ring_id
                .set(ObjectId::from_nickname(Some(&self.other_ring())));
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(lane) = message.and_then(message_as::<TradelaneLeaveMessage>) else {
            return false;
        };
        self.ship_id
            .set(self.base.mission().find_ship_id(&self.ship()));
        self.ship_id.get().is_valid()
            && lane.base.ship.get() == self.ship_id.get()
            && TriggerConditionBase::matches(&lane.base.second_ring.get(), &self.ring_id.get())
            && TriggerConditionBase::matches(&lane.base.first_ring.get(), &self.other_ring_id.get())
    }
    fn activate(&self) {
        self.ship_id
            .set(self.base.mission().find_ship_id(&self.ship()));
    }
}
