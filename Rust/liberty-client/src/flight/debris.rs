use crate::flight::ClientGameObject;
use crate::flight::ClientGameObjectBase;
use crate::flight::CreateEffectFactory;
use crate::flight::CurrentSystem;
use crate::flight::DebrisDeath;
use crate::flight::DebrisType;
use crate::flight::ExplosionAction;
use crate::flight::ExplosionResources;
use crate::flight::LodLevel;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectLod;
use crate::flight::SpaceRandom;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeExplosion;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::BaseId;
use liberty_game::common::ClientId;
use liberty_game::common::CommonObjectLink;
use liberty_game::common::DockCancelReason;
use liberty_game::common::EquipStatus;
use liberty_game::common::EquipType;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::EquipmentValue;
use liberty_game::common::EquipmentValueType;
use liberty_game::common::GameObject;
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
use liberty_game::common::OrientationMatrices;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemCreateParameters;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::ReadOnlySpaceObjectBase;
use liberty_game::common::ReadOnlySpaceObjectCargoEnumerator;
use liberty_game::common::ScanList;
use liberty_game::common::SpaceObject;
use liberty_game::common::SpaceObjectBase;
use liberty_game::common::StrafeDirection;
use liberty_game::common::SystemId;
use liberty_game::common::TerminalType;
use liberty_game::common::UpdateLevel;
use liberty_game::common::WatchableState;
use liberty_game::common::ai::BehaviorType;
use liberty_game::server::space::ShipRequest;
use liberty_game::server::space::link_owner;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Debris {
    pub this: Weak<Self>,
    pub base: ClientGameObjectBase,
    pub death_method: Cell<DebrisDeath>,
    pub lifetime_min: Cell<f32>,
    pub lifetime_max: Cell<f32>,
    pub debris_explosion: RefCell<Option<Rc<ArchetypeExplosion>>>,
    pub lifetime_left: Cell<f32>,
    pub visible: Cell<bool>,
}

impl Debris {
    pub fn new() -> Rc<Self> {
        link_owner(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientGameObjectBase::new(ObjectKind::Object),
            death_method: Cell::new(Default::default()),
            lifetime_min: Cell::new(0.0),
            lifetime_max: Cell::new(0.0),
            debris_explosion: RefCell::new(None),
            lifetime_left: Cell::new(0.0),
            visible: Cell::new(true),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn create(
        part: Option<&Rc<dyn GameObject>>,
        r#type: &Rc<DebrisType>,
    ) -> Rc<dyn ClientGameObject> {
        let debris = Self::new();
        ICommonObjectLink::set_common_object(&*debris, part.cloned());
        debris.initialize(r#type);
        let debris = debris.client_game_object_rc();
        ObjectDatabase::add(&debris);
        debris
    }
    pub fn create_archetype_position(
        archetype: &Rc<dyn ArchetypeRoot>,
        r#type: &Rc<DebrisType>,
        position: Vector,
    ) -> Rc<dyn ClientGameObject> {
        let debris = Self::new();
        archetype.load();
        archetype.required_client_object().load();
        debris.make_common_object(archetype);
        archetype.release();

        let common_object = debris.required_common_object();
        common_object.set_position(position);

        let parameters = PhysicsSystemCreateParameters::new();
        parameters.mass.set(1.0);
        parameters.system.set(CurrentSystem::get_id());
        PhysicsSystem::make_physical(common_object, &parameters);

        debris.initialize(r#type);
        let debris = debris.client_game_object_rc();
        ObjectDatabase::add(&debris);
        debris
    }
    pub fn initialize(&self, r#type: &Rc<DebrisType>) {
        crate::flight::client_game_object_on_created(self);

        self.death_method.set(r#type.death_method.get());
        self.lifetime_min.set(r#type.lifetime_min.get());
        self.lifetime_max.set(r#type.lifetime_max.get());

        let mut debris_explosion = None;
        if !r#type.explosion.get().is_empty() {
            debris_explosion = Archetype::get_explosion(r#type.explosion.get());
            if debris_explosion.is_some() {
                ExplosionResources::add_reference(debris_explosion.as_ref());
            }
        }
        *self.debris_explosion.borrow_mut() = debris_explosion;

        self.lifetime_left.set(SpaceRandom::range(
            self.lifetime_min.get(),
            self.lifetime_max.get(),
        ));

        let common_object = self.required_common_object();
        let physical = common_object.game_object_base().physical.borrow().is_some();
        if !r#type.trail.get().is_empty() {
            let center = if physical {
                common_object.get_center_of_mass()
            } else {
                self.get_position()
            };
            let transform = Transform::new(OrientationMatrices::look(self.get_velocity()), center);
            let transform = self.get_transform().inverse() * transform;
            CreateEffectFactory::basic().create_owner_engine_instance(
                r#type.trail.get(),
                Some(&self.space_object_rc()),
                self.get_instance().as_ref(),
                transform,
                None,
            );
        }

        if physical {
            let linear = r#type.linear_drag.get() / common_object.get_mass();
            let inertia = common_object.get_moment_of_inertia();
            let angular_drag = r#type.angular_drag.get();
            PhysicsSystem::set_damping(
                &common_object,
                linear,
                Vector::new(
                    angular_drag.x / inertia.x,
                    angular_drag.y / inertia.y,
                    angular_drag.z / inertia.z,
                ),
            );
        }

        let base = self.client_game_object_base();
        let (zone, immersion) = CurrentSystem::find_nebula(self.get_position(), None);
        base.zone_immersion.set(immersion);
        *base.zone.borrow_mut() = zone;
    }
}

impl ReadOnlySpaceObject for Debris {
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
        *r#type = ObjectType::Debris;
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

impl SpaceObject for Debris {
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

impl LinkedSpaceObject for Debris {
    fn linked_space_object_base(&self) -> &LinkedSpaceObjectBase {
        &self.base.base
    }
    fn linked_space_object_rc(&self) -> Rc<dyn LinkedSpaceObject> {
        self.rc()
    }
    fn destruct_default(&self) {
        let debris_explosion = self.debris_explosion.borrow().clone();
        if debris_explosion.is_some() {
            ExplosionResources::release(debris_explosion.as_ref());
        }
        crate::flight::client_game_object_destruct_default(self);
    }
    fn wrapper_of<'a>(
        &self,
        common: &'a Rc<dyn GameObject>,
    ) -> &'a RefCell<Option<Weak<dyn LinkedSpaceObject>>> {
        crate::flight::client_game_object_wrapper_of(self, common)
    }
}

impl ClientGameObject for Debris {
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
        self.create_common_object(GameObjectClass::Object, archetype);
        self.required_common_object().open(archetype.clone());
    }
    fn get_lod(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        forced: Option<&Rc<ObjectLod>>,
    ) -> Rc<ObjectLod> {
        let lod = crate::flight::client_game_object_get_lod(self, camera, forced);
        if lod.visibility.get() < Visibility::PartiallyVisible
            || lod.level.get() >= LodLevel::BeyondLodRange
        {
            self.visible.set(false);
        }
        lod
    }
    fn update(&self, delta: f32) {
        self.required_common_object()
            .update(delta, UpdateLevel::Full);
        crate::flight::client_game_object_update(self, delta);

        if self.lifetime_left.get() > 0.0 {
            self.lifetime_left.set(self.lifetime_left.get() - delta);
            if self.death_method.get() == DebrisDeath::Vanishing
                && !self.visible.get()
                && self.lifetime_max.get() - self.lifetime_left.get() > self.lifetime_min.get()
            {
                self.lifetime_left.set(0.0);
            }
            if self.lifetime_left.get() <= 0.0 {
                match self.death_method.get() {
                    DebrisDeath::Exploding => self.explode(None),
                    DebrisDeath::Vanishing => self.set_vanished(true),
                }
            }
        }
    }
    fn explode(&self, position: Option<Vector>) {
        let debris_explosion = self.debris_explosion.borrow().clone();
        if let Some(debris_explosion) = debris_explosion {
            let point = position.unwrap_or_else(|| self.get_position());
            self.client_game_object_base()
                .actions
                .add(Some(&ExplosionAction::create(
                    &debris_explosion,
                    &self.client_game_object_rc(),
                    point,
                )));
        } else {
            crate::flight::client_game_object_explode(self, position);
        }
    }
}

impl IWatchable for Debris {
    fn watchable_state(&self) -> Rc<WatchableState> {
        liberty_game::common::space_object_watchable_state(self)
    }
}

impl ICommonObjectLink for Debris {
    fn link(&self) -> Rc<CommonObjectLink> {
        liberty_game::common::linked_space_object_link(self)
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        liberty_game::common::linked_space_object_get_common_object(self)
    }
}
