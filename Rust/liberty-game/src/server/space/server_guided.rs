use crate::common::Archetype;
use crate::common::ArchetypeMotorData;
use crate::common::ArchetypeMunition;
use crate::common::ArchetypeMunitionSeekerType;
use crate::common::ArchetypeRoot;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::CommonObjectLink;
use crate::common::DamageCause;
use crate::common::DamageList;
use crate::common::DockCancelReason;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::EquipmentItemVector;
use crate::common::EquipmentValue;
use crate::common::EquipmentValueType;
use crate::common::EquippedObjectBase;
use crate::common::GameMode;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::Guided;
use crate::common::Hierarchy;
use crate::common::ICommonObjectLink;
use crate::common::IRequestCallback;
use crate::common::IWatchable;
use crate::common::LinkedSpaceObject;
use crate::common::LinkedSpaceObjectBase;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::Munition;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemControllerState;
use crate::common::PhysicsSystemIController;
use crate::common::PhysicsSystemIPhantomCallback;
use crate::common::PhysicsSystemPhantom;
use crate::common::PhysicsSystemPhantomParameters;
use crate::common::Projectile;
use crate::common::ReadOnlySpaceObject;
use crate::common::ReadOnlySpaceObjectBase;
use crate::common::ReadOnlySpaceObjectCargoEnumerator;
use crate::common::ScanList;
use crate::common::SimpleObjectBase;
use crate::common::SpaceObject;
use crate::common::SpaceObjectBase;
use crate::common::StrafeDirection;
use crate::common::SubObjectIds;
use crate::common::SystemId;
use crate::common::TerminalType;
use crate::common::UpdateLevel;
use crate::common::WatchableState;
use crate::common::ai::BehaviorType;
use crate::server::DestroyType;
use crate::server::MunitionCollisionInfo;
use crate::server::space::DamageHit;
use crate::server::space::ExplosionDamageEvent;
use crate::server::space::MunitionImpact;
use crate::server::space::ObjectCollision;
use crate::server::space::ServerMunition;
use crate::server::space::ServerMunitionBase;
use crate::server::space::ServerObject;
use crate::server::space::ServerObjectBase;
use crate::server::space::ServerProjectile;
use crate::server::space::ServerProjectileBase;
use crate::server::space::ShipRequest;
use crate::server::space::same_space_object;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::IPhysicsControllerUser;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerGuided {
    pub this: Weak<Self>,
    pub base: ServerMunitionBase,
    pub phantom: RefCell<Option<Rc<PhysicsSystemPhantom>>>,
    pub triggered: Cell<bool>,
    pub killer: Cell<ObjectId>,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl ServerGuided {
    pub const GUIDED_TURN_RATE: f32 = 3.0;
    pub fn new() -> Rc<Self> {
        crate::server::space::link_owner(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerMunitionBase::new(),
            phantom: RefCell::new(None),
            triggered: Cell::new(false),
            killer: Cell::new(ObjectId::default()),
            controller_state: PhysicsSystemControllerState::new(),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn common_guided(&self) -> Rc<Guided> {
        (self.common_simple_object() as Rc<dyn Any>)
            .downcast::<Guided>()
            .expect("Unable to cast the object to a guided munition.")
    }
    pub fn get_target_position(&self, position: &mut Vector) {
        let guided = self.common_guided();
        if let Some(target) = guided.get_target() {
            let equipped_object =
                EquippedObjectBase::cast_game_object(target.get_common_object().as_ref());
            let found = match equipped_object {
                Some(equipped_object) => {
                    guided.sub_target.get() != SubObjectIds::NONE
                        && equipped_object
                            .get_sub_object_center_of_mass(guided.sub_target.get(), position)
                }
                None => false,
            };
            if !found {
                *position = target.get_center_of_mass();
            }
        }
    }
    pub fn get_target_velocity(&self, velocity: &mut Vector) {
        let guided = self.common_guided();
        if let Some(target) = guided.get_target() {
            let equipped_object =
                EquippedObjectBase::cast_game_object(target.get_common_object().as_ref());
            let found = match equipped_object {
                Some(equipped_object) => {
                    guided.sub_target.get() != SubObjectIds::NONE
                        && equipped_object
                            .get_sub_object_velocity(guided.sub_target.get(), velocity)
                }
                None => false,
            };
            if !found {
                *velocity = target.get_velocity();
            }
        }
    }
    pub fn start(&self) {
        let controller: Rc<dyn PhysicsSystemIController> = self.rc();
        let simple: Rc<dyn GameObject> = self.common_simple_object();
        <dyn PhysicsSystemIController>::register(&controller, &simple);

        let detonation_distance_squared = ServerGuided::munition_archetype(&simple)
            .detonation_distance_squared
            .get();
        if detonation_distance_squared > 0.0 {
            let parameters = PhysicsSystemPhantomParameters::new();
            parameters.system.set(self.required_system().get_id());
            parameters
                .collision_group
                .set(PhysicsSystem::get_collision_group(&simple));
            parameters.position.set(self.get_position());
            *parameters.callback.borrow_mut() =
                Some(self.rc() as Rc<dyn PhysicsSystemIPhantomCallback>);
            parameters.full_collision.set(true);
            let mut phantom = self.phantom.borrow().clone();
            PhysicsSystem::create_phantom(
                &parameters,
                detonation_distance_squared.sqrt(),
                &mut phantom,
            );
            *self.phantom.borrow_mut() = phantom.clone();
            PhysicsSystem::attach_phantom(self.common_simple_object(), phantom.as_ref());
        }
    }
    pub fn steer(&self, position: Vector, velocity: Vector) {
        let simple: Rc<dyn GameObject> = self.common_simple_object();
        let offset = position - self.get_position();
        let relative = velocity - self.get_velocity();
        if Vector::dot(relative, offset) < 0.0 {
            let axis = Vector::cross(offset, relative);
            let distance_squared = offset.magnitude_squared();
            if distance_squared >= 0.0001 {
                let mut rate = axis
                    * ((1.0 / f64::from(distance_squared)) as f32)
                    * ServerGuided::GUIDED_TURN_RATE;
                let max_rate = ServerGuided::munition_archetype(&simple)
                    .max_angular_velocity
                    .get();
                if rate.magnitude() > max_rate {
                    rate.normalize();
                    rate *= max_rate;
                }

                let spin = -PhysicsSystem::get_local_angular_velocity(&simple);
                let rotation = self.common_simple_object().get_orientation().transpose();
                PhysicsSystem::add_to_local_angular_velocity(&simple, spin + rotation * rate);
            }
        }

        let current = self.get_velocity();
        let forward = -self.get_orientation().get_k();
        if f64::from(Vector::dot(forward, current)) > 0.0 {
            let speed = current.magnitude_squared().sqrt();
            let forward_axis = self.get_orientation().get_k();
            PhysicsSystem::add_to_velocity(&simple, -forward_axis * speed + -current);
        }
    }
    pub fn munition_archetype(object: &Rc<dyn GameObject>) -> Rc<ArchetypeMunition> {
        (object.get_archetype() as Rc<dyn Any>)
            .downcast::<ArchetypeMunition>()
            .expect("Unable to cast the archetype to a munition.")
    }
    pub fn motor_on(guided: &Rc<Guided>) -> (bool, Option<Rc<ArchetypeMotorData>>) {
        let motor = guided.get_motor();
        let on = match &motor {
            Some(motor) => {
                guided.age.get() >= motor.delay.get()
                    && motor.lifetime.get() + motor.delay.get() >= guided.age.get()
            }
            None => false,
        };
        (on, motor)
    }
}

impl ReadOnlySpaceObject for ServerGuided {
    fn read_only_space_object_base(&self) -> &ReadOnlySpaceObjectBase {
        &self.base.base.base.base.base.base
    }
    fn read_only_space_object_rc(&self) -> Rc<dyn ReadOnlySpaceObject> {
        self.rc()
    }
    fn as_space_object(&self) -> Option<Rc<dyn crate::common::SpaceObject>> {
        Some(self.rc())
    }
    fn get_position(&self) -> Vector {
        crate::common::linked_space_object_get_position(self)
    }
    fn get_velocity(&self) -> Vector {
        crate::common::linked_space_object_get_velocity(self)
    }
    fn get_angular_velocity(&self) -> Vector {
        crate::common::linked_space_object_get_angular_velocity(self)
    }
    fn get_orientation(&self) -> Matrix3 {
        crate::common::linked_space_object_get_orientation(self)
    }
    fn get_transform(&self) -> Transform {
        crate::common::linked_space_object_get_transform(self)
    }
    fn get_center_of_mass(&self) -> Vector {
        crate::common::linked_space_object_get_center_of_mass(self)
    }
    fn get_sub_object_center_of_mass(
        &self,
        sub_object_id: u16,
        center: &mut Vector,
    ) -> ObjectResult {
        crate::common::linked_space_object_get_sub_object_center_of_mass(
            self,
            sub_object_id,
            center,
        )
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        crate::common::linked_space_object_get_instance(self)
    }
    fn get_id(&self) -> ObjectId {
        crate::common::linked_space_object_get_id(self)
    }
    fn get_archetype_extents(&self, minimum: &mut Vector, maximum: &mut Vector) -> ObjectResult {
        crate::common::linked_space_object_get_archetype_extents(self, minimum, maximum)
    }
    fn get_physical_radius(&self, radius: &mut f32, center: &mut Vector) -> ObjectResult {
        crate::common::linked_space_object_get_physical_radius(self, radius, center)
    }
    fn get_mass(&self) -> f32 {
        crate::common::linked_space_object_get_mass(self)
    }
    fn is_targetable(&self) -> bool {
        crate::common::linked_space_object_is_targetable(self)
    }
    fn is_dying(&self) -> bool {
        crate::common::linked_space_object_is_dying(self)
    }
    fn get_status(&self, hit_points: &mut f32) {
        crate::common::linked_space_object_get_status(self, hit_points)
    }
    fn get_status_max_hit_points(&self, hit_points: &mut f32, max_hit_points: &mut f32) {
        crate::common::linked_space_object_get_status_max_hit_points(
            self,
            hit_points,
            max_hit_points,
        )
    }
    fn get_shield_status(&self, health: &mut f32) {
        crate::common::linked_space_object_get_shield_status(self, health)
    }
    fn get_shield_status_max_health(&self, health: &mut f32, max_health: &mut f32) -> ObjectResult {
        crate::common::linked_space_object_get_shield_status_max_health(self, health, max_health)
    }
    fn get_throttle(&self, throttle: &mut f32) {
        crate::common::linked_space_object_get_throttle(self, throttle)
    }
    fn get_axis_throttle(&self, throttle: &mut Vector) -> ObjectResult {
        crate::common::linked_space_object_get_axis_throttle(self, throttle)
    }
    fn get_nudge_vector(&self, nudge: &mut Vector) -> ObjectResult {
        crate::common::linked_space_object_get_nudge_vector(self, nudge)
    }
    fn get_strafe_direction(&self, direction: &mut StrafeDirection) -> ObjectResult {
        crate::common::linked_space_object_get_strafe_direction(self, direction)
    }
    fn is_cruise_active(&self, active: &mut bool) -> ObjectResult {
        crate::common::linked_space_object_is_cruise_active(self, active)
    }
    fn is_cruise_active_charging(&self, active: &mut bool, charging: &mut bool) {
        crate::common::linked_space_object_is_cruise_active_charging(self, active, charging)
    }
    fn are_thrusters_active(&self, active: &mut bool) {
        crate::common::linked_space_object_are_thrusters_active(self, active)
    }
    fn get_attitude_towards(
        &self,
        attitude: &mut f32,
        other: Option<&Rc<dyn ReadOnlySpaceObject>>,
    ) -> ObjectResult {
        crate::common::linked_space_object_get_attitude_towards(self, attitude, other)
    }
    fn get_attitude_towards_symmetrical(
        &self,
        attitude: &mut f32,
        other: Option<&Rc<dyn ReadOnlySpaceObject>>,
        other_attitude: &mut f32,
    ) -> ObjectResult {
        crate::common::linked_space_object_get_attitude_towards_symmetrical(
            self,
            attitude,
            other,
            other_attitude,
        )
    }
    fn get_target(&self, target: &mut Option<Rc<dyn SpaceObject>>) -> ObjectResult {
        crate::common::linked_space_object_get_target(self, target)
    }
    fn get_subtarget(&self, sub_object_id: &mut u16) {
        crate::common::linked_space_object_get_subtarget(self, sub_object_id)
    }
    fn query_object_type(&self, r#type: &mut ObjectType) -> ObjectResult {
        crate::common::linked_space_object_query_object_type(self, r#type)
    }
    fn get_base(&self, base: &mut BaseId) {
        crate::common::linked_space_object_get_base(self, base)
    }
    fn get_dock_target(&self, target: &mut BaseId) {
        crate::common::linked_space_object_get_dock_target(self, target)
    }
    fn get_scanner_interference(&self) -> f32 {
        crate::common::linked_space_object_get_scanner_interference(self)
    }
    fn enumerate_cargo(&self, enumerator: &Rc<dyn ReadOnlySpaceObjectCargoEnumerator>) {
        crate::common::linked_space_object_enumerate_cargo(self, enumerator)
    }
    fn get_formation_offset(&self, offset: &mut Vector) {
        crate::common::linked_space_object_get_formation_offset(self, offset)
    }
    fn get_formation_leader(&self, leader: &mut Option<Rc<dyn SpaceObject>>) {
        crate::common::linked_space_object_get_formation_leader(self, leader)
    }
    fn get_follow_offset(&self, offset: &mut Vector) {
        crate::common::linked_space_object_get_follow_offset(self, offset)
    }
    fn get_follow_leader(&self, leader: &mut Option<Rc<dyn SpaceObject>>) {
        crate::common::linked_space_object_get_follow_leader(self, leader)
    }
    fn is_player(&self) -> bool {
        crate::common::linked_space_object_is_player(self)
    }
    fn get_hardpoint_orientation(
        &self,
        name: Option<&str>,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) -> ObjectResult {
        crate::common::linked_space_object_get_hardpoint_orientation(
            self,
            name,
            position,
            orientation,
        )
    }
    fn has_dock_hardpoints(&self) -> bool {
        crate::common::linked_space_object_has_dock_hardpoints(self)
    }
    fn get_dock_hardpoints(
        &self,
        index: i32,
        r#type: &mut TerminalType,
        dock: &mut Transform,
        first_approach: &mut Transform,
        second_approach: &mut Transform,
        radius: &mut f32,
    ) {
        crate::common::linked_space_object_get_dock_hardpoints(
            self,
            index,
            r#type,
            dock,
            first_approach,
            second_approach,
            radius,
        )
    }
    fn get_time_to_accelerate(
        &self,
        throttle: f32,
        start_speed: f32,
        end_speed: f32,
        thrust: MotionEstimateThrustEquipType,
    ) -> f32 {
        crate::common::linked_space_object_get_time_to_accelerate(
            self,
            throttle,
            start_speed,
            end_speed,
            thrust,
        )
    }
    fn get_distance_traveled(
        &self,
        throttle: f32,
        start_speed: f32,
        time: f32,
        thrust: MotionEstimateThrustEquipType,
    ) -> f32 {
        crate::common::linked_space_object_get_distance_traveled(
            self,
            throttle,
            start_speed,
            time,
            thrust,
        )
    }
    fn get_projected_throttle(&self, speed: f32, thrust: MotionEstimateThrustEquipType) -> f32 {
        crate::common::linked_space_object_get_projected_throttle(self, speed, thrust)
    }
    fn get_speed(&self, throttle: f32, thrust: MotionEstimateThrustEquipType) -> f32 {
        crate::common::linked_space_object_get_speed(self, throttle, thrust)
    }
    fn get_initial_speed_to_coast_distance(&self, distance: f32, cruise: bool) -> f32 {
        crate::common::linked_space_object_get_initial_speed_to_coast_distance(
            self, distance, cruise,
        )
    }
    fn get_time_to_accelerate_angularly(
        &self,
        throttle_x: f32,
        throttle_y: f32,
        start_speed: f32,
        end_speed: f32,
    ) -> f32 {
        crate::common::linked_space_object_get_time_to_accelerate_angularly(
            self,
            throttle_x,
            throttle_y,
            start_speed,
            end_speed,
        )
    }
    fn get_angular_distance_traveled_throttle_x_throttle_y(
        &self,
        throttle_x: f32,
        throttle_y: f32,
        start_speed: f32,
        time: f32,
    ) -> f32 {
        crate::common::linked_space_object_get_angular_distance_traveled_throttle_x_throttle_y(
            self,
            throttle_x,
            throttle_y,
            start_speed,
            time,
        )
    }
    fn get_angular_distance_traveled(&self, throttle_z: f32, start_speed: f32, time: f32) -> f32 {
        crate::common::linked_space_object_get_angular_distance_traveled(
            self,
            throttle_z,
            start_speed,
            time,
        )
    }
    fn get_angular_speed_xy(&self, throttle_x: f32, throttle_y: f32) -> f32 {
        crate::common::linked_space_object_get_angular_speed_xy(self, throttle_x, throttle_y)
    }
    fn get_angular_speed_z(&self, throttle_z: f32) -> f32 {
        crate::common::linked_space_object_get_angular_speed_z(self, throttle_z)
    }
    fn get_projected_axis_throttle_xy(&self, speed: f32) -> f32 {
        crate::common::linked_space_object_get_projected_axis_throttle_xy(self, speed)
    }
    fn get_max_bank_angle(&self) -> f32 {
        crate::common::linked_space_object_get_max_bank_angle(self)
    }
    fn get_scanlist(
        &self,
        list: &mut Option<Rc<ScanList>>,
        types: ObjectTypeSet,
        all: bool,
    ) -> ObjectResult {
        crate::common::linked_space_object_get_scanlist(self, list, types, all)
    }
    fn get_target_lead_fire_position(&self, gun: u16, position: &mut Vector) {
        crate::common::linked_space_object_get_target_lead_fire_position(self, gun, position)
    }
    fn is_pointing_at(&self, pointing: &mut bool, gun: u16, tolerance: f32) {
        crate::common::linked_space_object_is_pointing_at(self, pointing, gun, tolerance)
    }
    fn can_point_at(&self, can: &mut bool, gun: u16, position: Vector, tolerance: f32) {
        crate::common::linked_space_object_can_point_at(self, can, gun, position, tolerance)
    }
    fn find_equipment(&self, ids: &mut [u16], max_ids: u32, types: EquipType) -> ObjectResult {
        crate::common::linked_space_object_find_equipment(self, ids, max_ids, types)
    }
    fn get_equipment_status(&self, status: &mut EquipStatus, id: u16) -> ObjectResult {
        crate::common::linked_space_object_get_equipment_status(self, status, id)
    }
    fn get_equipment_value(
        &self,
        value: &mut EquipmentValue,
        id: u16,
        r#type: EquipmentValueType,
        time: f32,
    ) -> ObjectResult {
        crate::common::linked_space_object_get_equipment_value(self, value, id, r#type, time)
    }
    fn scan_cargo(
        &self,
        scanner: &Rc<dyn SpaceObject>,
        cargo: &Rc<EquipmentItemVector>,
    ) -> ObjectResult {
        crate::common::linked_space_object_scan_cargo(self, scanner, cargo)
    }
    fn get_lane_direction(&self, transform: Transform, forward: &mut bool) -> ObjectResult {
        crate::common::linked_space_object_get_lane_direction(self, transform, forward)
    }
    fn get_ring_side(&self, transform: Transform, side: &mut bool) {
        crate::common::linked_space_object_get_ring_side(self, transform, side)
    }
    fn traverse_rings(&self, ring: &mut ObjectId, forward: bool) -> ObjectResult {
        crate::common::linked_space_object_traverse_rings(self, ring, forward)
    }
    fn is_using_tradelane(&self, using_lane: &mut bool) {
        crate::common::linked_space_object_is_using_tradelane(self, using_lane)
    }
    fn get_lane_start(
        &self,
        lane: Option<&Rc<dyn ReadOnlySpaceObject>>,
        start: &mut Option<Rc<dyn ReadOnlySpaceObject>>,
        position: &mut Vector,
        direction: &mut Vector,
    ) -> ObjectResult {
        crate::common::linked_space_object_get_lane_start(self, lane, start, position, direction)
    }
    fn generate_follow_offset(
        &self,
        leader: Option<&Rc<dyn ReadOnlySpaceObject>>,
        offset: &mut Transform,
    ) -> bool {
        crate::common::linked_space_object_generate_follow_offset(self, leader, offset)
    }
    fn get_atmosphere_range(&self, range: &mut f32) {
        crate::common::linked_space_object_get_atmosphere_range(self, range)
    }
    fn get_toughness(&self) -> i32 {
        crate::common::linked_space_object_get_toughness(self)
    }
    fn get_behavior_id(&self) -> BehaviorType {
        crate::common::linked_space_object_get_behavior_id(self)
    }
    fn get_formation_followers(
        &self,
        followers: &mut [Option<Rc<dyn SpaceObject>>],
        max_followers: u32,
    ) -> i32 {
        crate::common::linked_space_object_get_formation_followers(self, followers, max_followers)
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        crate::common::linked_space_object_get_common_object(self)
    }
}

impl SpaceObject for ServerGuided {
    fn space_object_base(&self) -> &SpaceObjectBase {
        &self.base.base.base.base.base
    }
    fn space_object_rc(&self) -> Rc<dyn SpaceObject> {
        self.rc()
    }
    fn set_throttle(&self, throttle: f32) {
        crate::server::space::server_object_set_throttle(self, throttle)
    }
    fn set_axis_throttle(&self, throttle: Vector) {
        crate::server::space::server_object_set_axis_throttle(self, throttle)
    }
    fn set_nudge_vector(&self, nudge: Vector) {
        crate::server::space::server_object_set_nudge_vector(self, nudge)
    }
    fn set_strafe_direction(&self, direction: StrafeDirection) {
        crate::server::space::server_object_set_strafe_direction(self, direction)
    }
    fn set_formation_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        crate::server::space::server_object_set_formation_leader(self, leader)
    }
    fn set_formation_offset(&self, offset: Vector) {
        crate::server::space::server_object_set_formation_offset(self, offset)
    }
    fn add_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::server::space::server_object_add_formation_follower(self, follower)
    }
    fn remove_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::server::space::server_object_emove_formation_follower(self, follower)
    }
    fn get_formation_follower_count(&self) -> i32 {
        crate::server::space::server_object_get_formation_follower_count(self)
    }
    fn set_follow_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        crate::server::space::server_object_set_follow_leader(self, leader)
    }
    fn set_follow_offset(&self, offset: Vector) {
        crate::server::space::server_object_set_follow_offset(self, offset)
    }
    fn add_follow_follower(&self, follower: &Rc<dyn SpaceObject>) {
        crate::server::space::server_object_add_follow_follower(self, follower)
    }
    fn remove_follow_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::server::space::server_object_emove_follow_follower(self, follower)
    }
    fn fire_weapons(&self, guns: &[u16], count: u32, target: Option<Vector>, client: ClientId) {
        crate::server::space::server_object_fire_weapons(self, guns, count, target, client)
    }
    fn jettison_cargo(&self, id: u16, count: u32, client: ClientId) {
        crate::server::space::server_object_jettison_cargo(self, id, count, client)
    }
    fn tractor_objects(&self, tractor: u16, objects: &[Rc<dyn SpaceObject>], client: ClientId) {
        crate::server::space::server_object_tractor_objects(self, tractor, objects, client)
    }
    fn tractor_single(
        &self,
        tractor: u16,
        object: Option<&Rc<dyn SpaceObject>>,
        client: ClientId,
    ) -> ObjectResult {
        crate::server::space::server_object_tractor_single(self, tractor, object, client)
    }
    fn set_gun_target(
        &self,
        gun: u16,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    ) {
        crate::server::space::server_object_set_gun_target(self, gun, target, sub_object_id, client)
    }
    fn set_target(
        &self,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    ) {
        let mut client = client;
        if client == ClientId::local() {
            client = ClientId::none();
        }

        let guided = self.common_guided();
        if guided.munition_archetype().seeker.get() == ArchetypeMunitionSeekerType::None {
            return;
        }

        let mut changed = false;
        if (!GameMode::is_single_player() || client == ClientId::none())
            && (!same_space_object(guided.get_target().as_ref(), target)
                || guided.sub_target.get() != sub_object_id)
        {
            changed = true;
            guided.target.copy_from(target);
            guided.sub_target.set(sub_object_id);
        }

        if client != ClientId::none() || changed {
            self.required_system().set_gun_target(
                self.get_id(),
                SubObjectIds::NONE,
                target,
                sub_object_id,
                client,
            );
        }
    }
    fn toggle_item(&self, id: u16, activate: bool, client: ClientId) {
        crate::server::space::server_object_toggle_item(self, id, activate, client)
    }
    fn toggle_cruise(&self, activate: bool, disrupted: bool, client: ClientId) {
        crate::server::space::server_object_toggle_cruise(self, activate, disrupted, client)
    }
    fn toggle_thrusters(&self, activate: bool, client: ClientId) {
        crate::server::space::server_object_toggle_thrusters(self, activate, client)
    }
    fn use_item(&self, id: u16, count: u32, client: ClientId) -> ObjectResult {
        crate::server::space::server_object_use_item(self, id, count, client)
    }
    fn request_event(
        &self,
        r#type: ShipRequest,
        target: ObjectId,
        next_ring: ObjectId,
        no_timeout: bool,
        callback: Option<Rc<dyn IRequestCallback>>,
    ) {
        crate::server::space::server_object_equest_event(
            self, r#type, target, next_ring, no_timeout, callback,
        )
    }
    fn request_cancel(&self, r#type: ShipRequest, target: ObjectId) {
        crate::server::space::server_object_equest_cancel(self, r#type, target)
    }
    fn go_tradelane(
        &self,
        entrance: Option<&Rc<dyn ReadOnlySpaceObject>>,
        exit: Option<&Rc<dyn ReadOnlySpaceObject>>,
        instant: bool,
    ) -> ObjectResult {
        crate::server::space::server_object_go_tradelane(self, entrance, exit, instant)
    }
    fn stop_tradelane(&self) {
        crate::server::space::server_object_stop_tradelane(self)
    }
    fn request_dock_cancel(&self, reason: DockCancelReason) {
        crate::server::space::server_object_equest_dock_cancel(self, reason)
    }
    fn report_launch_complete(&self, from: ObjectId) {
        crate::server::space::server_object_eport_launch_complete(self, from)
    }
    fn report_jump_in_complete(&self, system_id: SystemId) {
        crate::server::space::server_object_eport_jump_in_complete(self, system_id)
    }
}

impl LinkedSpaceObject for ServerGuided {
    fn linked_space_object_base(&self) -> &LinkedSpaceObjectBase {
        &self.base.base.base.base
    }
    fn linked_space_object_rc(&self) -> Rc<dyn LinkedSpaceObject> {
        self.rc()
    }
    fn destruct_default(&self) {
        crate::server::space::server_object_kill(self);
        let phantom = self.phantom.borrow_mut().take();
        PhysicsSystem::destroy_phantom(phantom.as_ref());
        self.controller_state.delete();
        crate::server::space::server_object_destruct_default(self);
    }
    fn wrapper_of<'a>(
        &self,
        common: &'a Rc<dyn GameObject>,
    ) -> &'a std::cell::RefCell<Option<std::rc::Weak<dyn LinkedSpaceObject>>> {
        crate::server::space::server_object_wrapper_of(self, common)
    }
}

impl ServerObject for ServerGuided {
    fn server_object_base(&self) -> &ServerObjectBase {
        &self.base.base.base
    }
    fn server_object_rc(&self) -> Rc<dyn ServerObject> {
        self.rc()
    }
    fn create_common_object(&self, archetype: &Rc<dyn ArchetypeRoot>) {
        self.linked_space_object_base()
            .link
            .set_common_object(Some(GameObjectBase::alloc(GameObjectClass::Guided)));
        let simple = self.common_simple_object();
        archetype.create_instance(Some(&(simple.clone() as Rc<dyn IInstanceHandler>)));
        let instance = simple.engine_object_base().instance.borrow().clone();
        if let Some(instance) = instance {
            instance.update_joints();
        }
        simple.open(archetype.clone());
    }
    fn link_common_object(&self, id: ObjectId) {
        self.linked_space_object_base()
            .link
            .set_common_object(GameObjectBase::find(id, GameObjectClass::Guided));
    }
    fn object_destroyed(&self, r#type: DestroyType, killer: ObjectId) -> bool {
        crate::server::space::server_object_object_destroyed(self, r#type, killer);

        let archetype = self.common_simple_object().get_archetype();
        let explosion_archetype = archetype.archetype_root_base().explosion_archetype.get();
        if r#type == DestroyType::Fuse
            && self
                .required_system()
                .find_types(killer, ObjectTypeSet::create(&[ObjectType::Countermeasure]))
                .is_none()
            && !explosion_archetype.is_empty()
        {
            let explosion = Archetype::get_explosion(explosion_archetype);
            if ServerObjectBase::is_damaging_explosion(explosion.as_ref()) {
                let simple: Rc<dyn GameObject> = self.common_simple_object();
                let event = ExplosionDamageEvent::new_explosion(
                    explosion.expect("A damaging explosion exists."),
                );
                event.source_id.set(self.get_id());
                event.attacker_id.set(self.common_guided().get_owner());
                event.cause.set(
                    if ServerGuided::munition_archetype(&simple)
                        .cruise_disruptor
                        .get()
                    {
                        DamageCause::CruiseDisruptor
                    } else {
                        DamageCause::Missile
                    },
                );
                event.position.set(self.get_position());
                self.required_system().explosion(&event);
            }
        }
        true
    }
    fn update(&self, delta: f32) -> bool {
        if !crate::server::space::server_object_update(self, delta) {
            return false;
        }

        let guided = self.common_guided();
        guided.update(delta, UpdateLevel::Full);
        if !guided.is_alive() {
            self.object_destroyed(DestroyType::Fuse, ObjectId::none());
            return !self.is_dead();
        }

        let phantom = self.phantom.borrow().clone();
        if !PhysicsSystem::get_phantom_collision_state(phantom.as_ref()) {
            PhysicsSystem::set_phantom_collision_state(phantom.as_ref(), true);
        } else if self.triggered.get() {
            self.object_destroyed(DestroyType::Fuse, self.killer.get());
        }

        PhysicsSystemIController::wakeup(self);

        let simple: Rc<dyn GameObject> = self.common_simple_object();
        if ServerGuided::munition_archetype(&simple).seeker.get()
            == ArchetypeMunitionSeekerType::Lock
            && guided.get_target().is_some()
        {
            let mut position = Vector::default();
            self.get_target_position(&mut position);
            if guided.seeker_can_see(position) {
                let mut velocity = Vector::default();
                self.get_target_velocity(&mut velocity);
                self.steer(position, velocity);
            } else {
                self.set_target(None, SubObjectIds::NONE, ClientId::none());
            }
        }
        !self.is_dead()
    }
    fn process_collision(&self, collision: &Rc<ObjectCollision>) {
        if collision.other.get_id() == ObjectId::none()
            || collision.other.common_simple_object().get_owner_player() != ClientId::none()
        {
            return;
        }

        let collision_info = MunitionCollisionInfo::new();
        collision_info
            .munition
            .set(self.common_simple_object().get_archetype().get_id());
        collision_info
            .attacker
            .set(self.common_guided().get_owner());
        collision_info.target.set(collision.other.get_id());
        collision_info
            .target_sub_object
            .set(collision.other_sub_object.get());
        self.required_system().munition_collision(&collision_info);
    }
    fn process_damage_hit(&self, _hit: DamageHit, damage: &Rc<DamageList>) {
        damage.destroyed.set(true);
    }
    fn process_munition_impact(&self, impact: &Rc<MunitionImpact>, damage: &Rc<DamageList>) {
        if impact.munition.seeker.get() != ArchetypeMunitionSeekerType::None {
            damage.destroyed.set(true);
        } else {
            crate::server::space::server_object_process_munition_impact(self, impact, damage);
        }
    }
    fn get_object_type(&self) -> ObjectType {
        ObjectType::Guided
    }
}

impl ServerProjectile for ServerGuided {
    fn server_projectile_base(&self) -> &ServerProjectileBase {
        &self.base.base
    }
    fn server_projectile_rc(&self) -> Rc<dyn ServerProjectile> {
        self.rc()
    }
}

impl ServerMunition for ServerGuided {
    fn server_munition_base(&self) -> &ServerMunitionBase {
        &self.base
    }
    fn server_munition_rc(&self) -> Rc<dyn ServerMunition> {
        self.rc()
    }
}

impl IWatchable for ServerGuided {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::space_object_watchable_state(self)
    }
}

impl ICommonObjectLink for ServerGuided {
    fn link(&self) -> Rc<CommonObjectLink> {
        crate::common::linked_space_object_link(self)
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        crate::common::linked_space_object_get_common_object(self)
    }
}

impl PhysicsSystemIController for ServerGuided {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for ServerGuided {
    fn simulate(&self, delta_time: f32) {
        let guided = self.common_guided();
        let (on, motor) = ServerGuided::motor_on(&guided);
        if on {
            let motor = motor.expect("A running motor has data.");
            PhysicsSystemIController::push(
                self,
                self.get_orientation().get_k(),
                -(self.get_mass() * motor.acceleration.get() * delta_time),
            );
        }
    }
}

impl PhysicsSystemIPhantomCallback for ServerGuided {
    fn enter(&self, object: &Rc<dyn GameObject>) {
        let root = SimpleObjectBase::cast(Hierarchy::get_root(object).as_ref());
        let id = root.map(|root| root.get_id()).unwrap_or(ObjectId::none());
        let guided = self.common_guided();
        if id == ObjectId::none() || id != guided.get_owner() || !guided.is_owner_safe() {
            self.triggered.set(true);
            self.killer.set(id);
        }
    }
    fn leave(&self, _object: &Rc<dyn GameObject>) {}
}
