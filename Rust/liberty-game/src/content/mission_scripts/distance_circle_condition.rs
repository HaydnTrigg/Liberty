use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::server::ControllerMessage;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DistanceCircleCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub object: RefCell<String>,
    pub circle: RefCell<String>,
    pub circle_id: Cell<ObjectId>,
    pub last_position: Cell<Vector>,
    pub center: Cell<Vector>,
    pub normal: Cell<Vector>,
    pub radius: Cell<f32>,
    pub plane_offset: Cell<f32>,
}

impl DistanceCircleCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            object: RefCell::new(String::new()),
            circle: RefCell::new(String::new()),
            circle_id: Cell::new(ObjectId::default()),
            last_position: Cell::new(Vector::default()),
            center: Cell::new(Vector::default()),
            normal: Cell::new(Vector::default()),
            radius: Cell::new(0.0),
            plane_offset: Cell::new(0.0),
        })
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
    pub fn circle(&self) -> String {
        self.circle.borrow().clone()
    }
    pub fn set_circle(&self, value: String) {
        *self.circle.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for DistanceCircleCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_object(ini.get_string(0));
        self.set_circle(ini.get_string(1));
    }
    fn test(&self, _message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        let mut result = false;
        let ship = mission.find_ship_id(&self.object());
        if TriggerConditionBase::is_in_space(&mission) && ship.is_valid() {
            let mut location = Vector::default();
            let mut orientation = Matrix3::default();
            if SpaceObjects::get_location_orientation(ship, &mut location, &mut orientation) {
                let last_position = self.last_position.get();
                let normal = self.normal.get();
                let denominator = (location.x - last_position.x) * normal.x
                    + (location.y - last_position.y) * normal.y
                    + (location.z - last_position.z) * normal.z;
                if denominator != 0.0 {
                    let plane_distance = (location.x * normal.x
                        + location.y * normal.y
                        + location.z * normal.z
                        + self.plane_offset.get())
                        / denominator;
                    let mut direction = location - last_position;
                    direction.normalize();
                    if 0.0 < plane_distance
                        && plane_distance < 1.0
                        && Vector::dot(normal, direction) > 0.0
                        && (self.center.get() - location).magnitude() < self.radius.get()
                    {
                        result = true;
                    }
                }
                self.last_position.set(location);
            }
        }
        result
    }
    fn activate(&self) {
        let mut orientation = Matrix3::default();
        self.circle_id
            .set(ObjectId::from_nickname(Some(&self.circle())));
        let mut center = self.center.get();
        SpaceObjects::get_location_orientation(self.circle_id.get(), &mut center, &mut orientation);
        self.center.set(center);
        let mut normal = orientation * Vector::new(0.0, 0.0, -1.0);
        normal.normalize();
        self.normal.set(normal);
        self.plane_offset.set(-Vector::dot(normal, center));
        let mut radius = self.radius.get();
        SpaceObjects::get_radius(self.circle_id.get(), &mut radius, &mut center);
        self.radius.set(radius);
        self.center.set(center);
        let ship = self.base.mission().find_ship_id(&self.object());
        if ship.is_valid() {
            let mut last_position = self.last_position.get();
            SpaceObjects::get_location_orientation(ship, &mut last_position, &mut orientation);
            self.last_position.set(last_position);
        }
    }
}
