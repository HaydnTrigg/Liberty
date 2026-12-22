use crate::GameRandom;
use crate::common::Archetype;
use crate::common::ArchetypeRoot;
use crate::common::ArchetypeShip;
use crate::common::BaseId;
use crate::common::BayState;
use crate::common::BehaviorEvent;
use crate::common::BehaviorEventBase;
use crate::common::CargoEquip;
use crate::common::ClientId;
use crate::common::CollisionGroupTraverser;
use crate::common::CommonObjectLink;
use crate::common::DamageCause;
use crate::common::DamageEntrySubObjectFate;
use crate::common::DamageList;
use crate::common::DockCancelReason;
use crate::common::EngineEquip;
use crate::common::EngineObject;
use crate::common::Equip;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemVector;
use crate::common::EquipmentValue;
use crate::common::EquipmentValueType;
use crate::common::EquippedObject;
use crate::common::FormationRequestResult;
use crate::common::GameConstants;
use crate::common::GameMode;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::GoodList;
use crate::common::Hierarchy;
use crate::common::ICommonObjectLink;
use crate::common::IRequestCallback;
use crate::common::IWatchable;
use crate::common::IdMaker;
use crate::common::IdString;
use crate::common::LinkedSpaceObject;
use crate::common::LinkedSpaceObjectBase;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::ReadOnlySpaceObject;
use crate::common::ReadOnlySpaceObjectBase;
use crate::common::ReadOnlySpaceObjectCargoEnumerator;
use crate::common::ScanList;
use crate::common::Ship;
use crate::common::SimpleObject;
use crate::common::SpaceObject;
use crate::common::SpaceObjectBase;
use crate::common::StrafeDirection;
use crate::common::SubObjectIds;
use crate::common::SubObjectIdsEquipmentIdMaker;
use crate::common::SystemId;
use crate::common::TerminalType;
use crate::common::UpdateLevel;
use crate::common::WatchableState;
use crate::common::Watcher;
use crate::common::ai::BehaviorType;
use crate::common::ai::DyingEvent;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::DestroyType;
use crate::server::DockHostResponse;
use crate::server::InvincibilityReason;
use crate::server::ServerModule;
use crate::server::StarSystem;
use crate::server::messages::DockCancelMessage;
use crate::server::messages::DockRequestMessage;
use crate::server::messages::FormationCancelMessage;
use crate::server::messages::FormationRequestMessage;
use crate::server::messages::JettisonMessage;
use crate::server::messages::JumpInCompleteMessage;
use crate::server::messages::LaneCancelMessage;
use crate::server::messages::LaneRequestMessage;
use crate::server::messages::LaunchCompleteMessage;
use crate::server::messages::ShipRequestMessage;
use crate::server::space::DamageHit;
use crate::server::space::ExplosionDamageEvent;
use crate::server::space::Invulnerability;
use crate::server::space::LootKind;
use crate::server::space::LootLaunch;
use crate::server::space::MunitionImpact;
use crate::server::space::ServerEquippedObject;
use crate::server::space::ServerEquippedObjectBase;
use crate::server::space::ServerObject;
use crate::server::space::ServerObjectBase;
use crate::server::space::ServerSpace;
use crate::server::space::ShipRequest;
use crate::server::space::equipment_list;
use crate::server::space::same_space_object;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerShip {
    pub this: Weak<Self>,
    pub base: ServerEquippedObjectBase,
    pub jump_gate: Cell<ObjectId>,
    pub jump_timer: Cell<f32>,
    pub request_pending: Cell<bool>,
    pub request_callback: RefCell<Option<Rc<dyn IRequestCallback>>>,
    pub jettisoned: RefCell<Vec<Rc<EquipmentItem>>>,
    pub jettison_timer: Cell<f32>,
    pub open_bays: Cell<i32>,
    pub launch_invulnerable: Cell<bool>,
    pub pending_zone_damage: Cell<f32>,
    pub time_in_space: Cell<f32>,
    pub equipment_id_maker: Rc<SubObjectIdsEquipmentIdMaker>,
}

impl ServerShip {
    pub const ZONE_DAMAGE_DELAY: f32 = 1.0;
    pub const ZONE_DAMAGE_MINIMUM: f32 = 0.01;
    pub fn new() -> Rc<Self> {
        crate::server::space::link_owner(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerEquippedObjectBase::new(),
            jump_gate: Cell::new(ObjectId::default()),
            jump_timer: Cell::new(0.0),
            request_pending: Cell::new(false),
            request_callback: RefCell::new(None),
            jettisoned: RefCell::new(Vec::new()),
            jettison_timer: Cell::new(0.0),
            open_bays: Cell::new(0),
            launch_invulnerable: Cell::new(false),
            pending_zone_damage: Cell::new(0.0),
            time_in_space: Cell::new(0.0),
            equipment_id_maker: SubObjectIdsEquipmentIdMaker::new(),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn common_ship(&self) -> Rc<Ship> {
        let common = self
            .linked_space_object_base()
            .link
            .common_object()
            .expect("The server object is linked to no ship.");
        (common as Rc<dyn Any>)
            .downcast::<Ship>()
            .expect("Unable to cast the object to a ship.")
    }
    pub fn initialize_equipment_ids(&self, maker: &Rc<SubObjectIdsEquipmentIdMaker>) {
        self.initialize_equipment();
        self.equipment_id_maker.copy_from(maker);
    }
    pub fn set_launch_invulnerable(&self) {
        if self.launch_invulnerable.get() {
            return;
        }
        self.launch_invulnerable.set(true);

        let invulnerability = Invulnerability {
            id: InvincibilityReason::Launch,
            invulnerable: true,
            player_proof: true,
            max_hit_points_loss: 0.0,
        };
        self.set_invulnerability(invulnerability);
    }
    pub fn update_zone_damage(&self, delta: f32) {
        if self.is_invulnerable() {
            return;
        }

        let ship = self.common_ship();
        let zone = ship
            .simple_object_base()
            .current_flight_zone
            .borrow()
            .clone();
        if let Some(zone) = zone {
            let damage = zone.get_damage();
            if damage > 0.0 {
                self.pending_zone_damage.set(
                    self.pending_zone_damage.get()
                        + damage * ship.simple_object_base().zone_immersion_factor.get() * delta,
                );
            }
        }

        self.time_in_space.set(self.time_in_space.get() + delta);
        if self.pending_zone_damage.get() != 0.0
            && self.time_in_space.get() > ServerShip::ZONE_DAMAGE_DELAY
        {
            let fraction = self.pending_zone_damage.get() / ship.get_total_max_hit_points();
            if fraction > ServerShip::ZONE_DAMAGE_MINIMUM {
                let damage = DamageList::new();
                damage.cause.set(DamageCause::Suicide);
                self.damage_relative(fraction, &damage);
                self.apply_damage_list(&damage);
                self.pending_zone_damage.set(0.0);
            }
        }
    }
    pub fn damage_relative(&self, fraction: f32, damage: &Rc<DamageList>) {
        let ship = self.common_ship();
        if fraction > 1.0 {
            self.damage_hull(self.common_equipped_object().get_hit_points(), damage);
            damage.destroyed.set(true);
            return;
        }

        self.damage_hull(ship.get_max_hit_points() * fraction, damage);

        if !damage.is_destroyed() {
            let types = EquipType(EquipType::Attached.0 & !EquipType::Shield.0);
            for equipment in
                equipment_list(&ship.equipped_object_base().equip_manager, types, false)
            {
                self.damage_equipment(
                    &equipment,
                    equipment.get_max_hit_points() * fraction,
                    damage,
                );
            }
        }

        if !damage.is_destroyed() {
            let traverser = CollisionGroupTraverser::new();
            let manager = ship.equipped_object_base().collision_group_manager.clone();
            let mut group = manager.traverse(&traverser);
            while let Some(current) = group {
                self.damage_collision_group(
                    &current,
                    current.get_max_hit_points() * fraction,
                    damage,
                );
                group = manager.traverse(&traverser);
            }
        }
    }
    pub fn update_jettison(&self, delta: f32) {
        if self.jettisoned.borrow().is_empty() {
            if self.jettison_timer.get() != 0.0 {
                self.jettison_timer.set(self.jettison_timer.get() - delta);
                if self.jettison_timer.get() <= 0.0 {
                    while self.open_bays.get() > 0 {
                        self.common_ship().close_bay();
                        self.open_bays.set(self.open_bays.get() - 1);
                    }
                    self.jettison_timer.set(0.0);
                }
            }
            return;
        }

        if self.jettison_timer.get() != 0.0 {
            self.jettison_timer.set(self.jettison_timer.get() - delta);
            if self.jettison_timer.get() <= 0.0 {
                self.jettison_timer.set(0.0);
            }
        }

        if self.jettison_timer.get() != 0.0 || self.common_ship().bay_state.get() != BayState::Open
        {
            return;
        }

        let item = self.jettisoned.borrow()[0].clone();

        let loot = LootLaunch::new();
        loot.id.set(IdMaker::get_instance().allocate_object_id());
        loot.set_contents(
            Archetype::get_equipment(item.get_archetype_id())
                .expect("The loot launch has no contents."),
        );
        loot.contents_hit_points
            .set(item.get_status() * loot.contents().archetype_root_base().hit_points.get());
        loot.set_crate(
            loot.contents()
                .get_loot_appearance()
                .expect("The loot launch has no crate."),
        );
        if loot.crate_().get_id() != loot.contents().get_id() {
            loot.hit_points
                .set(loot.crate_().archetype_root_base().hit_points.get());
        } else {
            loot.hit_points.set(loot.contents_hit_points.get());
        }

        let count = item.get_count();
        loot.units.set(count as u32);
        let mut position = loot.position.get();
        let mut orientation = loot.orientation.get();
        let mut velocity = loot.velocity.get();
        self.get_jettison_launch(&mut position, &mut orientation, &mut velocity);
        loot.position.set(position);
        loot.orientation.set(orientation);
        loot.velocity.set(velocity);

        let spin =
            orientation.get_i() * ((f64::from(GameRandom::next_single()) * 0.8 - 0.4) as f32);
        loot.angular_velocity.set(
            orientation.get_k() * ((f64::from(GameRandom::next_single()) * 0.8 - 0.4) as f32)
                + spin,
        );

        self.required_system().create_loot(
            self.get_id(),
            LootKind::Jettisoned,
            std::slice::from_ref(&loot),
            1,
        );
        item.set_count((count as u32).wrapping_sub(loot.units.get()) as i32);
        if item.get_count() == 0 {
            self.open_bays.set(self.open_bays.get() + 1);
            self.jettisoned.borrow_mut().remove(0);
        }
        self.jettison_timer.set(Ship::JETTISON_CLEARANCE_TIME);
    }
    pub fn get_jettison_launch(
        &self,
        position: &mut Vector,
        orientation: &mut Matrix3,
        velocity: &mut Vector,
    ) {
        let archetype = (self.common_ship().get_archetype() as Rc<dyn Any>)
            .downcast::<ArchetypeShip>()
            .expect("Unable to cast the archetype to a ship archetype.");
        let surface_name = archetype.bay_surface_hardpoint.borrow().value();
        let external_name = archetype.bay_external_hardpoint.borrow().value();
        let mut surface: Option<Rc<EngineInstance>> = None;
        let mut external: Option<Rc<EngineInstance>> = None;
        if Hierarchy::find_hardpoint(
            self.get_instance().as_ref(),
            Some(&surface_name),
            &mut surface,
        ) && Hierarchy::find_hardpoint(
            self.get_instance().as_ref(),
            Some(&external_name),
            &mut external,
        ) {
            Hierarchy::hardpoint_position_orientation(
                surface.as_ref(),
                Some(&surface_name),
                position,
                orientation,
            );
            let mut outside = Vector::default();
            Hierarchy::hardpoint_position(external.as_ref(), Some(&external_name), &mut outside);
            *velocity = outside - *position;
        } else {
            *position = self.common_ship().get_position();
            *orientation = self.common_ship().get_orientation();
            *velocity = -orientation.get_j();
        }

        velocity.resize(
            ((f64::from(GameRandom::next_single()) * 0.5 + 0.75)
                * f64::from(GameConstants::jettisoned_cargo_velocity())) as f32,
        );
        *velocity += self.get_velocity();
    }
    pub fn allocate_equipment_id(&self) -> u16 {
        if self.common_simple_object().get_owner_player() == ClientId::none() {
            return self.equipment_id_maker.create_equipment_id();
        }

        Log::error("ServerShip.AllocateEquipmentId: Player tried to allocate id!");
        SubObjectIds::NONE
    }
    pub fn dock_response(&self, r#type: ShipRequest, response: DockHostResponse, port: i32) {
        let callback = self.request_callback.borrow().clone();
        if let Some(callback) = callback {
            if !callback.dock_response(r#type, response, port) {
                self.end_request();
            }
            return;
        }

        let client = self.common_simple_object().get_owner_player();
        ServerModule::current().client().send_dock_response(
            client,
            self.get_id(),
            r#type,
            response,
            port,
        );
        self.request_pending
            .set(r#type == ShipRequest::Dock && response == DockHostResponse::DockInUse);
    }
    pub fn formation_response(&self, response: FormationRequestResult) {
        let callback = self.request_callback.borrow().clone();
        if let Some(callback) = callback {
            if !callback.formation_response(response) {
                self.end_request();
            }
            return;
        }

        let client = self.common_simple_object().get_owner_player();
        ServerModule::current()
            .client()
            .send_formation_response(client, self.get_id(), response);
        self.request_pending.set(false);
    }
    fn end_request(&self) {
        *self.request_callback.borrow_mut() = None;
        self.request_pending.set(false);
    }
    pub fn tell_followers(followers: &[Rc<Watcher<Rc<dyn SpaceObject>>>], leader: ObjectId) {
        for watcher in followers {
            let Some(follower) = watcher.get() else {
                continue;
            };
            if follower.is_player() {
                continue;
            }

            let server = (follower as Rc<dyn Any>)
                .downcast::<ServerShip>()
                .expect("Unable to cast the follower to a server ship.");
            let ship = (server.common_simple_object() as Rc<dyn Any>)
                .downcast::<Ship>()
                .expect("Unable to cast the object to a ship.");
            if let Some(behavior) = ship.get_behavior_interface() {
                let dying = Rc::new_cyclic(|weak| DyingEvent {
                    this: weak.clone(),
                    base: BehaviorEventBase::new(),
                    ship: leader,
                });
                behavior.receive(&(dying as Rc<dyn BehaviorEvent>));
            }
        }
    }
    fn require_ring(ring: Option<&Rc<dyn ReadOnlySpaceObject>>) -> Rc<dyn ReadOnlySpaceObject> {
        ring.cloned().expect("The trade lane has no ring.")
    }
}

impl ReadOnlySpaceObject for ServerShip {
    fn read_only_space_object_base(&self) -> &ReadOnlySpaceObjectBase {
        &self.base.base.base.base.base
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
        crate::server::space::server_equipped_object_is_dying(self)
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

impl SpaceObject for ServerShip {
    fn space_object_base(&self) -> &SpaceObjectBase {
        &self.base.base.base.base
    }
    fn space_object_rc(&self) -> Rc<dyn SpaceObject> {
        self.rc()
    }
    fn set_throttle(&self, throttle: f32) {
        self.common_ship().set_throttle(throttle);
    }
    fn set_axis_throttle(&self, throttle: Vector) {
        self.common_ship().steering.set_axis_throttle(throttle);
    }
    fn set_nudge_vector(&self, nudge: Vector) {
        self.common_ship().set_nudge_vector(nudge);
    }
    fn set_strafe_direction(&self, direction: StrafeDirection) {
        if self.common_ship().get_strafe_direction() != direction {
            for engine in equipment_list(
                &self.common_ship().equipped_object_base().equip_manager,
                EquipType::Engine,
                false,
            ) {
                if !engine.is_active() {
                    self.toggle_item(engine.get_id(), true, ClientId::none());
                }
            }
            self.common_ship().set_strafe_direction(direction);
        }
    }
    fn set_formation_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        self.common_ship().formation_leader.copy_from(leader);

        let client = self.common_simple_object().get_owner_player();
        if client != ClientId::none() {
            let mut offset = Vector::default();
            self.get_formation_offset(&mut offset);
            ServerModule::current().client().send_formation_update(
                client,
                leader
                    .map(|leader| leader.get_id())
                    .unwrap_or(ObjectId::none()),
                &mut offset,
            );
        }
    }
    fn set_formation_offset(&self, offset: Vector) {
        self.common_ship().formation_offset.set(offset);

        let client = self.common_simple_object().get_owner_player();
        if client != ClientId::none() {
            let mut leader: Option<Rc<dyn SpaceObject>> = None;
            self.get_formation_leader(&mut leader);
            let mut sent = offset;
            ServerModule::current().client().send_formation_update(
                client,
                leader
                    .map(|leader| leader.get_id())
                    .unwrap_or(ObjectId::none()),
                &mut sent,
            );
        }
    }
    fn add_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        self.common_ship().add_formation_follower(follower);
    }
    fn remove_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        self.common_ship().remove_formation_follower(follower);
    }
    fn get_formation_follower_count(&self) -> i32 {
        self.common_ship().get_formation_follower_count()
    }
    fn set_follow_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        self.common_ship().set_follow_leader(leader);
    }
    fn set_follow_offset(&self, offset: Vector) {
        self.common_ship().set_follow_offset(offset);
    }
    fn add_follow_follower(&self, follower: &Rc<dyn SpaceObject>) {
        self.common_ship().add_follow_follower(follower);
    }
    fn remove_follow_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        self.common_ship().remove_follow_follower(follower);
    }
    fn fire_weapons(&self, guns: &[u16], count: u32, target: Option<Vector>, client: ClientId) {
        crate::server::space::server_equipped_object_fire_weapons(self, guns, count, target, client)
    }
    fn jettison_cargo(&self, id: u16, count: u32, _client: ClientId) {
        let Some(system) = self.get_system() else {
            return;
        };
        if self.is_dead() {
            return;
        }

        let Some(cargo) = CargoEquip::cast(
            self.common_ship()
                .equipped_object_base()
                .equip_manager
                .find_by_id(id)
                .as_ref(),
        ) else {
            return;
        };

        let units = if count < cargo.get_count() {
            count
        } else {
            cargo.get_count()
        };

        let message = JettisonMessage::new();
        message.ship.set(self.get_id());
        message
            .good
            .set(GoodList::get_good_id(cargo.get_archetype().get_id()));
        message.count.set(units);
        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));

        let container = cargo.container.borrow().clone();
        if let Some(container) = container {
            let damage = DamageList::new();
            damage.cause.set(DamageCause::Tractor);
            damage.inflictor_id.set(self.get_id());
            damage
                .inflictor_owner_player
                .set(self.common_simple_object().get_owner_player());
            self.destroy_equipment(
                &(container as Rc<dyn Equip>),
                DamageEntrySubObjectFate::Loot,
                &damage,
            );
            self.apply_damage_list(&damage);
            return;
        }

        let item = EquipmentItem::new();
        if !cargo.get_equipment_item(&item) {
            return;
        }
        item.set_count(units as i32);
        self.jettisoned.borrow_mut().push(item);
        self.common_ship().open_bay();
        if !GameMode::is_single_player() {
            cargo.remove_from_stack(units);
        }
        system.jettison_cargo(&self.server_object_rc(), id, units);
    }
    fn tractor_objects(&self, tractor: u16, objects: &[Rc<dyn SpaceObject>], client: ClientId) {
        crate::server::space::server_equipped_object_tractor_objects(self, tractor, objects, client)
    }
    fn tractor_single(
        &self,
        tractor: u16,
        object: Option<&Rc<dyn SpaceObject>>,
        client: ClientId,
    ) -> ObjectResult {
        crate::server::space::server_equipped_object_tractor_single(self, tractor, object, client)
    }
    fn set_gun_target(
        &self,
        gun: u16,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    ) {
        crate::server::space::server_equipped_object_set_gun_target(
            self,
            gun,
            target,
            sub_object_id,
            client,
        )
    }
    fn set_target(
        &self,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    ) {
        let Some(system) = self.get_system() else {
            return;
        };
        if self.is_dead() {
            return;
        }

        let mut client = client;
        if client == ClientId::local() {
            client = ClientId::none();
        }

        let mut changed = false;
        if !GameMode::is_single_player() || client == ClientId::none() {
            let ship = self.common_ship();
            if !same_space_object(ship.get_target().as_ref(), target)
                || ship.sub_target.get() != sub_object_id
            {
                changed = true;
                ship.set_target(target);
                ship.set_sub_target(sub_object_id);
            }
        }

        if client != ClientId::none() || changed {
            system.set_gun_target(
                self.get_id(),
                SubObjectIds::NONE,
                target,
                sub_object_id,
                client,
            );
        }
    }
    fn toggle_item(&self, id: u16, activate: bool, client: ClientId) {
        crate::server::space::server_equipped_object_toggle_item(self, id, activate, client)
    }
    fn toggle_cruise(&self, activate: bool, disrupted: bool, client: ClientId) {
        let Some(system) = self.get_system() else {
            return;
        };
        if self.is_dead() {
            return;
        }

        let mut client = client;
        if client == ClientId::local() {
            client = ClientId::none();
        }

        let mut changed = false;
        if !GameMode::is_single_player() || client == ClientId::none() {
            for equipment in equipment_list(
                &self.common_ship().equipped_object_base().equip_manager,
                EquipType::Engine,
                false,
            ) {
                let engine = cast_engine(&equipment);
                if engine.is_cruise_engaged() == activate {
                    continue;
                }

                changed = true;
                if activate && client == ClientId::none() {
                    self.toggle_thrusters(false, ClientId::none());
                }
                engine.engage_cruise(activate, disrupted);
            }
        }

        if client != ClientId::none() || changed {
            system.toggle_cruise(self.get_id(), activate, disrupted, client);
        }
    }
    fn toggle_thrusters(&self, activate: bool, client: ClientId) {
        let Some(system) = self.get_system() else {
            return;
        };
        if self.is_dead() {
            return;
        }

        let mut client = client;
        if client == ClientId::local() {
            client = ClientId::none();
        }

        let mut changed = false;
        if !GameMode::is_single_player() || client == ClientId::none() {
            let mut cruise = false;
            for equipment in equipment_list(
                &self.common_ship().equipped_object_base().equip_manager,
                EquipType::Engine,
                false,
            ) {
                cruise = cruise || cast_engine(&equipment).is_cruise_engaged();
            }
            if !(client == ClientId::none() && activate && cruise) {
                if client == ClientId::none() && activate {
                    for equipped_engine in equipment_list(
                        &self.common_ship().equipped_object_base().equip_manager,
                        EquipType::Engine,
                        false,
                    ) {
                        if !equipped_engine.is_active() {
                            self.toggle_item(equipped_engine.get_id(), true, ClientId::none());
                        }
                    }
                }

                for thruster in equipment_list(
                    &self.common_ship().equipped_object_base().equip_manager,
                    EquipType::Thruster,
                    false,
                ) {
                    if thruster.is_active() != activate {
                        changed = true;
                        thruster.activate(activate);
                    }
                }
            }
        }

        if client != ClientId::none() || changed {
            system.toggle_thrusters(self.get_id(), activate, client);
        }
    }
    fn use_item(&self, id: u16, count: u32, client: ClientId) -> ObjectResult {
        crate::server::space::server_equipped_object_use_item(self, id, count, client)
    }
    fn request_event(
        &self,
        r#type: ShipRequest,
        target: ObjectId,
        next_ring: ObjectId,
        no_timeout: bool,
        callback: Option<Rc<dyn IRequestCallback>>,
    ) {
        if self.request_pending.get() {
            return;
        }

        *self.request_callback.borrow_mut() = callback;
        self.request_pending.set(true);
        match r#type {
            ShipRequest::Dock => {
                let message = DockRequestMessage::new();
                message.ship.set(self.get_id());
                message.target.set(target);
                message.system.set(self.required_system().get_id());
                message.no_timeout.set(no_timeout);
                Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
            }
            ShipRequest::Formation => {
                let message = FormationRequestMessage::new();
                message.base.ship.set(self.get_id());
                message.base.target.set(target);
                message.base.system.set(self.required_system().get_id());
                Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
            }
            ShipRequest::Lane => {
                let message = LaneRequestMessage::new();
                message.ship.set(self.get_id());
                message.target.set(target);
                message.next_ring.set(next_ring);
                message.system.set(self.required_system().get_id());
                Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
            }
            _ => self.request_pending.set(false),
        }
    }
    fn request_cancel(&self, r#type: ShipRequest, target: ObjectId) {
        *self.request_callback.borrow_mut() = None;
        self.request_pending.set(false);

        let message: Option<Rc<dyn ShipRequestMessage>> = match r#type {
            ShipRequest::Dock => Some(DockCancelMessage::new()),
            ShipRequest::Formation => {
                let message = FormationCancelMessage::new();
                message.base.system.set(self.required_system().get_id());
                Some(message)
            }
            ShipRequest::Lane => {
                let message = LaneCancelMessage::new();
                message.base.system.set(self.required_system().get_id());
                Some(message)
            }
            _ => None,
        };
        if let Some(message) = message {
            message.ship_request_message_base().ship.set(self.get_id());
            message.ship_request_message_base().target.set(target);
            Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
        }

        let invulnerability = Invulnerability {
            id: InvincibilityReason::Docking,
            invulnerable: false,
            player_proof: false,
            max_hit_points_loss: 1.0,
        };
        self.set_invulnerability(invulnerability);
    }
    fn go_tradelane(
        &self,
        entrance: Option<&Rc<dyn ReadOnlySpaceObject>>,
        exit: Option<&Rc<dyn ReadOnlySpaceObject>>,
        instant: bool,
    ) -> ObjectResult {
        if self.common_ship().go_tradelane(
            &ServerShip::require_ring(entrance),
            &ServerShip::require_ring(exit),
            Some(&self.space_object_rc()),
            instant,
        ) != ObjectResult::Ok
        {
            return ObjectResult::Failed;
        }
        self.required_system().go_tradelane(
            self.get_id(),
            ServerShip::require_ring(entrance).get_id(),
            exit.map(|exit| exit.get_id()).unwrap_or(ObjectId::none()),
            instant,
        );
        ObjectResult::Ok
    }
    fn stop_tradelane(&self) {
        self.common_ship().stop_tradelane();
        let ship = self.common_ship();
        let exit_ring = ship.get_tradelane_exit_ring();
        let entrance_ring = ship.get_tradelane_entrance_ring();
        let id = self.get_id();
        self.required_system()
            .stop_tradelane(id, entrance_ring, exit_ring);
    }
    fn request_dock_cancel(&self, reason: DockCancelReason) {
        crate::server::space::server_object_equest_dock_cancel(self, reason)
    }
    fn report_launch_complete(&self, from: ObjectId) {
        if self.launch_invulnerable.get() {
            self.launch_invulnerable.set(false);

            let invulnerability = Invulnerability {
                id: InvincibilityReason::Launch,
                invulnerable: false,
                player_proof: false,
                max_hit_points_loss: 1.0,
            };
            self.set_invulnerability(invulnerability);

            let message = LaunchCompleteMessage::new();
            message.from.set(from);
            message.base.ship.set(self.get_id());
            Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
        }
    }
    fn report_jump_in_complete(&self, system_id: SystemId) {
        let event = JumpInCompleteMessage::new();
        event.system.set(system_id);
        event.base.ship.set(self.get_id());
        Controllers::send_to_all(&(event as Rc<dyn ControllerMessage>));

        let invulnerability = Invulnerability {
            id: InvincibilityReason::Docking,
            invulnerable: false,
            player_proof: false,
            max_hit_points_loss: 1.0,
        };
        self.set_invulnerability(invulnerability);
    }
}

impl LinkedSpaceObject for ServerShip {
    fn linked_space_object_base(&self) -> &LinkedSpaceObjectBase {
        &self.base.base.base
    }
    fn linked_space_object_rc(&self) -> Rc<dyn LinkedSpaceObject> {
        self.rc()
    }
    fn destruct_default(&self) {
        ServerSpace::remove_jumped_ship(&self.rc());
        crate::server::space::server_equipped_object_kill(self);
        crate::server::space::server_equipped_object_destruct_default(self);
    }
    fn wrapper_of<'a>(
        &self,
        common: &'a Rc<dyn GameObject>,
    ) -> &'a std::cell::RefCell<Option<std::rc::Weak<dyn LinkedSpaceObject>>> {
        crate::server::space::server_object_wrapper_of(self, common)
    }
}

impl ServerObject for ServerShip {
    fn server_object_base(&self) -> &ServerObjectBase {
        &self.base.base
    }
    fn server_object_rc(&self) -> Rc<dyn ServerObject> {
        self.rc()
    }
    fn create_common_object(&self, archetype: &Rc<dyn ArchetypeRoot>) {
        self.linked_space_object_base()
            .link
            .set_common_object(Some(GameObjectBase::alloc(GameObjectClass::Ship)));
        let ship = self.common_ship();
        archetype.create_instance(Some(&(ship.clone() as Rc<dyn IInstanceHandler>)));
        let instance = ship.engine_object_base().instance.borrow().clone();
        if let Some(instance) = instance {
            instance.update_joints();
        }
        ship.open(archetype.clone());
    }
    fn link_common_object(&self, id: ObjectId) {
        self.linked_space_object_base()
            .link
            .set_common_object(GameObjectBase::find(id, GameObjectClass::Ship));
    }
    fn object_destroyed(&self, r#type: DestroyType, killer: ObjectId) -> bool {
        crate::server::space::server_equipped_object_object_destroyed(self, r#type, killer)
    }
    fn kill(&self) {
        crate::server::space::server_equipped_object_kill(self)
    }
    fn connect(
        &self,
        system: Option<Rc<StarSystem>>,
        parameters: Option<&Rc<PhysicsSystemCreateParameters>>,
    ) {
        crate::server::space::server_object_connect(self, system, parameters);
        self.jump_gate.set(ObjectId::none());
    }
    fn update(&self, delta: f32) -> bool {
        if !crate::server::space::server_equipped_object_update(self, delta) {
            return false;
        }

        if self.jump_gate.get() == ObjectId::none() {
            if self.common_simple_object().get_owner_player() == ClientId::none() {
                self.common_ship().update(delta, UpdateLevel::NoScanner);
            } else if !GameMode::is_single_player() {
                self.common_ship().update(delta, UpdateLevel::Dumb);
            }

            self.update_jettison(delta);
            self.update_zone_damage(delta);
            return true;
        }

        if GameMode::is_single_player() {
            if self.common_ship().launch_clear.get() {
                ServerSpace::add_jumped_ship(&self.rc());
                self.jump_gate.set(ObjectId::none());
            }
        } else if !self.common_ship().player.get() {
            self.jump_timer.set(self.jump_timer.get() - delta);
            if self.jump_timer.get() <= 0.0 {
                self.common_ship().enable_collisions(true);
                ServerSpace::add_jumped_ship(&self.rc());
                self.jump_timer.set(0.0);
                self.jump_gate.set(ObjectId::none());
            }
        }
        true
    }
    fn process_damage_hit(&self, hit: DamageHit, damage: &Rc<DamageList>) {
        crate::server::space::server_equipped_object_process_damage_hit(self, hit, damage)
    }
    fn process_munition_impact(&self, impact: &Rc<MunitionImpact>, damage: &Rc<DamageList>) {
        crate::server::space::server_equipped_object_process_munition_impact(self, impact, damage)
    }
    fn process_explosion_damage(
        &self,
        explosion: &Rc<ExplosionDamageEvent>,
        damage: &Rc<DamageList>,
    ) {
        crate::server::space::server_equipped_object_process_explosion_damage(
            self, explosion, damage,
        )
    }
    fn damage_hull(&self, damage: f32, damage_list: &Rc<DamageList>) -> bool {
        crate::server::space::server_equipped_object_damage_hull(self, damage, damage_list)
    }
    fn limit_damage(&self, damage: &Rc<DamageList>, relative_health: f32) {
        crate::server::space::server_equipped_object_limit_damage(self, damage, relative_health)
    }
    fn apply_damage_list(&self, damage: &Rc<DamageList>) {
        if damage.cause.get() == DamageCause::CruiseDisruptor
            && self.common_simple_object().get_owner_player() == ClientId::none()
        {
            self.toggle_cruise(false, true, ClientId::none());
        }

        crate::server::space::server_equipped_object_apply_damage_list(self, damage);
    }
}

impl ServerEquippedObject for ServerShip {
    fn server_equipped_object_base(&self) -> &ServerEquippedObjectBase {
        &self.base
    }
    fn server_equipped_object_rc(&self) -> Rc<dyn ServerEquippedObject> {
        self.rc()
    }
    fn get_loot(&self, loot: &Rc<EquipmentItemVector>) {
        crate::server::space::server_equipped_object_get_loot(self, loot);
        let jettisoned = self.jettisoned.borrow().clone();
        for item in jettisoned {
            loot.equip
                .borrow_mut()
                .push(EquipmentItem::duplicate(&item));
        }
    }
    fn light_fuse(
        &self,
        inflictor: ObjectId,
        fuse: IdString,
        sub_object: u16,
        start_time: f32,
        lifetime: f32,
    ) -> bool {
        let lit = crate::server::space::server_equipped_object_light_fuse(
            self, inflictor, fuse, sub_object, start_time, lifetime,
        );
        if lit && fuse.id == GameConstants::death_comm_fuse().id {
            let ship = self.common_ship();
            let formation_followers = ship.formation_followers.borrow().clone();
            ServerShip::tell_followers(&formation_followers, self.get_id());
            let followers = ship.followers.borrow().clone();
            ServerShip::tell_followers(&followers, self.get_id());
        }
        lit
    }
}

impl IWatchable for ServerShip {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::space_object_watchable_state(self)
    }
}

impl ICommonObjectLink for ServerShip {
    fn link(&self) -> Rc<CommonObjectLink> {
        crate::common::linked_space_object_link(self)
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        crate::common::linked_space_object_get_common_object(self)
    }
}

fn cast_engine(equipment: &Rc<dyn Equip>) -> Rc<EngineEquip> {
    (equipment.clone() as Rc<dyn Any>)
        .downcast::<EngineEquip>()
        .expect("Unable to cast the equipment to an engine.")
}
