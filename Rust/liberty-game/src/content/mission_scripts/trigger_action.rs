use crate::common::Costume;
use crate::common::CostumePart;
use crate::common::IdString;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::content::ControlledObject;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::RelativePlacement;
use crate::content::missions::Mission;
use crate::content::missions::MissionObjectiveBase;
use crate::server::bases::Gameflow;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TriggerActionBase {
    pub mission: Option<Weak<dyn MissionBase>>,
    pub trigger: Cell<IdString>,
}

impl TriggerActionBase {
    pub const COMM_DELAY: f32 = 0.5;
    pub const COMM_DELAY_PLAYER: f32 = 1.0;
    pub const NO_OBJECTIVES: &str = "no_ol";
    pub fn new(mission: Rc<dyn MissionBase>) -> Self {
        Self {
            mission: Some(Rc::downgrade(&mission)),
            trigger: Cell::new(IdString::new()),
        }
    }
    pub fn mission(&self) -> Rc<dyn MissionBase> {
        self.mission
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The action's mission is gone.")
    }
    pub fn read_comm_costume(ini: &mut IniReader, index: u32, costume: &mut Costume) {
        if !eq_ignore_case(&ini.get_string(index), "NO_HEAD") {
            costume.head =
                Gameflow::get_body_part(Some(&ini.get_string(index)), CostumePart::Head) as u32;
        } else {
            costume.head = 0;
        }
        costume.body =
            Gameflow::get_body_part(Some(&ini.get_string(index + 1)), CostumePart::Body) as u32;
        let mut value_index = index + 2;
        while !ini.is_empty(value_index) && costume.accessory_count() < Costume::MAX_ACCESSORIES {
            costume
                .add_accessory(Gameflow::get_accessory(Some(&ini.get_string(value_index))) as u32);
            value_index += 1;
        }
    }
    pub fn place_relative(
        mode: RelativePlacement,
        object_id: ObjectId,
        offset: Transform,
        angle: f32,
        result: &mut Transform,
    ) {
        const PLACE_DISTANCE: f32 = 2500.0;
        let mut position = Vector::default();
        let mut orientation = Matrix3::default();
        SpaceObjects::get_location_orientation(object_id, &mut position, &mut orientation);
        let mut rotation = Matrix3::identity();
        if angle >= 0.0 {
            rotation.set_y_rotation(angle * MathConstants::DEGREES_TO_RADIANS);
        }
        rotation = rotation * orientation;
        match mode {
            RelativePlacement::Point => {
                let mut direction = position - offset.translation;
                let inverse_length = (1.0
                    / ((direction.x * direction.x
                        + direction.y * direction.y
                        + direction.z * direction.z) as f64)
                        .sqrt()) as f32;
                direction.x *= inverse_length;
                direction.y *= inverse_length;
                direction.z *= inverse_length;
                result.translation = position
                    - direction
                        * ((PLACE_DISTANCE * PLACE_DISTANCE / direction.magnitude_squared()) as f64)
                            .sqrt() as f32;
            }
            RelativePlacement::Directional => {
                result.translation = position + offset.translation;
            }
            RelativePlacement::Relative => {
                result.translation = orientation * offset.translation + position;
            }
        }
        result.orientation = rotation;
    }
    pub fn read_orientation(ini: &mut IniReader, index: u32, transform: &mut Transform) -> bool {
        if ini.is_empty(index) {
            return false;
        }
        let z = ini.get_float(index + 3);
        let y = ini.get_float(index + 2);
        let x = ini.get_float(index + 1);
        let w = ini.get_float(index);
        let mut orientation = Quaternion::new(w, x, y, z);
        orientation.normalize();
        transform.orientation = Matrix3::from_quaternion(orientation);
        true
    }
    pub fn read_placement(
        ini: &mut IniReader,
        index: u32,
        transform: &mut Transform,
        has_orientation: &mut bool,
    ) -> bool {
        if ini.is_empty(index) {
            return false;
        }
        let z = ini.get_float(index + 2);
        let y = ini.get_float(index + 1);
        let x = ini.get_float(index);
        transform.translation = Vector::new(x, y, z);
        if Self::read_orientation(ini, index + 3, transform) {
            *has_orientation = true;
        }
        true
    }
    pub fn get_mission_object_name(mission: &Rc<dyn Mission>, object_id: ObjectId) -> String {
        if let Some(ship) = mission.find_ship(object_id) {
            return ship.controlled_object_base().nickname.clone();
        }
        if let Some(solar) = mission.find_solar_solar(object_id) {
            return solar.mission_solar_base().name.borrow().clone();
        }
        if let Some(loot) = mission.find_loot(object_id) {
            return loot.mission_loot_base().name.borrow().clone();
        }
        String::new()
    }
    pub fn read_reputation_value(
        ini: &mut IniReader,
        index: u32,
        mission: &Rc<dyn MissionBase>,
    ) -> f32 {
        if MissionObjectiveBase::starts_like_number(&ini.get_string(index)) {
            return ini.get_float(index);
        }
        mission.get_reputation_value(
            &NameLimits::cut(Some(&ini.get_string(index)), NameLimits::LONG_NAME)
                .unwrap_or_default(),
        )
    }
    pub fn add_solar_reputation(mission: &Rc<dyn Mission>, object_id: ObjectId) {
        if !object_id.is_valid() {
            return;
        }
        let mut r#type = ObjectType::None;
        SpaceObjects::get_type(object_id, &mut r#type);
        if r#type.is_solar() && mission.find_solar_solar(object_id).is_none() {
            let mut reputation = -1;
            SpaceObjects::get_solar_reputation(object_id, &mut reputation);
            mission.mission_base().vibe_groups.add_unique(&reputation);
        }
    }
}

pub trait TriggerAction: Any {
    fn trigger_action_base(&self) -> &TriggerActionBase;
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction>;
    fn destruct(&self) {
        trigger_action_destruct(self)
    }
    fn delete(&self) {
        self.destruct();
    }
    fn read(&self, ini: &mut IniReader);
    fn execute(&self);
    fn set_trigger(&self, id: IdString) {
        self.trigger_action_base().trigger.set(id);
    }
}

pub fn trigger_action_destruct<This: TriggerAction + ?Sized>(_this: &This) {}
