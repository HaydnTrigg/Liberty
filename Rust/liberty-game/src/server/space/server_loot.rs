use crate::GameRandom;
use crate::common::Archetype;
use crate::common::ArchetypeClassType;
use crate::common::ArchetypeCommodity;
use crate::common::ArchetypeRoot;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::CommonObjectLink;
use crate::common::DamageCause;
use crate::common::DamageEntrySubObjectFate;
use crate::common::DamageList;
use crate::common::DockCancelReason;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::EquipmentItemVector;
use crate::common::EquipmentValue;
use crate::common::EquipmentValueType;
use crate::common::GameConstants;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::ICommonObjectLink;
use crate::common::IRequestCallback;
use crate::common::IWatchable;
use crate::common::IdMaker;
use crate::common::LinkedSpaceObject;
use crate::common::LinkedSpaceObjectBase;
use crate::common::Loot;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::RandomPoints;
use crate::common::ReadOnlySpaceObject;
use crate::common::ReadOnlySpaceObjectBase;
use crate::common::ReadOnlySpaceObjectCargoEnumerator;
use crate::common::ScanList;
use crate::common::SpaceObject;
use crate::common::SpaceObjectBase;
use crate::common::SpaceObjectDatabase;
use crate::common::SpaceObjectDatabaseIterator;
use crate::common::StrafeDirection;
use crate::common::SubObjectIds;
use crate::common::SystemId;
use crate::common::TerminalType;
use crate::common::UpdateLevel;
use crate::common::WatchableState;
use crate::common::ai::BehaviorType;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::DestroyType;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::space::ExplosionDamageEvent;
use crate::server::space::LootKind;
use crate::server::space::LootLaunch;
use crate::server::space::ServerObject;
use crate::server::space::ServerObjectBase;
use crate::server::space::ShipRequest;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerLoot {
    pub this: Weak<Self>,
    pub base: ServerObjectBase,
    pub check_timer: Cell<f32>,
    pub life_left: Cell<f32>,
    pub decayed_hit_points: Cell<f32>,
}

impl ServerLoot {
    pub const LOOT_CHECK_TIME: f32 = 3.0;
    pub const LOOT_DROP_SPEED: f32 = 10.0;
    pub const MAX_DROPPED: i32 = 5;
    pub fn new() -> Rc<Self> {
        crate::server::space::link_owner(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerObjectBase::new(),
            check_timer: Cell::new(0.0),
            life_left: Cell::new(0.0),
            decayed_hit_points: Cell::new(0.0),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn common_loot(&self) -> Rc<Loot> {
        (self.common_simple_object() as Rc<dyn Any>)
            .downcast::<Loot>()
            .expect("Unable to cast the object to loot.")
    }
    pub fn update_decay(&self, delta: f32) {
        let loot = self.common_loot();
        let contents = loot.required_contents();
        if contents.get_class_type() != ArchetypeClassType::Commodity {
            return;
        }

        let commodity = (contents.clone() as Rc<dyn Any>)
            .downcast::<ArchetypeCommodity>()
            .expect("Unable to cast the contents to a commodity.");
        let loss = commodity.get_decay_per_second() * delta;
        if loss <= 0.0 {
            return;
        }

        self.decayed_hit_points
            .set(self.decayed_hit_points.get() + loss);
        let contents_hit_points = contents.archetype_root_base().hit_points.get();
        if self.decayed_hit_points.get() > contents_hit_points {
            if loot.units.get() == 1 {
                self.object_destroyed(DestroyType::Fuse, self.get_id());
                return;
            }

            {
                let damage = DamageList::new();
                damage.cause.set(DamageCause::Decay);
                damage.add_damage_entry(SubObjectIds::POWER, 0.0, DamageEntrySubObjectFate::Alive);
                self.apply_damage_list(&damage);
            }
            self.decayed_hit_points
                .set(self.decayed_hit_points.get() - contents_hit_points);
        }
    }
    pub fn explode(&self) {
        let archetype = self.common_simple_object().get_archetype();
        let explosion_archetype = archetype.archetype_root_base().explosion_archetype.get();
        if explosion_archetype.is_empty() {
            return;
        }

        let explosion = Archetype::get_explosion(explosion_archetype);
        if ServerObjectBase::is_damaging_explosion(explosion.as_ref()) {
            let event = ExplosionDamageEvent::new_explosion(
                explosion.expect("A damaging explosion exists."),
            );
            event.source_id.set(self.get_id());
            event.cause.set(DamageCause::Explosion);
            event.position.set(self.get_position());
            self.required_system().explosion(&event);
        }
    }
    pub fn drop_contents(&self) {
        let loot = self.common_loot();
        if loot.get_archetype().get_class_type() != ArchetypeClassType::CargoPod {
            return;
        }

        let mut units = loot.units.get();
        let per_loot = loot
            .required_contents()
            .archetype_equipment_base()
            .units_per_container
            .get();
        if units <= per_loot {
            return;
        }

        let mut drops: Vec<Rc<LootLaunch>> = Vec::new();
        let id_maker = IdMaker::get_instance();
        let mut count = 0;
        while units > 0 && count < ServerLoot::MAX_DROPPED {
            let launch = LootLaunch::new();
            drops.push(launch.clone());
            launch.id.set(id_maker.allocate_object_id());
            launch.set_contents(loot.required_contents());
            launch
                .contents_hit_points
                .set(loot.contents_hit_points.get());
            launch
                .units
                .set(if units > per_loot { per_loot } else { units });
            launch.set_crate(
                launch
                    .contents()
                    .get_loot_appearance()
                    .expect("The loot launch has no crate."),
            );
            launch
                .hit_points
                .set(launch.crate_().archetype_root_base().hit_points.get());
            launch.position.set(self.get_position());
            launch.orientation.set(self.get_orientation());

            let mut velocity = self.get_velocity();
            let speed = f64::from(GameRandom::next_single());
            velocity += RandomPoints::on_unit_sphere()
                * ((speed + speed) as f32)
                * ServerLoot::LOOT_DROP_SPEED;
            launch.velocity.set(velocity);

            let orientation = launch.orientation.get();
            let spin =
                orientation.get_i() * ((f64::from(GameRandom::next_single()) * 0.8 - 0.4) as f32);
            launch.angular_velocity.set(
                orientation.get_k() * ((f64::from(GameRandom::next_single()) * 0.8 - 0.4) as f32)
                    + spin,
            );

            units -= launch.units.get();
            count += 1;
        }

        if !drops.is_empty() {
            self.required_system().create_loot(
                self.get_id(),
                LootKind::Dropped,
                &drops,
                drops.len() as u32,
            );
        }
    }
}

impl ReadOnlySpaceObject for ServerLoot {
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

impl SpaceObject for ServerLoot {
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

impl LinkedSpaceObject for ServerLoot {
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

impl ServerObject for ServerLoot {
    fn server_object_base(&self) -> &ServerObjectBase {
        &self.base
    }
    fn server_object_rc(&self) -> Rc<dyn ServerObject> {
        self.rc()
    }
    fn create_common_object(&self, archetype: &Rc<dyn ArchetypeRoot>) {
        self.linked_space_object_base()
            .link
            .set_common_object(Some(GameObjectBase::alloc(GameObjectClass::Loot)));
        let simple = self.common_simple_object();
        simple.open(archetype.clone());
        archetype.create_instance(Some(&(simple.clone() as Rc<dyn IInstanceHandler>)));
        let instance = simple.engine_object_base().instance.borrow().clone();
        if let Some(instance) = instance {
            instance.update_joints();
        }
    }
    fn link_common_object(&self, _id: ObjectId) {}
    fn object_destroyed(&self, r#type: DestroyType, killer: ObjectId) -> bool {
        let message = ObjectDestroyedMessage::new();
        message.object.set(self.get_id());
        message.killer.set(killer);
        message.system.set(self.required_system().get_id());
        message.r#type.set(r#type);
        message.owner_player.set(ClientId::none());
        message.position.set(self.get_position());
        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));

        crate::server::space::server_object_object_destroyed(self, r#type, killer);
        if r#type == DestroyType::Fuse {
            self.explode();
            self.drop_contents();
        }
        true
    }
    fn update(&self, delta: f32) -> bool {
        if !crate::server::space::server_object_update(self, delta) {
            return false;
        }

        let level = if self.common_simple_object().get_owner_player() == ClientId::none() {
            UpdateLevel::Full
        } else {
            UpdateLevel::Dumb
        };
        self.common_simple_object().update(delta, level);
        self.update_decay(delta);
        if self.is_dead() {
            return false;
        }

        if !self.is_invulnerable() {
            self.check_timer.set(self.check_timer.get() + delta);
            self.life_left.set(self.life_left.get() - delta);
            if self.check_timer.get() > ServerLoot::LOOT_CHECK_TIME {
                let radius_squared =
                    GameConstants::loot_unseen_radius() * GameConstants::loot_unseen_radius();
                let iterator = SpaceObjectDatabaseIterator::new();
                *iterator.node.borrow_mut() = None;
                *iterator.list.borrow_mut() = None;
                iterator.types.set(ObjectTypeSet::ships());
                let system = self.required_system();
                let mut object = system.traverse(&iterator);
                while let Some(current) = object {
                    if current.is_player()
                        && (current.get_position() - self.get_position()).magnitude_squared()
                            < radius_squared
                    {
                        self.life_left.set(GameConstants::loot_unseen_life_time());
                    }
                    object = system.traverse(&iterator);
                }

                if self.life_left.get() < 0.0 {
                    self.object_destroyed(DestroyType::Vanish, self.get_id());
                } else {
                    self.check_timer.set(0.0);
                }
            }
        }
        !self.is_dead()
    }
    fn apply_damage_list(&self, damage: &Rc<DamageList>) {
        if self.is_applying_damage() {
            crate::server::space::report_nested_damage(self);
        }

        self.set_applying_damage(true);

        if !damage.damage_entries.borrow().is_empty() {
            let loot = self.common_loot();
            let entries = damage.damage_entries.borrow().clone();
            for entry in entries {
                if entry.sub_object_id == SubObjectIds::ROOT {
                    self.apply_damage_entry(entry);
                } else if entry.health > 0.0 {
                    loot.contents_hit_points.set(entry.health);
                } else {
                    loot.units.set(loot.units.get().wrapping_sub(1));
                    loot.contents_hit_points.set(
                        loot.required_contents()
                            .archetype_root_base()
                            .hit_points
                            .get(),
                    );
                }
            }
            self.required_system()
                .damage_applied(&self.server_object_rc(), damage);
        }

        if damage.is_destroyed() && !self.ignores_damage(damage) && !self.is_dead() {
            self.object_destroyed(DestroyType::Fuse, damage.inflictor_id.get());
        }

        self.set_applying_damage(false);
    }
    fn get_object_type(&self) -> ObjectType {
        ObjectType::Loot
    }
}

impl IWatchable for ServerLoot {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::space_object_watchable_state(self)
    }
}

impl ICommonObjectLink for ServerLoot {
    fn link(&self) -> Rc<CommonObjectLink> {
        crate::common::linked_space_object_link(self)
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        crate::common::linked_space_object_get_common_object(self)
    }
}
