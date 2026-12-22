use crate::common::CollisionGroupType;
use crate::common::EquipType;
use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::content::players::ContentPlayer;
use crate::server::ControllerMessage;
use crate::server::messages::DamageMessage;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct HealthDecreasedCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub object: RefCell<String>,
    pub attacker: RefCell<String>,
    pub relative_health: Cell<f32>,
    pub object_id: Cell<ObjectId>,
    pub attacker_id: Cell<ObjectId>,
}

impl HealthDecreasedCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            object: RefCell::new(String::new()),
            attacker: RefCell::new(String::new()),
            relative_health: Cell::new(0.0),
            object_id: Cell::new(ObjectId::default()),
            attacker_id: Cell::new(ObjectId::default()),
        });
        condition.set_object(String::new());
        condition.set_attacker(String::new());
        condition.object_id.set(ObjectId::none());
        condition.attacker_id.set(ObjectId::none());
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
    pub fn attacker(&self) -> String {
        self.attacker.borrow().clone()
    }
    pub fn set_attacker(&self, value: String) {
        *self.attacker.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for HealthDecreasedCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_object(ini.get_string(0));
        self.relative_health.set(ini.get_float(1));
        if !ini.is_empty(2) {
            self.set_attacker(ini.get_string(2));
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        if let Some(damage) = message.and_then(message_as::<DamageMessage>) {
            let mut missing = false;
            if !self.object_id.get().is_valid() && !self.object.borrow().is_empty() {
                self.object_id.set(mission.find_object_id(&self.object()));
                if !self.object_id.get().is_valid() {
                    missing = true;
                }
            }
            if !self.attacker_id.get().is_valid() && !self.attacker.borrow().is_empty() {
                self.attacker_id
                    .set(mission.find_object_id(&self.attacker()));
                if !self.attacker_id.get().is_valid() {
                    missing = true;
                }
            }
            return !missing
                && self.object_id.get() == damage.object.get()
                && damage.equipment_type.get() == EquipType::None
                && damage.group_type.get() == CollisionGroupType::None
                && damage.relative_health.get() <= self.relative_health.get()
                && (self.attacker.borrow().is_empty()
                    || self.attacker_id.get() == damage.inflictor.get());
        }
        if !self.object.borrow().is_empty()
            && self.attacker.borrow().is_empty()
            && ContentPlayer::find(mission.mission_base().owner_client.get()).is_some()
            && mission.required_owner_player().ship.borrow().is_some()
        {
            self.object_id.set(mission.find_object_id(&self.object()));
            if self.object_id.get().is_valid() {
                let mut relative = 0.0;
                SpaceObjects::get_relative_health(self.object_id.get(), &mut relative);
                return relative <= self.relative_health.get();
            }
        }
        false
    }
    fn activate(&self) {
        let mission = self.base.mission();
        if !self.object.borrow().is_empty() {
            self.object_id.set(mission.find_object_id(&self.object()));
        }
        if !self.attacker.borrow().is_empty() {
            self.attacker_id
                .set(mission.find_object_id(&self.attacker()));
        }
    }
}
