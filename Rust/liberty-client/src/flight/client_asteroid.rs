use crate::ClientMain;
use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientDynamicAsteroid;
use crate::flight::ClientGameObject;
use crate::flight::ClientGameObjectBase;
use crate::flight::CollisionContact;
use crate::flight::CreateEffectFactory;
use crate::flight::CurrentSystem;
use crate::flight::DynamicAsteroidManager;
use crate::flight::EffectInstance;
use crate::flight::ExplosionAction;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::SpaceRandom;
use crate::screens::Player;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::GameRandom;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::BaseId;
use liberty_game::common::ClientId;
use liberty_game::common::CommonAsteroidsAsteroidMarker;
use liberty_game::common::CommonObjectLink;
use liberty_game::common::DockCancelReason;
use liberty_game::common::EquipStatus;
use liberty_game::common::EquipType;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::EquipmentValue;
use liberty_game::common::EquipmentValueType;
use liberty_game::common::ExplosionProcess;
use liberty_game::common::GameMode;
use liberty_game::common::GameObject;
use liberty_game::common::GameObjectBase;
use liberty_game::common::GameObjectClass;
use liberty_game::common::ICommonObjectLink;
use liberty_game::common::IRequestCallback;
use liberty_game::common::IWatchable;
use liberty_game::common::LinkedSpaceObject;
use liberty_game::common::LinkedSpaceObjectBase;
use liberty_game::common::MotionEstimateThrustEquipType;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ObjectType;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::ReadOnlySpaceObjectBase;
use liberty_game::common::ReadOnlySpaceObjectCargoEnumerator;
use liberty_game::common::ScanList;
use liberty_game::common::Ship;
use liberty_game::common::SpaceObject;
use liberty_game::common::SpaceObjectBase;
use liberty_game::common::StrafeDirection;
use liberty_game::common::SystemId;
use liberty_game::common::TerminalType;
use liberty_game::common::WatchableState;
use liberty_game::common::ai::BehaviorType;
use liberty_game::server::BadlandsCollisionInfo;
use liberty_game::server::space::ShipRequest;
use liberty_game::server::space::link_owner;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientAsteroid;

#[derive(Default)]
pub struct ClientAsteroidAsteroidCube {
    pub this: Weak<Self>,
    pub asteroids: RefCell<BTreeMap<u32, Rc<dyn ClientGameObject>>>,
}

impl ClientAsteroidAsteroidCube {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            asteroids: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        let asteroids: Vec<Rc<dyn ClientGameObject>> =
            self.asteroids.borrow().values().cloned().collect();
        for asteroid in asteroids {
            asteroid.set_vanished(true);
        }
        self.asteroids.borrow_mut().clear();
    }
    pub fn update(&self, marker: &Rc<CommonAsteroidsAsteroidMarker>) {
        let existing = self.asteroids.borrow().get(&marker.id.get()).cloned();
        if marker.active.get() {
            if existing.is_none() {
                let asteroid = ClientAsteroidMediumAsteroid::new();
                self.asteroids
                    .borrow_mut()
                    .insert(marker.id.get(), asteroid.clone());
                asteroid.find_common_object(marker.object_id.get());
                asteroid.on_created();
                asteroid.mine.set(marker.instant_kill.get());
                ObjectDatabase::add(&asteroid.client_game_object_rc());
            } else {
                Log::warning("asteroid cube told to create asteroid that already exists");
            }
        } else if let Some(existing) = existing {
            existing.set_vanished(true);
            self.asteroids.borrow_mut().remove(&marker.id.get());
        } else {
            Log::warning("asteroid cube told to delete asteroid that does not exist");
        }
    }
}

pub struct ClientAsteroidMediumAsteroid {
    pub this: Weak<Self>,
    pub base: ClientGameObjectBase,
    pub mine: Cell<bool>,
}

impl ClientAsteroidMediumAsteroid {
    pub fn new() -> Rc<Self> {
        link_owner(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientGameObjectBase::new(ObjectKind::Asteroid),
            mine: Cell::new(false),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ReadOnlySpaceObject for ClientAsteroidMediumAsteroid {
    fn read_only_space_object_base(&self) -> &ReadOnlySpaceObjectBase {
        &self.base.base.base.base
    }
    fn read_only_space_object_rc(&self) -> Rc<dyn ReadOnlySpaceObject> {
        self.rc()
    }
    fn get_position(&self) -> Vector {
        liberty_game::common::linked_space_object_get_position(self)
    }
    fn get_velocity(&self) -> Vector {
        liberty_game::common::linked_space_object_get_velocity(self)
    }
    fn get_angular_velocity(&self) -> Vector {
        liberty_game::common::linked_space_object_get_angular_velocity(self)
    }
    fn get_orientation(&self) -> Matrix3 {
        liberty_game::common::linked_space_object_get_orientation(self)
    }
    fn get_transform(&self) -> Transform {
        liberty_game::common::linked_space_object_get_transform(self)
    }
    fn get_center_of_mass(&self) -> Vector {
        liberty_game::common::linked_space_object_get_center_of_mass(self)
    }
    fn get_sub_object_center_of_mass(
        &self,
        sub_object_id: u16,
        center: &mut Vector,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_sub_object_center_of_mass(
            self,
            sub_object_id,
            center,
        )
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        liberty_game::common::linked_space_object_get_instance(self)
    }
    fn get_id(&self) -> ObjectId {
        crate::flight::client_game_object_get_id(self)
    }
    fn get_archetype_extents(&self, minimum: &mut Vector, maximum: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_archetype_extents(self, minimum, maximum)
    }
    fn get_physical_radius(&self, radius: &mut f32, center: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_physical_radius(self, radius, center)
    }
    fn get_mass(&self) -> f32 {
        liberty_game::common::linked_space_object_get_mass(self)
    }
    fn is_targetable(&self) -> bool {
        liberty_game::common::linked_space_object_is_targetable(self)
    }
    fn is_dying(&self) -> bool {
        liberty_game::common::linked_space_object_is_dying(self)
    }
    fn get_status(&self, hit_points: &mut f32) {
        liberty_game::common::linked_space_object_get_status(self, hit_points)
    }
    fn get_status_max_hit_points(&self, hit_points: &mut f32, max_hit_points: &mut f32) {
        liberty_game::common::linked_space_object_get_status_max_hit_points(
            self,
            hit_points,
            max_hit_points,
        )
    }
    fn get_shield_status(&self, health: &mut f32) {
        liberty_game::common::linked_space_object_get_shield_status(self, health)
    }
    fn get_shield_status_max_health(&self, health: &mut f32, max_health: &mut f32) -> ObjectResult {
        liberty_game::common::linked_space_object_get_shield_status_max_health(
            self, health, max_health,
        )
    }
    fn get_throttle(&self, throttle: &mut f32) {
        liberty_game::common::linked_space_object_get_throttle(self, throttle)
    }
    fn get_axis_throttle(&self, throttle: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_axis_throttle(self, throttle)
    }
    fn get_nudge_vector(&self, nudge: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_nudge_vector(self, nudge)
    }
    fn get_strafe_direction(&self, direction: &mut StrafeDirection) -> ObjectResult {
        liberty_game::common::linked_space_object_get_strafe_direction(self, direction)
    }
    fn is_cruise_active(&self, active: &mut bool) -> ObjectResult {
        liberty_game::common::linked_space_object_is_cruise_active(self, active)
    }
    fn is_cruise_active_charging(&self, active: &mut bool, charging: &mut bool) {
        liberty_game::common::linked_space_object_is_cruise_active_charging(self, active, charging)
    }
    fn are_thrusters_active(&self, active: &mut bool) {
        liberty_game::common::linked_space_object_are_thrusters_active(self, active)
    }
    fn get_attitude_towards(
        &self,
        attitude: &mut f32,
        other: Option<&Rc<dyn ReadOnlySpaceObject>>,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_attitude_towards(self, attitude, other)
    }
    fn get_attitude_towards_symmetrical(
        &self,
        attitude: &mut f32,
        other: Option<&Rc<dyn ReadOnlySpaceObject>>,
        other_attitude: &mut f32,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_attitude_towards_symmetrical(
            self,
            attitude,
            other,
            other_attitude,
        )
    }
    fn get_target(&self, target: &mut Option<Rc<dyn SpaceObject>>) -> ObjectResult {
        liberty_game::common::linked_space_object_get_target(self, target)
    }
    fn get_subtarget(&self, sub_object_id: &mut u16) {
        liberty_game::common::linked_space_object_get_subtarget(self, sub_object_id)
    }
    fn query_object_type(&self, r#type: &mut ObjectType) -> ObjectResult {
        liberty_game::common::linked_space_object_query_object_type(self, r#type)
    }
    fn get_base(&self, base: &mut BaseId) {
        liberty_game::common::linked_space_object_get_base(self, base)
    }
    fn get_dock_target(&self, target: &mut BaseId) {
        liberty_game::common::linked_space_object_get_dock_target(self, target)
    }
    fn get_scanner_interference(&self) -> f32 {
        liberty_game::common::linked_space_object_get_scanner_interference(self)
    }
    fn enumerate_cargo(&self, enumerator: &Rc<dyn ReadOnlySpaceObjectCargoEnumerator>) {
        liberty_game::common::linked_space_object_enumerate_cargo(self, enumerator)
    }
    fn get_formation_offset(&self, offset: &mut Vector) {
        liberty_game::common::linked_space_object_get_formation_offset(self, offset)
    }
    fn get_formation_leader(&self, leader: &mut Option<Rc<dyn SpaceObject>>) {
        liberty_game::common::linked_space_object_get_formation_leader(self, leader)
    }
    fn get_follow_offset(&self, offset: &mut Vector) {
        liberty_game::common::linked_space_object_get_follow_offset(self, offset)
    }
    fn get_follow_leader(&self, leader: &mut Option<Rc<dyn SpaceObject>>) {
        liberty_game::common::linked_space_object_get_follow_leader(self, leader)
    }
    fn is_player(&self) -> bool {
        liberty_game::common::linked_space_object_is_player(self)
    }
    fn get_hardpoint_orientation(
        &self,
        name: Option<&str>,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_hardpoint_orientation(
            self,
            name,
            position,
            orientation,
        )
    }
    fn has_dock_hardpoints(&self) -> bool {
        liberty_game::common::linked_space_object_has_dock_hardpoints(self)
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
        liberty_game::common::linked_space_object_get_dock_hardpoints(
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
        liberty_game::common::linked_space_object_get_time_to_accelerate(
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
        liberty_game::common::linked_space_object_get_distance_traveled(
            self,
            throttle,
            start_speed,
            time,
            thrust,
        )
    }
    fn get_projected_throttle(&self, speed: f32, thrust: MotionEstimateThrustEquipType) -> f32 {
        liberty_game::common::linked_space_object_get_projected_throttle(self, speed, thrust)
    }
    fn get_speed(&self, throttle: f32, thrust: MotionEstimateThrustEquipType) -> f32 {
        liberty_game::common::linked_space_object_get_speed(self, throttle, thrust)
    }
    fn get_initial_speed_to_coast_distance(&self, distance: f32, cruise: bool) -> f32 {
        liberty_game::common::linked_space_object_get_initial_speed_to_coast_distance(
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
        liberty_game::common::linked_space_object_get_time_to_accelerate_angularly(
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
        liberty_game::common::linked_space_object_get_angular_distance_traveled_throttle_x_throttle_y(self, throttle_x, throttle_y, start_speed, time)
    }
    fn get_angular_distance_traveled(&self, throttle_z: f32, start_speed: f32, time: f32) -> f32 {
        liberty_game::common::linked_space_object_get_angular_distance_traveled(
            self,
            throttle_z,
            start_speed,
            time,
        )
    }
    fn get_angular_speed_xy(&self, throttle_x: f32, throttle_y: f32) -> f32 {
        liberty_game::common::linked_space_object_get_angular_speed_xy(self, throttle_x, throttle_y)
    }
    fn get_angular_speed_z(&self, throttle_z: f32) -> f32 {
        liberty_game::common::linked_space_object_get_angular_speed_z(self, throttle_z)
    }
    fn get_projected_axis_throttle_xy(&self, speed: f32) -> f32 {
        liberty_game::common::linked_space_object_get_projected_axis_throttle_xy(self, speed)
    }
    fn get_max_bank_angle(&self) -> f32 {
        liberty_game::common::linked_space_object_get_max_bank_angle(self)
    }
    fn get_scanlist(
        &self,
        list: &mut Option<Rc<ScanList>>,
        types: ObjectTypeSet,
        all: bool,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_scanlist(self, list, types, all)
    }
    fn get_target_lead_fire_position(&self, gun: u16, position: &mut Vector) {
        liberty_game::common::linked_space_object_get_target_lead_fire_position(self, gun, position)
    }
    fn is_pointing_at(&self, pointing: &mut bool, gun: u16, tolerance: f32) {
        liberty_game::common::linked_space_object_is_pointing_at(self, pointing, gun, tolerance)
    }
    fn can_point_at(&self, can: &mut bool, gun: u16, position: Vector, tolerance: f32) {
        liberty_game::common::linked_space_object_can_point_at(self, can, gun, position, tolerance)
    }
    fn find_equipment(&self, ids: &mut [u16], max_ids: u32, types: EquipType) -> ObjectResult {
        liberty_game::common::linked_space_object_find_equipment(self, ids, max_ids, types)
    }
    fn get_equipment_status(&self, status: &mut EquipStatus, id: u16) -> ObjectResult {
        liberty_game::common::linked_space_object_get_equipment_status(self, status, id)
    }
    fn get_equipment_value(
        &self,
        value: &mut EquipmentValue,
        id: u16,
        r#type: EquipmentValueType,
        time: f32,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_equipment_value(self, value, id, r#type, time)
    }
    fn scan_cargo(
        &self,
        scanner: &Rc<dyn SpaceObject>,
        cargo: &Rc<EquipmentItemVector>,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_scan_cargo(self, scanner, cargo)
    }
    fn get_lane_direction(&self, transform: Transform, forward: &mut bool) -> ObjectResult {
        liberty_game::common::linked_space_object_get_lane_direction(self, transform, forward)
    }
    fn get_ring_side(&self, transform: Transform, side: &mut bool) {
        liberty_game::common::linked_space_object_get_ring_side(self, transform, side)
    }
    fn traverse_rings(&self, ring: &mut ObjectId, forward: bool) -> ObjectResult {
        liberty_game::common::linked_space_object_traverse_rings(self, ring, forward)
    }
    fn is_using_tradelane(&self, using_lane: &mut bool) {
        liberty_game::common::linked_space_object_is_using_tradelane(self, using_lane)
    }
    fn get_lane_start(
        &self,
        lane: Option<&Rc<dyn ReadOnlySpaceObject>>,
        start: &mut Option<Rc<dyn ReadOnlySpaceObject>>,
        position: &mut Vector,
        direction: &mut Vector,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_lane_start(
            self, lane, start, position, direction,
        )
    }
    fn generate_follow_offset(
        &self,
        leader: Option<&Rc<dyn ReadOnlySpaceObject>>,
        offset: &mut Transform,
    ) -> bool {
        liberty_game::common::linked_space_object_generate_follow_offset(self, leader, offset)
    }
    fn get_atmosphere_range(&self, range: &mut f32) {
        liberty_game::common::linked_space_object_get_atmosphere_range(self, range)
    }
    fn get_toughness(&self) -> i32 {
        liberty_game::common::linked_space_object_get_toughness(self)
    }
    fn get_behavior_id(&self) -> BehaviorType {
        liberty_game::common::linked_space_object_get_behavior_id(self)
    }
    fn get_formation_followers(
        &self,
        followers: &mut [Option<Rc<dyn SpaceObject>>],
        max_followers: u32,
    ) -> i32 {
        liberty_game::common::linked_space_object_get_formation_followers(
            self,
            followers,
            max_followers,
        )
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        liberty_game::common::linked_space_object_get_common_object(self)
    }
    fn as_space_object(&self) -> Option<Rc<dyn SpaceObject>> {
        Some(self.rc())
    }
}

impl SpaceObject for ClientAsteroidMediumAsteroid {
    fn space_object_base(&self) -> &SpaceObjectBase {
        &self.base.base.base
    }
    fn space_object_rc(&self) -> Rc<dyn SpaceObject> {
        self.rc()
    }
    fn set_throttle(&self, throttle: f32) {
        crate::flight::client_game_object_set_throttle(self, throttle)
    }
    fn set_axis_throttle(&self, throttle: Vector) {
        crate::flight::client_game_object_set_axis_throttle(self, throttle)
    }
    fn set_nudge_vector(&self, nudge: Vector) {
        crate::flight::client_game_object_set_nudge_vector(self, nudge)
    }
    fn set_strafe_direction(&self, direction: StrafeDirection) {
        crate::flight::client_game_object_set_strafe_direction(self, direction)
    }
    fn set_formation_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_set_formation_leader(self, leader)
    }
    fn set_formation_offset(&self, offset: Vector) {
        crate::flight::client_game_object_set_formation_offset(self, offset)
    }
    fn add_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_add_formation_follower(self, follower)
    }
    fn remove_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_remove_formation_follower(self, follower)
    }
    fn get_formation_follower_count(&self) -> i32 {
        crate::flight::client_game_object_get_formation_follower_count(self)
    }
    fn set_follow_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_set_follow_leader(self, leader)
    }
    fn set_follow_offset(&self, offset: Vector) {
        crate::flight::client_game_object_set_follow_offset(self, offset)
    }
    fn add_follow_follower(&self, follower: &Rc<dyn SpaceObject>) {
        crate::flight::client_game_object_add_follow_follower(self, follower)
    }
    fn remove_follow_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_remove_follow_follower(self, follower)
    }
    fn fire_weapons(&self, guns: &[u16], count: u32, target: Option<Vector>, client: ClientId) {
        crate::flight::client_game_object_fire_weapons(self, guns, count, target, client)
    }
    fn jettison_cargo(&self, id: u16, count: u32, client: ClientId) {
        crate::flight::client_game_object_jettison_cargo(self, id, count, client)
    }
    fn tractor_objects(&self, tractor: u16, objects: &[Rc<dyn SpaceObject>], client: ClientId) {
        crate::flight::client_game_object_tractor_objects(self, tractor, objects, client)
    }
    fn tractor_single(
        &self,
        tractor: u16,
        object: Option<&Rc<dyn SpaceObject>>,
        client: ClientId,
    ) -> ObjectResult {
        crate::flight::client_game_object_tractor_single(self, tractor, object, client)
    }
    fn set_gun_target(
        &self,
        gun: u16,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    ) {
        crate::flight::client_game_object_set_gun_target(self, gun, target, sub_object_id, client)
    }
    fn set_target(
        &self,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    ) {
        crate::flight::client_game_object_set_target(self, target, sub_object_id, client)
    }
    fn toggle_item(&self, id: u16, activate: bool, client: ClientId) {
        crate::flight::client_game_object_toggle_item(self, id, activate, client)
    }
    fn toggle_cruise(&self, activate: bool, disrupted: bool, client: ClientId) {
        crate::flight::client_game_object_toggle_cruise(self, activate, disrupted, client)
    }
    fn toggle_thrusters(&self, activate: bool, client: ClientId) {
        crate::flight::client_game_object_toggle_thrusters(self, activate, client)
    }
    fn use_item(&self, id: u16, count: u32, client: ClientId) -> ObjectResult {
        crate::flight::client_game_object_use_item(self, id, count, client)
    }
    fn request_event(
        &self,
        r#type: ShipRequest,
        target: ObjectId,
        next_ring: ObjectId,
        no_timeout: bool,
        callback: Option<Rc<dyn IRequestCallback>>,
    ) {
        crate::flight::client_game_object_request_event(
            self, r#type, target, next_ring, no_timeout, callback,
        )
    }
    fn request_cancel(&self, r#type: ShipRequest, target: ObjectId) {
        crate::flight::client_game_object_request_cancel(self, r#type, target)
    }
    fn go_tradelane(
        &self,
        entrance: Option<&Rc<dyn ReadOnlySpaceObject>>,
        exit: Option<&Rc<dyn ReadOnlySpaceObject>>,
        instant: bool,
    ) -> ObjectResult {
        crate::flight::client_game_object_go_tradelane(self, entrance, exit, instant)
    }
    fn stop_tradelane(&self) {
        crate::flight::client_game_object_stop_tradelane(self)
    }
    fn request_dock_cancel(&self, reason: DockCancelReason) {
        crate::flight::client_game_object_request_dock_cancel(self, reason)
    }
    fn report_launch_complete(&self, from: ObjectId) {
        crate::flight::client_game_object_report_launch_complete(self, from)
    }
    fn report_jump_in_complete(&self, system_id: SystemId) {
        crate::flight::client_game_object_report_jump_in_complete(self, system_id)
    }
}

impl LinkedSpaceObject for ClientAsteroidMediumAsteroid {
    fn linked_space_object_base(&self) -> &LinkedSpaceObjectBase {
        &self.base.base
    }
    fn linked_space_object_rc(&self) -> Rc<dyn LinkedSpaceObject> {
        self.rc()
    }
    fn destruct_default(&self) {
        crate::flight::client_game_object_destruct_default(self)
    }
    fn wrapper_of<'a>(
        &self,
        common: &'a Rc<dyn GameObject>,
    ) -> &'a RefCell<Option<Weak<dyn LinkedSpaceObject>>> {
        crate::flight::client_game_object_wrapper_of(self, common)
    }
}

impl ClientGameObject for ClientAsteroidMediumAsteroid {
    fn client_game_object_base(&self) -> &ClientGameObjectBase {
        &self.base
    }
    fn client_game_object_rc(&self) -> Rc<dyn ClientGameObject> {
        self.rc()
    }
    fn find_common_object(&self, id: ObjectId) -> bool {
        ICommonObjectLink::set_common_object(
            self,
            GameObjectBase::find(id, GameObjectClass::Asteroid),
        );
        self.linked_space_object_base()
            .link
            .common_object()
            .is_some()
    }
    fn hit_by_object(
        &self,
        contact: &Rc<CollisionContact>,
        sub_object: u16,
        other: &Rc<dyn ClientGameObject>,
    ) {
        if self.mine.get()
            && Ship::cast_game_object_2(
                other
                    .linked_space_object_base()
                    .link
                    .common_object()
                    .as_ref(),
            )
            .is_some()
        {
            self.explode(Some(contact.position.get()));
        } else {
            crate::flight::client_game_object_hit_by_object(self, contact, sub_object, other);
        }
    }
    fn hit_object(&self, other: &Rc<dyn ClientGameObject>, other_sub_object: u16) {
        if self.mine.get() {
            if other.get_id() != ObjectId::none()
                && (GameMode::is_single_player() || other.owner_player() == Player::client_id())
            {
                let hit = BadlandsCollisionInfo {
                    mine: self.get_id(),
                    object: other.get_id(),
                };
                ClientMain::server().badlands_collision(hit, Player::client_id());
            }
        } else {
            crate::flight::client_game_object_hit_object(self, other, other_sub_object);
        }
    }
    fn explode(&self, position: Option<Vector>) {
        let base = self.client_game_object_base();
        if base.actions.get_action_count() != 0 {
            return;
        }
        let explosion = base.explosion.borrow().clone();
        let Some(explosion) = explosion else {
            Log::warning("asteroid_mine told to explode but has no explosion archetype");
            return;
        };
        if explosion.process.get() != ExplosionProcess::None {
            Log::warning("Explosion process for asteroid should be set to none");
            return;
        }
        base.actions.add(Some(&ExplosionAction::create(
            &explosion,
            &self.client_game_object_rc(),
            position.unwrap_or_else(|| self.get_position()),
        )));
    }
}

impl IWatchable for ClientAsteroidMediumAsteroid {
    fn watchable_state(&self) -> Rc<WatchableState> {
        liberty_game::common::space_object_watchable_state(self)
    }
}

impl ICommonObjectLink for ClientAsteroidMediumAsteroid {
    fn link(&self) -> Rc<CommonObjectLink> {
        liberty_game::common::linked_space_object_link(self)
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        liberty_game::common::linked_space_object_get_common_object(self)
    }
}

pub struct ClientAsteroidDynamicAsteroid {
    pub this: Weak<Self>,
    pub base: ClientGameObjectBase,
    pub manager: Option<Rc<DynamicAsteroidManager>>,
    pub alive: Cell<bool>,
    pub has_position: Cell<bool>,
    pub alpha: Cell<f32>,
    pub effect: Rc<EffectInstance>,
}

impl ClientAsteroidDynamicAsteroid {
    pub fn new(owner: Option<Rc<DynamicAsteroidManager>>) -> Rc<Self> {
        link_owner(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientGameObjectBase::new(ObjectKind::DynamicAsteroid),
            manager: owner,
            alive: Cell::new(false),
            has_position: Cell::new(false),
            alpha: Cell::new(0.0),
            effect: EffectInstance::new(),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_collisions(&self, enabled: bool) {
        if self
            .linked_space_object_base()
            .link
            .common_object()
            .is_some()
        {
            PhysicsSystem::set_collision_state(&self.required_common_object(), enabled);
        }
    }
    pub fn set_strength(&self, strength: f32) {
        let effect = self.effect.effect.borrow().clone();
        if let Some(effect) = effect {
            effect.set_strength(strength);
        }
    }
    pub fn place(&self, position: Vector, max_velocity: f32, max_angular_velocity: f32) {
        let common_object = self.required_common_object();
        let orientation = Matrix3::identity();
        PhysicsSystem::beam_with_children(&common_object, position, orientation, true);

        let x = (SpaceRandom::next_fraction() * 2.0 - 1.0) as f32;
        let y = (SpaceRandom::next_fraction() * 2.0 - 1.0) as f32;
        let z = (SpaceRandom::next_fraction() * 2.0 - 1.0) as f32;
        let direction = Vector::new(
            if x > 0.0 { x * x } else { -(x * x) },
            if y > 0.0 { y * y } else { -(y * y) },
            if z > 0.0 { z * z } else { -(z * z) },
        ) * max_velocity;
        let current_velocity = PhysicsSystem::get_velocity(&common_object);
        PhysicsSystem::add_to_velocity(&common_object, direction - current_velocity);

        let spin = PhysicsSystem::get_local_angular_velocity(&common_object);
        let random_y = SpaceRandom::next_fraction() as f32;
        let random_x = SpaceRandom::next_fraction() as f32;
        let target_spin = Vector::new(
            random_x * max_angular_velocity * 2.0 - max_angular_velocity,
            random_y * max_angular_velocity * 2.0 - max_angular_velocity,
            GameRandom::next_single_minimum_limit(-max_angular_velocity, max_angular_velocity),
        );
        PhysicsSystem::add_to_local_angular_velocity(&common_object, target_spin - spin);

        self.set_strength(0.0);
    }
    pub fn start_effect(&self, archetype: &Rc<dyn ArchetypeRoot>) {
        let effects = &self.client_game_object_base().effects;
        if self.effect.alive() {
            Log::warning("dynamic asteroid effect already created");
            effects.remove(&self.effect);
        }
        let client_object = archetype
            .archetype_root_base()
            .client_object
            .borrow()
            .clone();
        let client_archetype = client_object.map(|client_object| {
            ArchetypeClient::cast_object::<ArchetypeClientDynamicAsteroid>(&client_object)
                .expect("Specified cast is not valid.")
        });
        if let Some(client_archetype) =
            client_archetype.filter(|client_archetype| client_archetype.has_particle_effect.get())
        {
            CreateEffectFactory::basic().create_owner_engine_instance(
                client_archetype.particle_effect.get(),
                Some(&self.space_object_rc()),
                self.get_instance().as_ref(),
                Transform::identity(),
                Some(&self.effect),
            );
        }
    }
}

impl ReadOnlySpaceObject for ClientAsteroidDynamicAsteroid {
    fn read_only_space_object_base(&self) -> &ReadOnlySpaceObjectBase {
        &self.base.base.base.base
    }
    fn read_only_space_object_rc(&self) -> Rc<dyn ReadOnlySpaceObject> {
        self.rc()
    }
    fn get_position(&self) -> Vector {
        liberty_game::common::linked_space_object_get_position(self)
    }
    fn get_velocity(&self) -> Vector {
        liberty_game::common::linked_space_object_get_velocity(self)
    }
    fn get_angular_velocity(&self) -> Vector {
        liberty_game::common::linked_space_object_get_angular_velocity(self)
    }
    fn get_orientation(&self) -> Matrix3 {
        liberty_game::common::linked_space_object_get_orientation(self)
    }
    fn get_transform(&self) -> Transform {
        liberty_game::common::linked_space_object_get_transform(self)
    }
    fn get_center_of_mass(&self) -> Vector {
        liberty_game::common::linked_space_object_get_center_of_mass(self)
    }
    fn get_sub_object_center_of_mass(
        &self,
        sub_object_id: u16,
        center: &mut Vector,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_sub_object_center_of_mass(
            self,
            sub_object_id,
            center,
        )
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        liberty_game::common::linked_space_object_get_instance(self)
    }
    fn get_id(&self) -> ObjectId {
        crate::flight::client_game_object_get_id(self)
    }
    fn get_archetype_extents(&self, minimum: &mut Vector, maximum: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_archetype_extents(self, minimum, maximum)
    }
    fn get_physical_radius(&self, radius: &mut f32, center: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_physical_radius(self, radius, center)
    }
    fn get_mass(&self) -> f32 {
        liberty_game::common::linked_space_object_get_mass(self)
    }
    fn is_targetable(&self) -> bool {
        liberty_game::common::linked_space_object_is_targetable(self)
    }
    fn is_dying(&self) -> bool {
        liberty_game::common::linked_space_object_is_dying(self)
    }
    fn get_status(&self, hit_points: &mut f32) {
        liberty_game::common::linked_space_object_get_status(self, hit_points)
    }
    fn get_status_max_hit_points(&self, hit_points: &mut f32, max_hit_points: &mut f32) {
        liberty_game::common::linked_space_object_get_status_max_hit_points(
            self,
            hit_points,
            max_hit_points,
        )
    }
    fn get_shield_status(&self, health: &mut f32) {
        liberty_game::common::linked_space_object_get_shield_status(self, health)
    }
    fn get_shield_status_max_health(&self, health: &mut f32, max_health: &mut f32) -> ObjectResult {
        liberty_game::common::linked_space_object_get_shield_status_max_health(
            self, health, max_health,
        )
    }
    fn get_throttle(&self, throttle: &mut f32) {
        liberty_game::common::linked_space_object_get_throttle(self, throttle)
    }
    fn get_axis_throttle(&self, throttle: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_axis_throttle(self, throttle)
    }
    fn get_nudge_vector(&self, nudge: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_nudge_vector(self, nudge)
    }
    fn get_strafe_direction(&self, direction: &mut StrafeDirection) -> ObjectResult {
        liberty_game::common::linked_space_object_get_strafe_direction(self, direction)
    }
    fn is_cruise_active(&self, active: &mut bool) -> ObjectResult {
        liberty_game::common::linked_space_object_is_cruise_active(self, active)
    }
    fn is_cruise_active_charging(&self, active: &mut bool, charging: &mut bool) {
        liberty_game::common::linked_space_object_is_cruise_active_charging(self, active, charging)
    }
    fn are_thrusters_active(&self, active: &mut bool) {
        liberty_game::common::linked_space_object_are_thrusters_active(self, active)
    }
    fn get_attitude_towards(
        &self,
        attitude: &mut f32,
        other: Option<&Rc<dyn ReadOnlySpaceObject>>,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_attitude_towards(self, attitude, other)
    }
    fn get_attitude_towards_symmetrical(
        &self,
        attitude: &mut f32,
        other: Option<&Rc<dyn ReadOnlySpaceObject>>,
        other_attitude: &mut f32,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_attitude_towards_symmetrical(
            self,
            attitude,
            other,
            other_attitude,
        )
    }
    fn get_target(&self, target: &mut Option<Rc<dyn SpaceObject>>) -> ObjectResult {
        liberty_game::common::linked_space_object_get_target(self, target)
    }
    fn get_subtarget(&self, sub_object_id: &mut u16) {
        liberty_game::common::linked_space_object_get_subtarget(self, sub_object_id)
    }
    fn query_object_type(&self, r#type: &mut ObjectType) -> ObjectResult {
        *r#type = ObjectType::Asteroid;
        ObjectResult::Ok
    }
    fn get_base(&self, base: &mut BaseId) {
        liberty_game::common::linked_space_object_get_base(self, base)
    }
    fn get_dock_target(&self, target: &mut BaseId) {
        liberty_game::common::linked_space_object_get_dock_target(self, target)
    }
    fn get_scanner_interference(&self) -> f32 {
        liberty_game::common::linked_space_object_get_scanner_interference(self)
    }
    fn enumerate_cargo(&self, enumerator: &Rc<dyn ReadOnlySpaceObjectCargoEnumerator>) {
        liberty_game::common::linked_space_object_enumerate_cargo(self, enumerator)
    }
    fn get_formation_offset(&self, offset: &mut Vector) {
        liberty_game::common::linked_space_object_get_formation_offset(self, offset)
    }
    fn get_formation_leader(&self, leader: &mut Option<Rc<dyn SpaceObject>>) {
        liberty_game::common::linked_space_object_get_formation_leader(self, leader)
    }
    fn get_follow_offset(&self, offset: &mut Vector) {
        liberty_game::common::linked_space_object_get_follow_offset(self, offset)
    }
    fn get_follow_leader(&self, leader: &mut Option<Rc<dyn SpaceObject>>) {
        liberty_game::common::linked_space_object_get_follow_leader(self, leader)
    }
    fn is_player(&self) -> bool {
        liberty_game::common::linked_space_object_is_player(self)
    }
    fn get_hardpoint_orientation(
        &self,
        name: Option<&str>,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_hardpoint_orientation(
            self,
            name,
            position,
            orientation,
        )
    }
    fn has_dock_hardpoints(&self) -> bool {
        liberty_game::common::linked_space_object_has_dock_hardpoints(self)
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
        liberty_game::common::linked_space_object_get_dock_hardpoints(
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
        liberty_game::common::linked_space_object_get_time_to_accelerate(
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
        liberty_game::common::linked_space_object_get_distance_traveled(
            self,
            throttle,
            start_speed,
            time,
            thrust,
        )
    }
    fn get_projected_throttle(&self, speed: f32, thrust: MotionEstimateThrustEquipType) -> f32 {
        liberty_game::common::linked_space_object_get_projected_throttle(self, speed, thrust)
    }
    fn get_speed(&self, throttle: f32, thrust: MotionEstimateThrustEquipType) -> f32 {
        liberty_game::common::linked_space_object_get_speed(self, throttle, thrust)
    }
    fn get_initial_speed_to_coast_distance(&self, distance: f32, cruise: bool) -> f32 {
        liberty_game::common::linked_space_object_get_initial_speed_to_coast_distance(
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
        liberty_game::common::linked_space_object_get_time_to_accelerate_angularly(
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
        liberty_game::common::linked_space_object_get_angular_distance_traveled_throttle_x_throttle_y(self, throttle_x, throttle_y, start_speed, time)
    }
    fn get_angular_distance_traveled(&self, throttle_z: f32, start_speed: f32, time: f32) -> f32 {
        liberty_game::common::linked_space_object_get_angular_distance_traveled(
            self,
            throttle_z,
            start_speed,
            time,
        )
    }
    fn get_angular_speed_xy(&self, throttle_x: f32, throttle_y: f32) -> f32 {
        liberty_game::common::linked_space_object_get_angular_speed_xy(self, throttle_x, throttle_y)
    }
    fn get_angular_speed_z(&self, throttle_z: f32) -> f32 {
        liberty_game::common::linked_space_object_get_angular_speed_z(self, throttle_z)
    }
    fn get_projected_axis_throttle_xy(&self, speed: f32) -> f32 {
        liberty_game::common::linked_space_object_get_projected_axis_throttle_xy(self, speed)
    }
    fn get_max_bank_angle(&self) -> f32 {
        liberty_game::common::linked_space_object_get_max_bank_angle(self)
    }
    fn get_scanlist(
        &self,
        list: &mut Option<Rc<ScanList>>,
        types: ObjectTypeSet,
        all: bool,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_scanlist(self, list, types, all)
    }
    fn get_target_lead_fire_position(&self, gun: u16, position: &mut Vector) {
        liberty_game::common::linked_space_object_get_target_lead_fire_position(self, gun, position)
    }
    fn is_pointing_at(&self, pointing: &mut bool, gun: u16, tolerance: f32) {
        liberty_game::common::linked_space_object_is_pointing_at(self, pointing, gun, tolerance)
    }
    fn can_point_at(&self, can: &mut bool, gun: u16, position: Vector, tolerance: f32) {
        liberty_game::common::linked_space_object_can_point_at(self, can, gun, position, tolerance)
    }
    fn find_equipment(&self, ids: &mut [u16], max_ids: u32, types: EquipType) -> ObjectResult {
        liberty_game::common::linked_space_object_find_equipment(self, ids, max_ids, types)
    }
    fn get_equipment_status(&self, status: &mut EquipStatus, id: u16) -> ObjectResult {
        liberty_game::common::linked_space_object_get_equipment_status(self, status, id)
    }
    fn get_equipment_value(
        &self,
        value: &mut EquipmentValue,
        id: u16,
        r#type: EquipmentValueType,
        time: f32,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_equipment_value(self, value, id, r#type, time)
    }
    fn scan_cargo(
        &self,
        scanner: &Rc<dyn SpaceObject>,
        cargo: &Rc<EquipmentItemVector>,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_scan_cargo(self, scanner, cargo)
    }
    fn get_lane_direction(&self, transform: Transform, forward: &mut bool) -> ObjectResult {
        liberty_game::common::linked_space_object_get_lane_direction(self, transform, forward)
    }
    fn get_ring_side(&self, transform: Transform, side: &mut bool) {
        liberty_game::common::linked_space_object_get_ring_side(self, transform, side)
    }
    fn traverse_rings(&self, ring: &mut ObjectId, forward: bool) -> ObjectResult {
        liberty_game::common::linked_space_object_traverse_rings(self, ring, forward)
    }
    fn is_using_tradelane(&self, using_lane: &mut bool) {
        liberty_game::common::linked_space_object_is_using_tradelane(self, using_lane)
    }
    fn get_lane_start(
        &self,
        lane: Option<&Rc<dyn ReadOnlySpaceObject>>,
        start: &mut Option<Rc<dyn ReadOnlySpaceObject>>,
        position: &mut Vector,
        direction: &mut Vector,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_lane_start(
            self, lane, start, position, direction,
        )
    }
    fn generate_follow_offset(
        &self,
        leader: Option<&Rc<dyn ReadOnlySpaceObject>>,
        offset: &mut Transform,
    ) -> bool {
        liberty_game::common::linked_space_object_generate_follow_offset(self, leader, offset)
    }
    fn get_atmosphere_range(&self, range: &mut f32) {
        liberty_game::common::linked_space_object_get_atmosphere_range(self, range)
    }
    fn get_toughness(&self) -> i32 {
        liberty_game::common::linked_space_object_get_toughness(self)
    }
    fn get_behavior_id(&self) -> BehaviorType {
        liberty_game::common::linked_space_object_get_behavior_id(self)
    }
    fn get_formation_followers(
        &self,
        followers: &mut [Option<Rc<dyn SpaceObject>>],
        max_followers: u32,
    ) -> i32 {
        liberty_game::common::linked_space_object_get_formation_followers(
            self,
            followers,
            max_followers,
        )
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        liberty_game::common::linked_space_object_get_common_object(self)
    }
    fn as_space_object(&self) -> Option<Rc<dyn SpaceObject>> {
        Some(self.rc())
    }
}

impl SpaceObject for ClientAsteroidDynamicAsteroid {
    fn space_object_base(&self) -> &SpaceObjectBase {
        &self.base.base.base
    }
    fn space_object_rc(&self) -> Rc<dyn SpaceObject> {
        self.rc()
    }
    fn set_throttle(&self, throttle: f32) {
        crate::flight::client_game_object_set_throttle(self, throttle)
    }
    fn set_axis_throttle(&self, throttle: Vector) {
        crate::flight::client_game_object_set_axis_throttle(self, throttle)
    }
    fn set_nudge_vector(&self, nudge: Vector) {
        crate::flight::client_game_object_set_nudge_vector(self, nudge)
    }
    fn set_strafe_direction(&self, direction: StrafeDirection) {
        crate::flight::client_game_object_set_strafe_direction(self, direction)
    }
    fn set_formation_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_set_formation_leader(self, leader)
    }
    fn set_formation_offset(&self, offset: Vector) {
        crate::flight::client_game_object_set_formation_offset(self, offset)
    }
    fn add_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_add_formation_follower(self, follower)
    }
    fn remove_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_remove_formation_follower(self, follower)
    }
    fn get_formation_follower_count(&self) -> i32 {
        crate::flight::client_game_object_get_formation_follower_count(self)
    }
    fn set_follow_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_set_follow_leader(self, leader)
    }
    fn set_follow_offset(&self, offset: Vector) {
        crate::flight::client_game_object_set_follow_offset(self, offset)
    }
    fn add_follow_follower(&self, follower: &Rc<dyn SpaceObject>) {
        crate::flight::client_game_object_add_follow_follower(self, follower)
    }
    fn remove_follow_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_remove_follow_follower(self, follower)
    }
    fn fire_weapons(&self, guns: &[u16], count: u32, target: Option<Vector>, client: ClientId) {
        crate::flight::client_game_object_fire_weapons(self, guns, count, target, client)
    }
    fn jettison_cargo(&self, id: u16, count: u32, client: ClientId) {
        crate::flight::client_game_object_jettison_cargo(self, id, count, client)
    }
    fn tractor_objects(&self, tractor: u16, objects: &[Rc<dyn SpaceObject>], client: ClientId) {
        crate::flight::client_game_object_tractor_objects(self, tractor, objects, client)
    }
    fn tractor_single(
        &self,
        tractor: u16,
        object: Option<&Rc<dyn SpaceObject>>,
        client: ClientId,
    ) -> ObjectResult {
        crate::flight::client_game_object_tractor_single(self, tractor, object, client)
    }
    fn set_gun_target(
        &self,
        gun: u16,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    ) {
        crate::flight::client_game_object_set_gun_target(self, gun, target, sub_object_id, client)
    }
    fn set_target(
        &self,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    ) {
        crate::flight::client_game_object_set_target(self, target, sub_object_id, client)
    }
    fn toggle_item(&self, id: u16, activate: bool, client: ClientId) {
        crate::flight::client_game_object_toggle_item(self, id, activate, client)
    }
    fn toggle_cruise(&self, activate: bool, disrupted: bool, client: ClientId) {
        crate::flight::client_game_object_toggle_cruise(self, activate, disrupted, client)
    }
    fn toggle_thrusters(&self, activate: bool, client: ClientId) {
        crate::flight::client_game_object_toggle_thrusters(self, activate, client)
    }
    fn use_item(&self, id: u16, count: u32, client: ClientId) -> ObjectResult {
        crate::flight::client_game_object_use_item(self, id, count, client)
    }
    fn request_event(
        &self,
        r#type: ShipRequest,
        target: ObjectId,
        next_ring: ObjectId,
        no_timeout: bool,
        callback: Option<Rc<dyn IRequestCallback>>,
    ) {
        crate::flight::client_game_object_request_event(
            self, r#type, target, next_ring, no_timeout, callback,
        )
    }
    fn request_cancel(&self, r#type: ShipRequest, target: ObjectId) {
        crate::flight::client_game_object_request_cancel(self, r#type, target)
    }
    fn go_tradelane(
        &self,
        entrance: Option<&Rc<dyn ReadOnlySpaceObject>>,
        exit: Option<&Rc<dyn ReadOnlySpaceObject>>,
        instant: bool,
    ) -> ObjectResult {
        crate::flight::client_game_object_go_tradelane(self, entrance, exit, instant)
    }
    fn stop_tradelane(&self) {
        crate::flight::client_game_object_stop_tradelane(self)
    }
    fn request_dock_cancel(&self, reason: DockCancelReason) {
        crate::flight::client_game_object_request_dock_cancel(self, reason)
    }
    fn report_launch_complete(&self, from: ObjectId) {
        crate::flight::client_game_object_report_launch_complete(self, from)
    }
    fn report_jump_in_complete(&self, system_id: SystemId) {
        crate::flight::client_game_object_report_jump_in_complete(self, system_id)
    }
}

impl LinkedSpaceObject for ClientAsteroidDynamicAsteroid {
    fn linked_space_object_base(&self) -> &LinkedSpaceObjectBase {
        &self.base.base
    }
    fn linked_space_object_rc(&self) -> Rc<dyn LinkedSpaceObject> {
        self.rc()
    }
    fn destruct_default(&self) {
        self.effect.delete();
        crate::flight::client_game_object_destruct_default(self);
    }
    fn wrapper_of<'a>(
        &self,
        common: &'a Rc<dyn GameObject>,
    ) -> &'a RefCell<Option<Weak<dyn LinkedSpaceObject>>> {
        crate::flight::client_game_object_wrapper_of(self, common)
    }
}

impl ClientGameObject for ClientAsteroidDynamicAsteroid {
    fn client_game_object_base(&self) -> &ClientGameObjectBase {
        &self.base
    }
    fn client_game_object_rc(&self) -> Rc<dyn ClientGameObject> {
        self.rc()
    }
    fn find_common_object(&self, _id: ObjectId) -> bool {
        false
    }
    fn make_common_object(&self, archetype: &Rc<dyn ArchetypeRoot>) {
        self.create_common_object(GameObjectClass::DynamicAsteroid, archetype);
        self.required_common_object().open(archetype.clone());
    }
    fn collide(
        &self,
        contact: &Rc<CollisionContact>,
        other: &Rc<dyn ClientGameObject>,
        other_sub_object: u16,
    ) {
        other.hit_by_object(contact, other_sub_object, &self.client_game_object_rc());
        if !self.alive.get() {
            return;
        }
        let Some(projectile) = other
            .linked_space_object_base()
            .link
            .common_object()
            .and_then(|object| object.as_projectile())
        else {
            return;
        };
        self.explode(Some(contact.position.get()));
        if projectile.projectile_base().owner.get() != Player::ship_id() {
            return;
        }
        let Some(manager) = &self.manager else {
            return;
        };
        let common_field = manager
            .common_field
            .clone()
            .expect("The dynamic asteroids have no field.");
        let Some(loot_zone) = common_field.get_lootable_zone(manager.camera_position.get()) else {
            return;
        };
        if let Some(loot) = loot_zone.get_lootable()
            && SpaceRandom::next_fraction()
                < f64::from(1.0 / loot.dynamic_loot_difficulty.get() as f32)
        {
            let minimum = loot.dynamic_loot_count_min.get() as f32;
            let range = loot.dynamic_loot_count_max.get() as f32 - minimum;
            let scale = manager.inverse_density.get();
            let count = FloatConversion::float_to_int(
                GameRandom::next_single() * scale * range + minimum + 0.5,
            );
            ClientMain::server().mine_asteroid(
                CurrentSystem::get_id(),
                self.get_position(),
                ArchetypeId::new(loot.dynamic_loot_container.get().id),
                ArchetypeId::new(loot.dynamic_loot_commodity.get().id),
                count as u32,
            );
        }
    }
    fn explode(&self, position: Option<Vector>) {
        let base = self.client_game_object_base();
        self.alive.set(false);
        self.set_collisions(false);
        base.effects.remove(&self.effect);
        let point = position.unwrap_or_else(|| self.get_position());
        let explosion = base.explosion.borrow().clone();
        if let Some(explosion) = explosion {
            if explosion.process.get() != ExplosionProcess::None {
                Log::warning("Explosion process for dynamic asteroid should be set to NONE");
                return;
            }
            base.actions.add(Some(&ExplosionAction::create(
                &explosion,
                &self.client_game_object_rc(),
                point,
            )));
        }
    }
}

impl IWatchable for ClientAsteroidDynamicAsteroid {
    fn watchable_state(&self) -> Rc<WatchableState> {
        liberty_game::common::space_object_watchable_state(self)
    }
}

impl ICommonObjectLink for ClientAsteroidDynamicAsteroid {
    fn link(&self) -> Rc<CommonObjectLink> {
        liberty_game::common::linked_space_object_link(self)
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        liberty_game::common::linked_space_object_get_common_object(self)
    }
}
