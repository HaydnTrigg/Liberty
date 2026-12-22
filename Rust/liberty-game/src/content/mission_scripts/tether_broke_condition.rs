use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::SpaceGeometry;
use crate::content::messages::ShipTetherMessage;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::content::missions::format_f6;
use crate::content::missions::write_line;
use crate::server::ControllerMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TetherBrokeCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub ship: RefCell<String>,
    pub other_ship: RefCell<String>,
    pub ship_id: Cell<ObjectId>,
    pub other_ship_id: Cell<ObjectId>,
    pub tethered: Cell<bool>,
    pub distance_squared: Cell<f32>,
    pub inner_distance_squared: Cell<f32>,
    pub last_distance_squared: Cell<f32>,
    pub duration: Cell<f32>,
    pub time_apart: Cell<f32>,
    pub last_test_time: Cell<f32>,
}

impl TetherBrokeCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            ship: RefCell::new(String::new()),
            other_ship: RefCell::new(String::new()),
            ship_id: Cell::new(ObjectId::default()),
            other_ship_id: Cell::new(ObjectId::default()),
            tethered: Cell::new(false),
            distance_squared: Cell::new(0.0),
            inner_distance_squared: Cell::new(0.0),
            last_distance_squared: Cell::new(0.0),
            duration: Cell::new(0.0),
            time_apart: Cell::new(0.0),
            last_test_time: Cell::new(0.0),
        });
        condition.set_ship(String::new());
        condition.set_other_ship(String::new());
        condition.ship_id.set(ObjectId::none());
        condition.other_ship_id.set(ObjectId::none());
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
    pub fn other_ship(&self) -> String {
        self.other_ship.borrow().clone()
    }
    pub fn set_other_ship(&self, value: String) {
        *self.other_ship.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for TetherBrokeCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_ship(ini.get_string(0));
        self.set_other_ship(ini.get_string(1));
        self.distance_squared.set(ini.get_float(2));
        if self.distance_squared.get() > 0.0 {
            self.distance_squared
                .set(self.distance_squared.get() * self.distance_squared.get());
        }
        self.duration.set(ini.get_float(3));
        if !ini.is_empty(4) {
            self.inner_distance_squared.set(ini.get_float(4));
            if self
                .inner_distance_squared
                .get()
                .partial_cmp(&0.0)
                .is_none_or(Ordering::is_ge)
            {
                self.inner_distance_squared
                    .set(self.inner_distance_squared.get() * self.inner_distance_squared.get());
            }
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        let mut result = false;
        if !TriggerConditionBase::is_in_space(&mission) {
            return false;
        }
        self.ship_id.set(mission.find_ship_id(&self.ship()));
        self.other_ship_id
            .set(mission.find_ship_id(&self.other_ship()));
        if self.ship_id.get().is_valid() && self.other_ship_id.get().is_valid() {
            let distance =
                SpaceGeometry::get_distance_squared(self.ship_id.get(), self.other_ship_id.get());
            if let Some(tether) = message.and_then(message_as::<ShipTetherMessage>)
                && self.ship_id.get() == tether.ship.get()
                && self.other_ship_id.get() == tether.object.get()
            {
                self.tethered.set(true);
            }
            if self.tethered.get() && self.distance_squared.get() <= distance {
                let time = mission.mission_base_base().script_time.get();
                let elapsed = if self.last_test_time.get() == 0.0 {
                    0.0
                } else {
                    time - self.last_test_time.get()
                };
                self.last_test_time.set(time);
                let change = if self.last_distance_squared.get() == 0.0 {
                    0.0
                } else {
                    distance - self.last_distance_squared.get()
                };
                self.last_distance_squared.set(distance);
                if self.inner_distance_squared.get() <= distance
                    || (self.inner_distance_squared.get() > distance && change >= 0.0)
                {
                    self.time_apart.set(self.time_apart.get() + elapsed);
                    if self.time_apart.get() >= self.duration.get() {
                        result = true;
                    }
                }
            }
            if !self.tethered.get() {
                self.time_apart.set(0.0);
            }
        }
        result
    }
    fn activate(&self) {
        let mission = self.base.mission();
        self.time_apart.set(0.0);
        self.last_distance_squared.set(0.0);
        self.last_test_time.set(0.0);
        self.ship_id.set(mission.find_ship_id(&self.ship()));
        self.other_ship_id
            .set(mission.find_ship_id(&self.other_ship()));
    }
    fn save(&self, file: &mut String) {
        write_line(
            file,
            &format!(
                "Cnd_TetherBroke = {}, {}",
                format_f6(self.time_apart.get()),
                format_f6(self.last_distance_squared.get())
            ),
        );
    }
    fn load(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("Cnd_TetherBroke") {
                self.time_apart.set(ini.get_float(0));
                self.last_distance_squared.set(ini.get_float(1));
            }
        }
    }
}
