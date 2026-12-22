use crate::common::IdString;
use crate::common::NicknameId;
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
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DistanceToPositionLabelCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub position: Cell<Vector>,
    pub label: Cell<IdString>,
    pub distance_squared: Cell<f32>,
    pub inside: Cell<bool>,
    pub any_ship: Cell<bool>,
    pub time_left: Cell<f32>,
    pub duration: Cell<f32>,
}

impl DistanceToPositionLabelCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            position: Cell::new(Vector::default()),
            label: Cell::new(IdString::new()),
            distance_squared: Cell::new(0.0),
            inside: Cell::new(false),
            any_ship: Cell::new(false),
            time_left: Cell::new(0.0),
            duration: Cell::new(0.0),
        });
        let mut label = condition.label.get();
        label.id = 0;
        condition.label.set(label);
        condition
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn test_any(&self, time: f32) -> bool {
        let mission = self.base.mission();
        let mut node = mission
            .mission_base()
            .label_objects
            .first(self.label.get().id);
        while let Some(current) = node {
            let mut location = Vector::default();
            let mut orientation = Matrix3::default();
            if SpaceObjects::get_location_orientation(
                current.value(),
                &mut location,
                &mut orientation,
            ) {
                let distance =
                    TriggerConditionBase::squared_distance(location, self.position.get());
                if (self.inside.get() && distance < self.distance_squared.get())
                    || (!self.inside.get() && distance > self.distance_squared.get())
                {
                    self.time_left.set(self.time_left.get() - time);
                    if self.time_left.get() <= 0.0 {
                        return true;
                    }
                } else {
                    self.time_left.set(self.duration.get());
                }
            }
            node = current.next();
        }
        false
    }
    pub fn test_all(&self, time: f32) -> bool {
        let mission = self.base.mission();
        let mut count = 0;
        let mut node = mission
            .mission_base()
            .label_objects
            .first(self.label.get().id);
        while let Some(current) = node {
            let mut location = Vector::default();
            let mut orientation = Matrix3::default();
            if SpaceObjects::get_location_orientation(
                current.value(),
                &mut location,
                &mut orientation,
            ) {
                let distance =
                    TriggerConditionBase::squared_distance(location, self.position.get());
                if (self.inside.get() && distance < self.distance_squared.get())
                    || (!self.inside.get() && distance > self.distance_squared.get())
                {
                    count += 1;
                }
            }
            node = current.next();
        }
        if count
            == mission
                .mission_base()
                .label_objects
                .count(self.label.get().id)
        {
            self.time_left.set(self.time_left.get() - time);
            return self.time_left.get() <= 0.0;
        }
        self.time_left.set(self.duration.get());
        false
    }
}

impl TriggerCondition for DistanceToPositionLabelCondition {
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
        self.any_ship.set(eq_ignore_case(&ini.get_string(1), "any"));
        let mut label = self.label.get();
        label.id = NicknameId::create(Some(&ini.get_string(2)));
        self.label.set(label);
        let mut position = self.position.get();
        position.x = ini.get_float(3);
        position.y = ini.get_float(4);
        position.z = ini.get_float(5);
        self.position.set(position);
        self.distance_squared.set(ini.get_float(6));
        if self
            .distance_squared
            .get()
            .partial_cmp(&0.0)
            .is_none_or(Ordering::is_gt)
        {
            self.distance_squared
                .set(self.distance_squared.get() * self.distance_squared.get());
        }
        if !ini.is_empty(7) && ini.get_float(7) >= 0.0 {
            self.duration.set(ini.get_float(7));
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(heartbeat) = message.and_then(message_as::<HeartbeatMessage>) else {
            return false;
        };
        if !TriggerConditionBase::is_in_space(&self.base.mission()) {
            return false;
        }
        let time = heartbeat.seconds;
        if self.any_ship.get() {
            self.test_any(time)
        } else {
            self.test_all(time)
        }
    }
    fn activate(&self) {
        self.time_left.set(self.duration.get());
    }
    fn save(&self, file: &mut String) {
        write_line(
            file,
            &format!("Cnd_DistVecLbl = {}", format_f6(self.time_left.get())),
        );
    }
    fn load(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("Cnd_DistVecLbl") {
                self.time_left.set(ini.get_float(0));
            }
        }
    }
}
