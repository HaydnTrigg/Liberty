use crate::common::Archetype;
use crate::common::ArchetypeAsteroid;
use crate::common::ArchetypeExplosion;
use crate::common::ArchetypeRoot;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::CommonAsteroidsAsteroidField;
use crate::common::CommonAsteroidsAsteroidMarker;
use crate::common::CommonAsteroidsAsteroidSystem;
use crate::common::CommonObjectLink;
use crate::common::DamageCause;
use crate::common::DamageList;
use crate::common::DockCancelReason;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::EquipmentItemVector;
use crate::common::EquipmentValue;
use crate::common::EquipmentValueType;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::Hierarchy;
use crate::common::ICommonObjectLink;
use crate::common::IRequestCallback;
use crate::common::IWatchable;
use crate::common::LinkedSpaceObject;
use crate::common::LinkedSpaceObjectBase;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemIPhantomCallback;
use crate::common::PhysicsSystemPhantom;
use crate::common::PhysicsSystemPhantomParameters;
use crate::common::ReadOnlySpaceObject;
use crate::common::ReadOnlySpaceObjectBase;
use crate::common::ReadOnlySpaceObjectCargoEnumerator;
use crate::common::ScanList;
use crate::common::Ship;
use crate::common::SpaceObject;
use crate::common::SpaceObjectBase;
use crate::common::StrafeDirection;
use crate::common::SystemId;
use crate::common::TerminalType;
use crate::common::Universe;
use crate::common::WatchableState;
use crate::common::ai::BehaviorType;
use crate::server::ExplodeAsteroidMinePacket;
use crate::server::ServerModule;
use crate::server::StarSystem;
use crate::server::space::DamageHit;
use crate::server::space::ExplosionDamageEvent;
use crate::server::space::MunitionImpact;
use crate::server::space::ServerObject;
use crate::server::space::ServerObjectBase;
use crate::server::space::ServerSpace;
use crate::server::space::ShipRequest;
use indexmap::IndexMap;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ASTEROID_FIELDS_FIELD_EMPTY: RefCell<Vec<u32>> = RefCell::new(Default::default());
}

pub struct AsteroidFields;

impl AsteroidFields {
    pub fn add_asteroid_system(system: SystemId) -> Rc<AsteroidFieldsSystemFields> {
        let module = ServerModule::current();
        let existing = module.asteroid_systems.borrow().get(&system).cloned();
        let asteroid_system = match existing {
            Some(asteroid_system) => asteroid_system,
            None => {
                let asteroid_system = AsteroidFieldsSystemFields::new();
                module
                    .asteroid_systems
                    .borrow_mut()
                    .insert(system, asteroid_system.clone());
                asteroid_system
            }
        };
        asteroid_system.add_reference();
        asteroid_system
    }
    pub fn load(system: SystemId, file: Option<&str>) {
        let loaded = ServerModule::current()
            .asteroid_systems
            .borrow()
            .get(&system)
            .cloned();
        if let Some(loaded) = loaded {
            loaded.add_reference();
            return;
        }

        let asteroid_system = Self::add_asteroid_system(system);
        asteroid_system.set_system_id(system);
        asteroid_system.load(file);
    }
    pub fn unload(system: SystemId) {
        let module = ServerModule::current();
        let Some(asteroid_system) = module.asteroid_systems.borrow().get(&system).cloned() else {
            return;
        };
        if asteroid_system.release() != 0 {
            return;
        }

        asteroid_system.delete();
        module.asteroid_systems.borrow_mut().shift_remove(&system);
    }
    pub fn update(database: &Rc<StarSystem>) {
        let asteroid_system = ServerModule::current()
            .asteroid_systems
            .borrow()
            .get(&database.get_id())
            .cloned();
        if let Some(asteroid_system) = asteroid_system {
            asteroid_system.update();
        }
    }
    pub fn attach(system: SystemId) {
        let Some(common_system) = crate::common::CommonAsteroids::find(system) else {
            return;
        };

        common_system.add_reference();
        let asteroid_system = Self::add_asteroid_system(system);
        asteroid_system.follow(common_system.clone());
        common_system.release();
    }
}

pub struct AsteroidFieldsAsteroid {
    pub this: Weak<Self>,
    pub base: ServerObjectBase,
}

impl AsteroidFieldsAsteroid {
    pub fn new() -> Rc<Self> {
        crate::server::space::link_owner(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerObjectBase::new(),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ReadOnlySpaceObject for AsteroidFieldsAsteroid {
    fn read_only_space_object_base(&self) -> &ReadOnlySpaceObjectBase {
        &self.base.base.base.base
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

impl SpaceObject for AsteroidFieldsAsteroid {
    fn space_object_base(&self) -> &SpaceObjectBase {
        &self.base.base.base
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
        crate::server::space::server_object_set_target(self, target, sub_object_id, client)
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

impl LinkedSpaceObject for AsteroidFieldsAsteroid {
    fn linked_space_object_base(&self) -> &LinkedSpaceObjectBase {
        &self.base.base
    }
    fn linked_space_object_rc(&self) -> Rc<dyn LinkedSpaceObject> {
        self.rc()
    }
    fn destruct_default(&self) {
        crate::server::space::server_object_destruct_default(self)
    }
    fn wrapper_of<'a>(
        &self,
        common: &'a Rc<dyn GameObject>,
    ) -> &'a std::cell::RefCell<Option<std::rc::Weak<dyn LinkedSpaceObject>>> {
        crate::server::space::server_object_wrapper_of(self, common)
    }
}

impl ServerObject for AsteroidFieldsAsteroid {
    fn server_object_base(&self) -> &ServerObjectBase {
        &self.base
    }
    fn server_object_rc(&self) -> Rc<dyn ServerObject> {
        self.rc()
    }
    fn create_common_object(&self, _archetype: &Rc<dyn ArchetypeRoot>) {}
    fn link_common_object(&self, id: ObjectId) {
        self.link()
            .set_common_object(GameObjectBase::find(id, GameObjectClass::Asteroid));
    }
    fn process_damage_hit(&self, _hit: DamageHit, _damage: &Rc<DamageList>) {}
    fn process_munition_impact(&self, _impact: &Rc<MunitionImpact>, _damage: &Rc<DamageList>) {}
    fn process_explosion_damage(
        &self,
        _explosion: &Rc<ExplosionDamageEvent>,
        _damage: &Rc<DamageList>,
    ) {
    }
    fn apply_damage_list(&self, _damage: &Rc<DamageList>) {}
}

impl IWatchable for AsteroidFieldsAsteroid {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::space_object_watchable_state(self)
    }
}

impl ICommonObjectLink for AsteroidFieldsAsteroid {
    fn link(&self) -> Rc<CommonObjectLink> {
        crate::common::linked_space_object_link(self)
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        crate::common::linked_space_object_get_common_object(self)
    }
}

pub struct AsteroidFieldsAsteroidMine {
    pub this: Weak<Self>,
    pub base: ServerObjectBase,
    pub phantom: RefCell<Option<Rc<PhysicsSystemPhantom>>>,
    pub ships_inside: Cell<u32>,
    pub last_ship_direction: Cell<Vector>,
    pub explosion: RefCell<Option<Rc<ArchetypeExplosion>>>,
    pub time_since_explosion: Cell<f32>,
    pub recharge_time: Cell<f32>,
    pub explosion_offset: Cell<f32>,
}

impl AsteroidFieldsAsteroidMine {
    pub fn new() -> Rc<Self> {
        crate::server::space::link_owner(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerObjectBase::new(),
            phantom: RefCell::new(None),
            ships_inside: Cell::new(0),
            last_ship_direction: Cell::new(Vector::default()),
            explosion: RefCell::new(None),
            time_since_explosion: Cell::new(1.0),
            recharge_time: Cell::new(1.0),
            explosion_offset: Cell::new(0.0),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn initialize(&self, radius: f32, system: SystemId) {
        self.ships_inside.set(0);

        let parameters = PhysicsSystemPhantomParameters::new();
        parameters.system.set(system);
        parameters.position.set(self.get_position());
        *parameters.callback.borrow_mut() = Some(self.rc());
        let mut phantom = self.phantom.borrow().clone();
        PhysicsSystem::create_phantom(&parameters, radius, &mut phantom);
        *self.phantom.borrow_mut() = phantom.clone();
        PhysicsSystem::attach_phantom(self.common_simple_object(), phantom.as_ref());
        PhysicsSystem::set_phantom_collision_state(phantom.as_ref(), true);

        let archetype = (self.common_simple_object().get_archetype() as Rc<dyn Any>)
            .downcast::<ArchetypeAsteroid>()
            .expect("The archetype is an asteroid.");
        *self.explosion.borrow_mut() =
            Archetype::get_explosion(archetype.archetype_root_base().explosion_archetype.get());
        self.explosion_offset.set(archetype.explosion_offset.get());
        self.recharge_time.set(archetype.recharge_time.get());
        self.time_since_explosion.set(self.recharge_time.get());
    }
}

impl ReadOnlySpaceObject for AsteroidFieldsAsteroidMine {
    fn read_only_space_object_base(&self) -> &ReadOnlySpaceObjectBase {
        &self.base.base.base.base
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

impl SpaceObject for AsteroidFieldsAsteroidMine {
    fn space_object_base(&self) -> &SpaceObjectBase {
        &self.base.base.base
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
        crate::server::space::server_object_set_target(self, target, sub_object_id, client)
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

impl LinkedSpaceObject for AsteroidFieldsAsteroidMine {
    fn linked_space_object_base(&self) -> &LinkedSpaceObjectBase {
        &self.base.base
    }
    fn linked_space_object_rc(&self) -> Rc<dyn LinkedSpaceObject> {
        self.rc()
    }
    fn destruct_default(&self) {
        let phantom = self.phantom.borrow().clone();
        PhysicsSystem::destroy_phantom(phantom.as_ref());
        *self.phantom.borrow_mut() = None;
        crate::server::space::server_object_destruct_default(self);
    }
    fn wrapper_of<'a>(
        &self,
        common: &'a Rc<dyn GameObject>,
    ) -> &'a std::cell::RefCell<Option<std::rc::Weak<dyn LinkedSpaceObject>>> {
        crate::server::space::server_object_wrapper_of(self, common)
    }
}

impl ServerObject for AsteroidFieldsAsteroidMine {
    fn server_object_base(&self) -> &ServerObjectBase {
        &self.base
    }
    fn server_object_rc(&self) -> Rc<dyn ServerObject> {
        self.rc()
    }
    fn create_common_object(&self, _archetype: &Rc<dyn ArchetypeRoot>) {}
    fn link_common_object(&self, id: ObjectId) {
        self.link()
            .set_common_object(GameObjectBase::find(id, GameObjectClass::Asteroid));
    }
    fn update(&self, delta: f32) -> bool {
        if self.time_since_explosion.get() < self.recharge_time.get() {
            self.time_since_explosion
                .set(self.time_since_explosion.get() + delta);
        }

        if self.ships_inside.get() > 0
            && self.time_since_explosion.get() >= self.recharge_time.get()
        {
            let explosion = self.explosion.borrow().clone();
            if ServerObjectBase::is_damaging_explosion(explosion.as_ref()) {
                let event = ExplosionDamageEvent::new_explosion(
                    explosion.clone().expect("The explosion is damaging."),
                );
                event.source_id.set(self.get_id());
                event.attacker_id.set(self.get_id());
                event.cause.set(DamageCause::Mine);
                event.position.set(self.get_position());
                self.required_system().explosion(&event);
            }

            let packet = ExplodeAsteroidMinePacket::new();
            packet.asteroid_id.set(self.get_id());
            packet
                .position
                .set(self.last_ship_direction.get() * self.explosion_offset.get());
            self.required_system().explode_asteroid_mine(&packet);
            self.time_since_explosion.set(0.0);
        }
        !self.is_dead()
    }
    fn process_damage_hit(&self, _hit: DamageHit, _damage: &Rc<DamageList>) {}
    fn process_munition_impact(&self, _impact: &Rc<MunitionImpact>, _damage: &Rc<DamageList>) {}
    fn process_explosion_damage(
        &self,
        _explosion: &Rc<ExplosionDamageEvent>,
        _damage: &Rc<DamageList>,
    ) {
    }
}

impl IWatchable for AsteroidFieldsAsteroidMine {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::space_object_watchable_state(self)
    }
}

impl ICommonObjectLink for AsteroidFieldsAsteroidMine {
    fn link(&self) -> Rc<CommonObjectLink> {
        crate::common::linked_space_object_link(self)
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        crate::common::linked_space_object_get_common_object(self)
    }
}

impl PhysicsSystemIPhantomCallback for AsteroidFieldsAsteroidMine {
    fn enter(&self, object: &Rc<dyn GameObject>) {
        let root = Hierarchy::get_root(object);
        if root.is_some_and(|root| (root as Rc<dyn Any>).is::<Ship>()) {
            let mut direction = object.get_position() - self.get_position();
            direction.normalize();
            self.last_ship_direction.set(direction);
            self.ships_inside.set(self.ships_inside.get() + 1);
        }
    }
    fn leave(&self, object: &Rc<dyn GameObject>) {
        let root = Hierarchy::get_root(object);
        if root.is_some_and(|root| (root as Rc<dyn Any>).is::<Ship>()) {
            self.ships_inside
                .set(self.ships_inside.get().wrapping_sub(1));
        }
    }
}

#[derive(Default)]
pub struct AsteroidFieldsSystemFields {
    pub this: Weak<Self>,
    pub common_system: RefCell<Option<Rc<CommonAsteroidsAsteroidSystem>>>,
    pub fields: RefCell<Vec<Rc<AsteroidFieldsField>>>,
    pub system_id: Cell<SystemId>,
    pub reference_count: Cell<i32>,
}

impl AsteroidFieldsSystemFields {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            common_system: RefCell::new(Default::default()),
            fields: RefCell::new(Default::default()),
            system_id: Cell::new(Default::default()),
            reference_count: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let common_system = self.common_system.borrow().clone();
        if let Some(common_system) = common_system {
            common_system.release();
        }

        let fields = self.fields.borrow().clone();
        for server_field in &fields {
            server_field.delete();
        }
        self.fields.borrow_mut().clear();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn load(&self, file: Option<&str>) {
        let mut ini = IniReader::new();
        let path = match file {
            Some(file) => DataFolder::path(file),
            None => String::new(),
        };
        if !ini.open(&path) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("Asteroids") {
                continue;
            }

            let mut field_file = String::new();
            let mut zone_name = String::new();
            while ini.read_value() {
                if ini.is_value("file") {
                    field_file = ini.value();
                } else if ini.is_value("zone") {
                    zone_name = ini.value();
                }
            }

            if field_file.is_empty() || zone_name.is_empty() {
                continue;
            }

            let Some(zone) = Universe::get_zone_nickname(Some(&zone_name)) else {
                Log::error(&format!(
                    "AsteroidField linked to missing Zone ({zone_name})"
                ));
                continue;
            };

            let common_field =
                crate::common::CommonAsteroids::create_asteroid_field(self.system_id.get());
            let server_field = AsteroidFieldsField::new(
                common_field.expect("The system's asteroids are not loaded."),
            );
            self.fields.borrow_mut().push(server_field.clone());
            server_field.system.set(self.system_id.get());
            server_field.common_field.set_zone(Some(zone));
            server_field.load(Some(&field_file));
        }
    }
    pub fn update(&self) {
        let fields = self.fields.borrow().clone();
        for server_field in &fields {
            server_field.update();
        }
    }
    pub fn set_system_id(&self, system: SystemId) {
        self.system_id.set(system);
    }
    pub fn follow(&self, system: Rc<CommonAsteroidsAsteroidSystem>) {
        *self.common_system.borrow_mut() = Some(system.clone());
        system.add_reference();
        self.system_id.set(system.system.get());
        let mut common_field = system.find_first();
        while let Some(field) = common_field {
            field.add_reference();
            let server_field = AsteroidFieldsField::new(field.clone());
            self.fields.borrow_mut().push(server_field.clone());
            server_field.system.set(self.system_id.get());
            field.release();
            common_field = system.find_next();
        }
    }
    pub fn add_reference(&self) {
        self.reference_count.set(self.reference_count.get() + 1);
    }
    pub fn release(&self) -> i32 {
        self.reference_count.set(self.reference_count.get() - 1);
        self.reference_count.get()
    }
}

#[derive(Default)]
pub struct AsteroidFieldsCube {
    pub this: Weak<Self>,
    pub system: Cell<SystemId>,
    pub asteroids: RefCell<BTreeMap<u32, Rc<dyn ServerObject>>>,
}

impl AsteroidFieldsCube {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system: Cell::new(Default::default()),
            asteroids: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let asteroids: Vec<Rc<dyn ServerObject>> =
            self.asteroids.borrow().values().cloned().collect();
        for asteroid in &asteroids {
            asteroid.kill();
        }
        self.asteroids.borrow_mut().clear();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn update(&self, marker: &Rc<CommonAsteroidsAsteroidMarker>) {
        if !marker.active.get() {
            let gone = self.asteroids.borrow_mut().remove(&marker.id.get());
            if let Some(gone) = gone {
                gone.kill();
            }
            return;
        }

        if self.asteroids.borrow().contains_key(&marker.id.get()) {
            return;
        }

        let Some(star_system) = ServerSpace::find_star_system(self.system.get()) else {
            return;
        };

        let object: Rc<dyn ServerObject> = if marker.mine.get() {
            let mine = (star_system.create_asteroid_mine(marker.object_id.get()) as Rc<dyn Any>)
                .downcast::<AsteroidFieldsAsteroidMine>()
                .expect("The asteroid is a mine.");
            let archetype = (mine.common_simple_object().get_archetype() as Rc<dyn Any>)
                .downcast::<ArchetypeAsteroid>()
                .expect("The archetype is an asteroid.");
            mine.initialize(archetype.detect_radius.get(), self.system.get());
            mine
        } else {
            star_system.create_asteroid(marker.object_id.get())
        };
        self.asteroids.borrow_mut().insert(marker.id.get(), object);
    }
}

pub struct AsteroidFieldsField {
    pub this: Weak<Self>,
    pub common_field: Rc<CommonAsteroidsAsteroidField>,
    pub cubes: RefCell<IndexMap<u32, Rc<AsteroidFieldsCube>>>,
    pub cube_size: Cell<i32>,
    pub system: Cell<SystemId>,
}

impl AsteroidFieldsField {
    fn with_empty<R>(f: impl FnOnce(&RefCell<Vec<u32>>) -> R) -> R {
        ASTEROID_FIELDS_FIELD_EMPTY.with(f)
    }
    pub fn new(common_field: Rc<CommonAsteroidsAsteroidField>) -> Rc<Self> {
        common_field.add_reference();
        let cube_size = common_field.cube_size.get();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            common_field,
            cubes: RefCell::new(IndexMap::new()),
            cube_size: Cell::new(cube_size),
            system: Cell::new(SystemId::none()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.common_field.release();

        let cubes: Vec<Rc<AsteroidFieldsCube>> = self.cubes.borrow().values().cloned().collect();
        for cube in cubes.iter().rev() {
            cube.delete();
        }
        self.cubes.borrow_mut().clear();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn load(&self, file: Option<&str>) {
        let mut ini = IniReader::new();
        let path = match file {
            Some(file) => DataFolder::path(file),
            None => String::new(),
        };
        if !ini.open(&path) {
            return;
        }

        let mut fill_distance = 0;
        let mut empty_cube_frequency = 0;
        let state = ini.position();
        while ini.read_header() {
            if !ini.is_header("Field") {
                continue;
            }

            while ini.read_value() {
                if ini.is_value("cube_size") {
                    self.cube_size
                        .set(FloatConversion::float_to_int(ini.get_float(0)));
                } else if ini.is_value("fill_dist") {
                    fill_distance = FloatConversion::float_to_int(ini.get_float(0));
                } else if ini.is_value("empty_cube_frequency") {
                    empty_cube_frequency = FloatConversion::float_to_int(ini.get_float(0));
                }
            }
        }

        ini.set_position(state);
        self.common_field.load(&mut ini, self.cube_size.get());
        self.common_field.fill_distance.set(fill_distance);
        self.common_field
            .empty_frequency
            .set(empty_cube_frequency as f32);
    }
    pub fn update(&self) {
        let mut marker = self.common_field.get_changes();
        while let Some(current) = marker {
            let existing = self.cubes.borrow().get(&current.cube_id.get()).cloned();
            let cube = match existing {
                Some(cube) => cube,
                None => {
                    let cube = AsteroidFieldsCube::new();
                    self.cubes
                        .borrow_mut()
                        .insert(current.cube_id.get(), cube.clone());
                    let common_cube = self.common_field.find_cube(current.cube_id.get());
                    if common_cube.is_some() {
                        cube.system.set(self.system.get());
                    }
                    cube
                }
            };
            cube.update(&current);
            marker = current.next.borrow().clone();
        }

        let mut empty = Self::with_empty(|empty| std::mem::take(&mut *empty.borrow_mut()));
        let cubes: Vec<(u32, Rc<AsteroidFieldsCube>)> = self
            .cubes
            .borrow()
            .iter()
            .map(|(id, cube)| (*id, cube.clone()))
            .collect();
        for (id, cube) in &cubes {
            if cube.asteroids.borrow().is_empty() {
                cube.delete();
                empty.push(*id);
            }
        }
        for id in &empty {
            self.cubes.borrow_mut().shift_remove(id);
        }
        empty.clear();
        Self::with_empty(|cell| *cell.borrow_mut() = empty);
    }
}
