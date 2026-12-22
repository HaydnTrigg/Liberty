use crate::common::ArchetypeEquipment;
use crate::common::BaseId;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::EquipmentItemVector;
use crate::common::EquipmentValue;
use crate::common::EquipmentValueType;
use crate::common::GameObject;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::ScanList;
use crate::common::SpaceObject;
use crate::common::StrafeDirection;
use crate::common::TerminalType;
use crate::common::ai::BehaviorType;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct ReadOnlySpaceObjectBase;

impl ReadOnlySpaceObjectBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ReadOnlySpaceObject: Any {
    fn read_only_space_object_base(&self) -> &ReadOnlySpaceObjectBase;
    fn read_only_space_object_rc(&self) -> Rc<dyn ReadOnlySpaceObject>;
    fn get_position(&self) -> Vector;
    fn get_velocity(&self) -> Vector;
    fn get_angular_velocity(&self) -> Vector;
    fn get_orientation(&self) -> Matrix3;
    fn get_transform(&self) -> Transform;
    fn get_center_of_mass(&self) -> Vector;
    fn get_sub_object_center_of_mass(
        &self,
        sub_object_id: u16,
        center: &mut Vector,
    ) -> ObjectResult;
    fn get_instance(&self) -> Option<Rc<EngineInstance>>;
    fn get_id(&self) -> ObjectId;
    fn get_archetype_extents(&self, minimum: &mut Vector, maximum: &mut Vector) -> ObjectResult;
    fn get_physical_radius(&self, radius: &mut f32, center: &mut Vector) -> ObjectResult;
    fn get_mass(&self) -> f32;
    fn is_targetable(&self) -> bool;
    fn is_dying(&self) -> bool;
    fn get_status(&self, hit_points: &mut f32);
    fn get_status_max_hit_points(&self, hit_points: &mut f32, max_hit_points: &mut f32);
    fn get_shield_status(&self, health: &mut f32);
    fn get_shield_status_max_health(&self, health: &mut f32, max_health: &mut f32) -> ObjectResult;
    fn get_throttle(&self, throttle: &mut f32);
    fn get_axis_throttle(&self, throttle: &mut Vector) -> ObjectResult;
    fn get_nudge_vector(&self, nudge: &mut Vector) -> ObjectResult;
    fn get_strafe_direction(&self, direction: &mut StrafeDirection) -> ObjectResult;
    fn is_cruise_active(&self, active: &mut bool) -> ObjectResult;
    fn is_cruise_active_charging(&self, active: &mut bool, charging: &mut bool);
    fn are_thrusters_active(&self, active: &mut bool);
    fn get_attitude_towards(
        &self,
        attitude: &mut f32,
        other: Option<&Rc<dyn ReadOnlySpaceObject>>,
    ) -> ObjectResult;
    fn get_attitude_towards_symmetrical(
        &self,
        attitude: &mut f32,
        other: Option<&Rc<dyn ReadOnlySpaceObject>>,
        other_attitude: &mut f32,
    ) -> ObjectResult;
    fn get_target(&self, target: &mut Option<Rc<dyn SpaceObject>>) -> ObjectResult;
    fn get_subtarget(&self, sub_object_id: &mut u16);
    fn query_object_type(&self, r#type: &mut ObjectType) -> ObjectResult;
    fn get_base(&self, base: &mut BaseId);
    fn get_dock_target(&self, target: &mut BaseId);
    fn get_scanner_interference(&self) -> f32;
    fn enumerate_cargo(&self, enumerator: &Rc<dyn ReadOnlySpaceObjectCargoEnumerator>);
    fn get_formation_offset(&self, offset: &mut Vector);
    fn get_formation_leader(&self, leader: &mut Option<Rc<dyn SpaceObject>>);
    fn get_follow_offset(&self, offset: &mut Vector);
    fn get_follow_leader(&self, leader: &mut Option<Rc<dyn SpaceObject>>);
    fn is_player(&self) -> bool;
    fn get_hardpoint_orientation(
        &self,
        name: Option<&str>,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) -> ObjectResult;
    fn get_hardpoint(&self, name: Option<&str>, position: &mut Vector) -> ObjectResult {
        let mut orientation = Matrix3::default();
        self.get_hardpoint_orientation(name, position, &mut orientation)
    }
    fn has_dock_hardpoints(&self) -> bool;
    fn get_dock_hardpoints(
        &self,
        index: i32,
        r#type: &mut TerminalType,
        dock: &mut Transform,
        first_approach: &mut Transform,
        second_approach: &mut Transform,
        radius: &mut f32,
    );
    fn get_time_to_accelerate(
        &self,
        throttle: f32,
        start_speed: f32,
        end_speed: f32,
        thrust: MotionEstimateThrustEquipType,
    ) -> f32;
    fn get_distance_traveled(
        &self,
        throttle: f32,
        start_speed: f32,
        time: f32,
        thrust: MotionEstimateThrustEquipType,
    ) -> f32;
    fn get_projected_throttle(&self, speed: f32, thrust: MotionEstimateThrustEquipType) -> f32;
    fn get_speed(&self, throttle: f32, thrust: MotionEstimateThrustEquipType) -> f32;
    fn get_initial_speed_to_coast_distance(&self, distance: f32, cruise: bool) -> f32;
    fn get_time_to_accelerate_angularly(
        &self,
        throttle_x: f32,
        throttle_y: f32,
        start_speed: f32,
        end_speed: f32,
    ) -> f32;
    fn get_angular_distance_traveled_throttle_x_throttle_y(
        &self,
        throttle_x: f32,
        throttle_y: f32,
        start_speed: f32,
        time: f32,
    ) -> f32;
    fn get_angular_distance_traveled(&self, throttle_z: f32, start_speed: f32, time: f32) -> f32;
    fn get_angular_speed_xy(&self, throttle_x: f32, throttle_y: f32) -> f32;
    fn get_angular_speed_z(&self, throttle_z: f32) -> f32;
    fn get_projected_axis_throttle_xy(&self, speed: f32) -> f32;
    fn get_max_bank_angle(&self) -> f32;
    fn get_scanlist(
        &self,
        list: &mut Option<Rc<ScanList>>,
        types: ObjectTypeSet,
        all: bool,
    ) -> ObjectResult;
    fn get_target_lead_fire_position(&self, gun: u16, position: &mut Vector);
    fn is_pointing_at(&self, pointing: &mut bool, gun: u16, tolerance: f32);
    fn can_point_at(&self, can: &mut bool, gun: u16, position: Vector, tolerance: f32);
    fn find_equipment(&self, ids: &mut [u16], max_ids: u32, types: EquipType) -> ObjectResult;
    fn get_equipment_status(&self, status: &mut EquipStatus, id: u16) -> ObjectResult;
    fn get_equipment_value(
        &self,
        value: &mut EquipmentValue,
        id: u16,
        r#type: EquipmentValueType,
        time: f32,
    ) -> ObjectResult;
    fn scan_cargo(
        &self,
        scanner: &Rc<dyn SpaceObject>,
        cargo: &Rc<EquipmentItemVector>,
    ) -> ObjectResult;
    fn get_lane_direction(&self, transform: Transform, forward: &mut bool) -> ObjectResult;
    fn get_ring_side(&self, transform: Transform, side: &mut bool);
    fn traverse_rings(&self, ring: &mut ObjectId, forward: bool) -> ObjectResult;
    fn is_using_tradelane(&self, using_lane: &mut bool);
    fn get_lane_start(
        &self,
        lane: Option<&Rc<dyn ReadOnlySpaceObject>>,
        start: &mut Option<Rc<dyn ReadOnlySpaceObject>>,
        position: &mut Vector,
        direction: &mut Vector,
    ) -> ObjectResult;
    fn generate_follow_offset(
        &self,
        leader: Option<&Rc<dyn ReadOnlySpaceObject>>,
        offset: &mut Transform,
    ) -> bool;
    fn get_atmosphere_range(&self, range: &mut f32);
    fn get_toughness(&self) -> i32;
    fn get_behavior_id(&self) -> BehaviorType;
    fn get_formation_followers(
        &self,
        followers: &mut [Option<Rc<dyn SpaceObject>>],
        max_followers: u32,
    ) -> i32;
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>>;
    fn required_common_object(&self) -> Rc<dyn GameObject> {
        self.get_common_object()
            .unwrap_or_else(|| panic!("The space object is linked to no game object."))
    }
    fn as_space_object(&self) -> Option<Rc<dyn SpaceObject>>;
}

#[derive(Default)]
pub struct ReadOnlySpaceObjectCargoEnumeratorBase;

impl ReadOnlySpaceObjectCargoEnumeratorBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ReadOnlySpaceObjectCargoEnumerator: Any {
    fn read_only_space_object_cargo_enumerator_base(
        &self,
    ) -> &ReadOnlySpaceObjectCargoEnumeratorBase;
    fn read_only_space_object_cargo_enumerator_rc(
        &self,
    ) -> Rc<dyn ReadOnlySpaceObjectCargoEnumerator>;
    fn cargo(&self, id: u16, archetype: &Rc<dyn ArchetypeEquipment>, count: u32) -> bool;
}
