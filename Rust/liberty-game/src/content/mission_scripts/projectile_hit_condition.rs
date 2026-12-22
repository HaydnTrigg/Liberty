use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::content::missions::write_line;
use crate::server::ControllerMessage;
use crate::server::messages::DamageMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ProjectileHitCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub target: RefCell<String>,
    pub source: RefCell<String>,
    pub required_hits: Cell<i32>,
    pub target_id: Cell<ObjectId>,
    pub source_id: Cell<ObjectId>,
    pub hit_count: Cell<i32>,
}

impl ProjectileHitCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            target: RefCell::new(String::new()),
            source: RefCell::new(String::new()),
            required_hits: Cell::new(1),
            target_id: Cell::new(ObjectId::default()),
            source_id: Cell::new(ObjectId::default()),
            hit_count: Cell::new(0),
        });
        condition.set_target(String::new());
        condition.set_source(String::new());
        condition.target_id.set(ObjectId::none());
        condition.source_id.set(ObjectId::none());
        condition
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn target(&self) -> String {
        self.target.borrow().clone()
    }
    pub fn set_target(&self, value: String) {
        *self.target.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn source(&self) -> String {
        self.source.borrow().clone()
    }
    pub fn set_source(&self, value: String) {
        *self.source.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for ProjectileHitCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_target(ini.get_string(0));
        self.required_hits.set(ini.get_int(1));
        if !ini.is_empty(2) {
            self.set_source(ini.get_string(2));
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(hit) = message.and_then(message_as::<DamageMessage>) else {
            return false;
        };
        let mission = self.base.mission();
        if !self.target_id.get().is_valid() {
            self.target_id.set(mission.find_object_id(&self.target()));
        }
        if !self.source.borrow().is_empty() && !self.source_id.get().is_valid() {
            self.source_id.set(mission.find_object_id(&self.source()));
        }
        if !(self.target_id.get().is_valid()
            && hit.object.get() == self.target_id.get()
            && TriggerConditionBase::matches(&hit.inflictor.get(), &self.source_id.get()))
        {
            return false;
        }
        self.hit_count.set(self.hit_count.get() + 1);
        self.hit_count.get() >= self.required_hits.get()
    }
    fn activate(&self) {
        let mission = self.base.mission();
        self.target_id.set(mission.find_object_id(&self.target()));
        if !self.source.borrow().is_empty() {
            self.source_id.set(mission.find_object_id(&self.source()));
        }
        self.hit_count.set(0);
    }
    fn save(&self, file: &mut String) {
        write_line(file, &format!("Cnd_ProjHit = {}", self.hit_count.get()));
    }
    fn load(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("Cnd_ProjHit") {
                self.hit_count.set(ini.get_int(0));
            }
        }
    }
}
