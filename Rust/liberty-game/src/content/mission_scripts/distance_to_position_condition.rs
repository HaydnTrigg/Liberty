use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::mission_scripts::DistanceRule;
use crate::content::mission_scripts::DistanceTick;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::content::missions::format_f6;
use crate::content::missions::write_line;
use crate::server::ControllerMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DistanceToPositionCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub position: Cell<Vector>,
    pub object: RefCell<String>,
    pub distance_squared: Cell<f32>,
    pub inside: Cell<bool>,
    pub time_left: Cell<f32>,
    pub duration: Cell<f32>,
    pub tick: Cell<DistanceTick>,
    pub last_distance_squared: Cell<f32>,
    pub object_id: Cell<ObjectId>,
}

impl DistanceToPositionCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            position: Cell::new(Vector::default()),
            object: RefCell::new(String::new()),
            distance_squared: Cell::new(0.0),
            inside: Cell::new(false),
            time_left: Cell::new(0.0),
            duration: Cell::new(0.0),
            tick: Cell::new(DistanceTick::TickAlways),
            last_distance_squared: Cell::new(0.0),
            object_id: Cell::new(ObjectId::default()),
        });
        condition.set_object(String::new());
        condition.object_id.set(ObjectId::none());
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
}

impl TriggerCondition for DistanceToPositionCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut inside = self.inside.get();
        TriggerConditionBase::read_side(ini, &mut inside);
        self.inside.set(inside);
        self.set_object(ini.get_string(1));
        let mut position = self.position.get();
        position.x = ini.get_float(2);
        position.y = ini.get_float(3);
        position.z = ini.get_float(4);
        self.position.set(position);
        self.distance_squared.set(ini.get_float(5));
        if self
            .distance_squared
            .get()
            .partial_cmp(&0.0)
            .is_none_or(Ordering::is_gt)
        {
            self.distance_squared
                .set(self.distance_squared.get() * self.distance_squared.get());
        }
        if !ini.is_empty(6) && ini.get_float(6) >= 0.0 {
            self.duration.set(ini.get_float(6));
        }
        let mut tick = self.tick.get();
        TriggerConditionBase::read_tick(ini, 7, &mut tick);
        self.tick.set(tick);
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        let Some(heartbeat) = message.and_then(message_as::<HeartbeatMessage>) else {
            return false;
        };
        if !TriggerConditionBase::is_in_space(&mission) {
            return false;
        }
        self.object_id.set(mission.find_object_id(&self.object()));
        let mut location = Vector::default();
        let mut orientation = Matrix3::default();
        if !self.object_id.get().is_valid()
            || !SpaceObjects::get_location_orientation(
                self.object_id.get(),
                &mut location,
                &mut orientation,
            )
        {
            return false;
        }
        let mut last = self.last_distance_squared.get();
        let mut time_left = self.time_left.get();
        let rule = DistanceRule {
            inside: self.inside.get(),
            distance: self.distance_squared.get(),
            tick: self.tick.get(),
            duration: self.duration.get(),
        };
        let result = TriggerConditionBase::count_distance(
            TriggerConditionBase::squared_distance(location, self.position.get()),
            rule,
            heartbeat.seconds,
            &mut last,
            &mut time_left,
        );
        self.last_distance_squared.set(last);
        self.time_left.set(time_left);
        result
    }
    fn activate(&self) {
        if !self.object.borrow().is_empty() {
            self.object_id
                .set(self.base.mission().find_ship_id(&self.object()));
        }
        self.time_left.set(self.duration.get());
        self.last_distance_squared.set(0.0);
    }
    fn save(&self, file: &mut String) {
        write_line(
            file,
            &format!(
                "Cnd_DistVec = {}, {}",
                format_f6(self.time_left.get()),
                format_f6(self.last_distance_squared.get())
            ),
        );
    }
    fn load(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("Cnd_DistVec") {
                self.time_left.set(ini.get_float(0));
                self.last_distance_squared.set(ini.get_float(1));
            }
        }
    }
}
