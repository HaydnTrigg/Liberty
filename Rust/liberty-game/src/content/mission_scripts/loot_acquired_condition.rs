use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::content::missions::write_line;
use crate::server::ControllerMessage;
use crate::server::messages::TractoredMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LootAcquiredCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub loot_label: Cell<IdString>,
    pub ship: RefCell<String>,
    pub acquired_count: Cell<i32>,
    pub required_count: Cell<i32>,
}

impl LootAcquiredCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            loot_label: Cell::new(IdString::new()),
            ship: RefCell::new(String::new()),
            acquired_count: Cell::new(0),
            required_count: Cell::new(-1),
        });
        let mut loot_label = condition.loot_label.get();
        loot_label.id = 0;
        condition.loot_label.set(loot_label);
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
}

impl TriggerCondition for LootAcquiredCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut loot_label = self.loot_label.get();
        loot_label.id = NicknameId::create(Some(&ini.get_string(0)));
        self.loot_label.set(loot_label);
        self.set_ship(ini.get_string(1));
        if !ini.is_empty(2) {
            self.required_count.set(ini.get_int(2));
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(acquired) = message.and_then(message_as::<TractoredMessage>) else {
            return false;
        };
        let mission = self.base.mission();
        let ship_id = mission.find_ship_id(&self.ship());
        if mission.has_label(acquired.loot.get(), self.loot_label.get().id)
            && ship_id == acquired.ship.get()
        {
            self.acquired_count.set(self.acquired_count.get() + 1);
        }
        (ship_id == acquired.ship.get()
            && self.required_count.get() == -1
            && self.acquired_count.get()
                == mission
                    .mission_base()
                    .label_objects
                    .count(self.loot_label.get().id))
            || self.required_count.get() == self.acquired_count.get()
    }
    fn activate(&self) {
        self.acquired_count.set(0);
    }
    fn save(&self, file: &mut String) {
        write_line(
            file,
            &format!("Cnd_LootAcquired = {}", self.acquired_count.get()),
        );
    }
    fn load(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("Cnd_LootAcquired") {
                self.acquired_count.set(ini.get_int(0));
            }
        }
    }
}
