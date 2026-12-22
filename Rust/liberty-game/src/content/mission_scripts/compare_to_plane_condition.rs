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
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CompareToPlaneCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub object: RefCell<String>,
    pub plane_normal: Cell<Vector>,
    pub plane_offset: Cell<f32>,
    pub outside: Cell<bool>,
    pub object_id: Cell<ObjectId>,
}

impl CompareToPlaneCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            object: RefCell::new(String::new()),
            plane_normal: Cell::new(Vector::default()),
            plane_offset: Cell::new(0.0),
            outside: Cell::new(false),
            object_id: Cell::new(ObjectId::default()),
        });
        condition.set_object(String::new());
        condition.outside.set(false);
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

impl TriggerCondition for CompareToPlaneCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        if eq_ignore_case("inside", &ini.get_string(0)) {
            self.outside.set(false);
        } else if eq_ignore_case("outside", &ini.get_string(0)) {
            self.outside.set(true);
        }
        self.set_object(ini.get_string(1));
        let mut plane_normal = self.plane_normal.get();
        plane_normal.x = ini.get_float(2);
        plane_normal.y = ini.get_float(3);
        plane_normal.z = ini.get_float(4);
        self.plane_normal.set(plane_normal);
        self.plane_offset.set(ini.get_float(5));
    }
    fn test(&self, _message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        if !TriggerConditionBase::is_in_space(&mission) {
            return false;
        }
        if !self.object_id.get().is_valid() {
            let object = self.object();
            self.object_id.set(mission.find_ship_id(&object));
        }
        let mut location = Vector::default();
        let mut orientation = Matrix3::default();
        if self.object_id.get().is_valid()
            && SpaceObjects::get_location_orientation(
                self.object_id.get(),
                &mut location,
                &mut orientation,
            )
        {
            let distance = Vector::dot(self.plane_normal.get(), location) + self.plane_offset.get();
            return (distance < 0.0 && !self.outside.get())
                || (distance > 0.0 && self.outside.get());
        }
        false
    }
    fn activate(&self) {
        let object = self.object();
        self.object_id
            .set(self.base.mission().find_ship_id(&object));
    }
}
