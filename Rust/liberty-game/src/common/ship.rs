use crate::common::ActionDatabase;
use crate::common::AnimationDatabase;
use crate::common::ArchetypeClassType;
use crate::common::ArchetypeEngine;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeId;
use crate::common::ArchetypePower;
use crate::common::ArchetypeRoot;
use crate::common::ArchetypeShip;
use crate::common::ArchetypeThruster;
use crate::common::ArchetypeTractor;
use crate::common::BaseWatcher;
use crate::common::BayState;
use crate::common::BehaviorEvent;
use crate::common::CargoEquip;
use crate::common::ClientId;
use crate::common::ContinualAnimHandle;
use crate::common::EngineEquip;
use crate::common::EngineObject;
use crate::common::EngineObjectBase;
use crate::common::Equip;
use crate::common::EquipManager;
use crate::common::EquipType;
use crate::common::EquippedObject;
use crate::common::EquippedObjectBase;
use crate::common::EquippedObjectCreateParameters;
use crate::common::EquippedObjectCreateParametersBase;
use crate::common::FormattedText;
use crate::common::GameConstants;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::GeometrySphere;
use crate::common::GunEquip;
use crate::common::Hierarchy;
use crate::common::ICommonObjectLink;
use crate::common::ISwitchableController;
use crate::common::IWatchable;
use crate::common::JumpIn;
use crate::common::LaneAction;
use crate::common::Launch;
use crate::common::LauncherEquip;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::NudgeEngine;
use crate::common::ObjectAction;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectTypeSet;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemControllerState;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::PhysicsSystemIController;
use crate::common::ReadOnlySpaceObject;
use crate::common::Reputation;
use crate::common::ReputationGroupId;
use crate::common::ReputationVibe;
use crate::common::ScannerEquip;
use crate::common::ShipGunStats;
use crate::common::SimpleObject;
use crate::common::SimpleObjectBase;
use crate::common::SimpleObjectCreateParameters;
use crate::common::SimpleObjectCreateParametersBase;
use crate::common::Solar;
use crate::common::SpaceObject;
use crate::common::SpaceObjectDatabase;
use crate::common::SpaceObjectWatcher;
use crate::common::SpatialPartitionQueryResult;
use crate::common::Steering;
use crate::common::StrafeDirection;
use crate::common::StrafeEngine;
use crate::common::StringId;
use crate::common::SubObjectIds;
use crate::common::ThrusterEquip;
use crate::common::TractorEquip;
use crate::common::Universe;
use crate::common::UpdateLevel;
use crate::common::WatchableState;
use crate::common::Watcher;
use crate::common::ai::BehaviorManager;
use crate::common::ai::TradelaneEvent;
use crate::common::equipment_archetype_as;
use crate::common::notifications::BayDoorsNotification;
use crate::common::notifications::Notification;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::BoundingSphere;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_engine::scene::animation::AnimationTime;
use liberty_engine::scene::animation::{AnimationOptions, ScriptStart};
use liberty_physics::world::IPhysicsControllerUser;
use liberty_physics::world::IPhysicsObjectUser;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SHIP_ATMOSPHERE_QUERY: Rc<SpatialPartitionQueryResult<dyn SpaceObject>> = Ship::initial_atmosphere_query();
}

pub struct Ship {
    pub this: Weak<Self>,
    pub base: EquippedObjectBase,
    pub player_group_id: Cell<u32>,
    pub formation_leader: SpaceObjectWatcher,
    pub formation_offset: Cell<Vector>,
    pub formation_followers: RefCell<Vec<SpaceObjectWatcher>>,
    pub follow_leader: SpaceObjectWatcher,
    pub follow_offset: Cell<Vector>,
    pub followers: RefCell<Vec<SpaceObjectWatcher>>,
    pub targeted_by: RefCell<Vec<Rc<Watcher<Rc<Ship>>>>>,
    pub launch_clear: Cell<bool>,
    pub atmosphere_solar: RefCell<Option<Rc<Solar>>>,
    pub target: SpaceObjectWatcher,
    pub sub_target: Cell<u16>,
    pub bay_animation: RefCell<ContinualAnimHandle>,
    pub steering: Rc<Steering>,
    pub nudge_engine: Rc<NudgeEngine>,
    pub strafe_engine: Rc<StrafeEngine>,
    pub throttle: Cell<f32>,
    pub thrust_power: Cell<f32>,
    pub max_thrust_power: Cell<f32>,
    pub bay_open_count: Cell<u32>,
    pub bay_state: Cell<BayState>,
    pub actions: Rc<ActionDatabase>,
    pub tradelane_speed: Cell<f32>,
    pub using_tradelane: Cell<bool>,
    pub player: Cell<bool>,
    pub angular_drag_factor: Cell<f32>,
    pub gun_stats_dirty: Cell<bool>,
    pub gun_stats: Cell<ShipGunStats>,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl Ship {
    pub const JETTISON_CLEARANCE_TIME: f32 = 4.0;
    fn initial_atmosphere_query() -> Rc<SpatialPartitionQueryResult<dyn SpaceObject>> {
        SpatialPartitionQueryResult::new()
    }
    fn atmosphere_query() -> Rc<SpatialPartitionQueryResult<dyn SpaceObject>> {
        SHIP_ATMOSPHERE_QUERY.with(Clone::clone)
    }
    pub const MAX_MOTION_TIME: f32 = 1000.0;
    pub const ATMOSPHERE_SEARCH_RADIUS: f32 = 14000.0;
    const FOLLOWERS_PER_RANK: i32 = 4;
    const FOLLOWER_SIDE_SPACING: f32 = 50.0;
    const FOLLOWER_BACK_SPACING: f32 = 20.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this: &Weak<Ship>| {
            let owner: Weak<dyn EquippedObject> = this.clone();
            Self {
                this: this.clone(),
                base: EquippedObjectBase::new(GameObjectClass::Ship, owner),
                player_group_id: Cell::new(0),
                formation_leader: Watcher::new(None),
                formation_offset: Cell::new(Vector::default()),
                formation_followers: RefCell::new(Vec::new()),
                follow_leader: Watcher::new(None),
                follow_offset: Cell::new(Vector::default()),
                followers: RefCell::new(Vec::new()),
                targeted_by: RefCell::new(Vec::new()),
                launch_clear: Cell::new(false),
                atmosphere_solar: RefCell::new(None),
                target: Watcher::new(None),
                sub_target: Cell::new(SubObjectIds::NONE),
                bay_animation: RefCell::new(ContinualAnimHandle::default()),
                steering: Steering::new_weak(this.clone()),
                nudge_engine: NudgeEngine::new_weak(this.clone()),
                strafe_engine: StrafeEngine::new_weak(this.clone()),
                throttle: Cell::new(0.0),
                thrust_power: Cell::new(0.0),
                max_thrust_power: Cell::new(0.0),
                bay_open_count: Cell::new(0),
                bay_state: Cell::new(BayState::default()),
                actions: ActionDatabase::new(),
                tradelane_speed: Cell::new(0.0),
                using_tradelane: Cell::new(false),
                player: Cell::new(false),
                angular_drag_factor: Cell::new(1.0),
                gun_stats_dirty: Cell::new(true),
                gun_stats: Cell::new(ShipGunStats::new()),
                controller_state: PhysicsSystemControllerState::new(),
            }
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_player(&self) -> bool {
        self.player.get()
    }
    pub fn get_throttle(&self) -> f32 {
        self.throttle.get()
    }
    pub fn get_axis_throttle(&self) -> Vector {
        self.steering.get_axis_throttle()
    }
    pub fn get_max_bank_angle(&self) -> f32 {
        self.ship_archetype().max_bank_angle.get()
    }
    pub fn get_thrust_power_ratio(&self) -> f32 {
        if self.max_thrust_power.get() <= 0.0 {
            return 0.0;
        }
        self.thrust_power.get() / self.max_thrust_power.get()
    }
    pub fn set_gun_stats_dirty(&self) {
        self.gun_stats_dirty.set(true);
    }
    pub fn ship_archetype(&self) -> Rc<ArchetypeShip> {
        let any: Rc<dyn Any> = self.get_archetype();
        any.downcast::<ArchetypeShip>()
            .unwrap_or_else(|_| panic!("Unable to cast the archetype to Archetype.Ship."))
    }
    pub fn cast_game_object_2(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<Ship>> {
        object.and_then(|object| object.downcast::<Ship>())
    }
    pub fn cast_i_common_object_link_2(
        base: Option<&Rc<dyn ICommonObjectLink>>,
    ) -> Option<Rc<Ship>> {
        match base {
            Some(base) => Ship::cast_game_object_2(base.common_object().as_ref()),
            None => None,
        }
    }
    pub fn verify_target(&self) {
        match self.target.get() {
            None => self.sub_target.set(SubObjectIds::NONE),
            Some(target) => {
                if self.sub_target.get() != SubObjectIds::NONE
                    && !Hierarchy::is_descendant(
                        target.get_instance().as_ref(),
                        self.get_renderable_subtarget().as_ref(),
                    )
                {
                    self.sub_target.set(SubObjectIds::NONE);
                }
            }
        }
    }
    pub fn get_target_lead_fire_position_target_object(
        &self,
        target_object: Option<&Rc<dyn ReadOnlySpaceObject>>,
        position: &mut Vector,
    ) -> bool {
        let Some(target_object) = target_object else {
            return false;
        };
        let mut led = false;
        let stats = self.get_gun_stats();
        let mut range_squared = 0.0f32;
        if stats.gun_count > 0 {
            let target_velocity = target_object.get_velocity();
            let mut target_position = Vector::default();
            if target_object
                .get_sub_object_center_of_mass(self.sub_target.get(), &mut target_position)
                != ObjectResult::Ok
            {
                target_position = target_object.get_center_of_mass();
            }
            let relative_position = target_position - self.get_position();
            let relative_velocity = target_velocity - self.get_velocity();
            let mut time = 0.0f32;
            if GunEquip::compute_time_to_target(
                relative_position,
                relative_velocity,
                stats.mean_muzzle_velocity,
                &mut time,
            ) {
                *position = target_position + relative_velocity * time;
                led = true;
            }
            range_squared = stats.longest_gun_range * stats.longest_gun_range;
        } else if stats.missile_launcher_count > 0 {
            range_squared = stats.longest_missile_range * stats.longest_missile_range;
        }
        if !led {
            *position = target_object.get_position();
        }
        (*position - self.get_position()).magnitude_squared() < range_squared
    }
    pub fn get_target_lead_fire_position(&self, position: &mut Vector) -> bool {
        let target = self.target.get().map(|target| {
            let target: Rc<dyn ReadOnlySpaceObject> = target;
            target
        });
        self.get_target_lead_fire_position_target_object(target.as_ref(), position)
    }
    pub fn get_farthest_active_gun_range(&self, range: &mut f32) -> bool {
        let stats = self.get_gun_stats();
        if stats.gun_count != 0 {
            *range = stats.longest_gun_range;
            return true;
        }
        if stats.missile_launcher_count != 0 {
            *range = stats.longest_missile_range;
            return true;
        }
        *range = 0.0;
        false
    }
    pub fn get_gun_stats(&self) -> ShipGunStats {
        if !self.gun_stats_dirty.get() {
            return self.gun_stats.get();
        }
        self.gun_stats_dirty.set(false);
        let mut stats = self.gun_stats.get();
        stats.clear();
        self.gun_stats.set(stats);
        let manager = self.base.equip_manager.clone();
        for equip in manager.equipment(EquipType::Gun, false) {
            let gun = equip
                .downcast::<GunEquip>()
                .expect("Unable to cast the equipment to GunEquip.");
            if !gun.is_functioning()
                || (!self.player.get() && gun.gun_archetype().auto_turret.get())
            {
                continue;
            }
            let range = gun.get_munition_range();
            let mut stats = self.gun_stats.get();
            if gun.munition_archetype().is_guided() {
                stats.missile_launcher_count = stats.missile_launcher_count.wrapping_add(1);
                if range > stats.longest_missile_range {
                    stats.longest_missile_range = range;
                }
            } else {
                stats.gun_count = stats.gun_count.wrapping_add(1);
                if range > stats.longest_gun_range {
                    stats.longest_gun_range = range;
                }
                stats.mean_muzzle_velocity += gun.gun_archetype().base.muzzle_velocity.get();
            }
            self.gun_stats.set(stats);
        }
        let mut stats = self.gun_stats.get();
        if stats.gun_count != 0 {
            stats.mean_muzzle_velocity /= stats.gun_count as f32;
        } else {
            stats.mean_muzzle_velocity = 0.0;
        }
        self.gun_stats.set(stats);
        stats
    }
    pub fn any_thrusters_on(&self) -> bool {
        for equip in self
            .base
            .equip_manager
            .equipment(EquipType::Thruster, false)
        {
            if equip.is_active() {
                return true;
            }
        }
        false
    }
    pub fn set_throttle(&self, new_throttle: f32) {
        self.throttle.set(new_throttle);
        for equip in self.base.equip_manager.equipment(EquipType::Engine, false) {
            if !equip.is_active() {
                equip.activate(true);
            }
        }
    }
    pub fn get_nudge_vector(&self) -> Vector {
        self.nudge_engine.get_nudge_vector()
    }
    pub fn set_nudge_vector(&self, nudge: Vector) {
        self.nudge_engine.set_nudge_vector(nudge);
    }
    pub fn get_strafe_direction(&self) -> StrafeDirection {
        self.strafe_engine.get_strafe()
    }
    pub fn set_strafe_direction(&self, direction: StrafeDirection) {
        self.strafe_engine.set_strafe(direction);
    }
    pub fn is_cruise_active(&self) -> bool {
        let engine = EngineEquip::cast(
            self.base
                .equip_manager
                .find_first(EquipType::Engine)
                .as_ref(),
        );
        engine.is_some_and(|engine| engine.is_cruise_engaged())
    }
    pub fn is_using_tradelane(&self) -> bool {
        self.using_tradelane.get()
    }
    pub fn use_tradelane(&self, using_lane: bool) {
        self.using_tradelane.set(using_lane);
    }
    pub fn get_tradelane_speed(&self) -> f32 {
        if self.using_tradelane.get() {
            self.tradelane_speed.get()
        } else {
            0.0
        }
    }
    pub fn stop_tradelane(&self) {
        if let Some(lane) = self.find_lane_action() {
            self.using_tradelane.set(false);
            lane.finish(true);
        }
    }
    pub fn get_tradelane_entrance_ring(&self) -> ObjectId {
        match self.find_lane_action() {
            Some(lane) => lane.get_entrance_ring(),
            None => ObjectId::none(),
        }
    }
    pub fn get_tradelane_exit_ring(&self) -> ObjectId {
        match self.find_lane_action() {
            Some(lane) => lane.get_exit_ring(),
            None => ObjectId::none(),
        }
    }
    pub fn request_exit_tradelane(&self) {
        let Some(lane) = self.find_lane_action() else {
            return;
        };
        lane.request_exit();
        let followers = self.followers.borrow().clone();
        for follower in &followers {
            let Some(followed) = follower.get() else {
                continue;
            };
            let behavior = BehaviorManager::get_or_create(Some(&followed));
            if let Some(behavior) = behavior {
                let lane_event = TradelaneEvent::new();
                lane_event.instant.set(false);
                lane_event.ship.set(self.simple_object_base().id.get());
                lane_event.entry_ring.set(ObjectId::none());
                lane_event.next_ring.set(ObjectId::none());
                lane_event.exit_lane.set(true);
                lane_event.enter.set(false);
                liberty_platform::Log::warning("RequestExitTradelane");
                let lane_event: Rc<dyn BehaviorEvent> = lane_event;
                behavior.receive(&lane_event);
            }
        }
    }
    pub fn go_tradelane(
        &self,
        entrance: &Rc<dyn ReadOnlySpaceObject>,
        exit: &Rc<dyn ReadOnlySpaceObject>,
        this_value: Option<&Rc<dyn SpaceObject>>,
        instant: bool,
    ) -> ObjectResult {
        self.using_tradelane.set(true);
        let action: Rc<dyn ObjectAction> =
            LaneAction::new(entrance.clone(), exit, this_value, instant);
        self.actions.add(Some(&action));
        ObjectResult::Ok
    }
    pub fn is_launching(&self) -> bool {
        self.actions.find(Some("Launch")).is_some()
    }
    pub fn is_jumping(&self) -> bool {
        self.actions.find(Some("JumpIn")).is_some()
    }
    pub fn is_enemy(&self, object: &Rc<dyn ReadOnlySpaceObject>) -> bool {
        let equipped_object =
            EquippedObjectBase::cast_game_object(object.get_common_object().as_ref());
        let Some(equipped_object) = equipped_object else {
            return false;
        };
        let mut attitude = 0.0f32;
        ReputationVibe::attitude_towards(equipped_object.get_vibe(), self.get_vibe(), &mut attitude)
            && attitude <= Reputation::HOSTILE_REPUTATION
    }
    pub fn next_enemy(&self) -> Option<Rc<dyn SpaceObject>> {
        let mut best: Option<Rc<dyn SpaceObject>> = None;
        let mut best_distance = 1.0e9f32;
        let mut current_distance = -1.0f32;
        if let Some(target) = self.target.get()
            && self.is_enemy(&Self::read_only(&target))
        {
            current_distance = (target.get_position() - self.get_position()).magnitude();
        }
        let scanner = Ship::scanner_of(&self.base.equip_manager)?;
        let list = scanner.scan_list.clone();
        let mut entry_index = 0;
        while entry_index < list.count.get() {
            let object = list.objects[entry_index as usize].get();
            if let Some(object) = object
                && self.is_enemy(&Self::read_only(&object))
                && !object.is_dying()
            {
                let distance = (object.get_position() - self.get_position()).magnitude();
                if distance < best_distance && distance > current_distance {
                    best_distance = distance;
                    best = Some(object);
                }
            }
            entry_index += 1;
        }
        if best.is_none() {
            let mut nearest = 1.0e9f32;
            let mut entry_index = 0;
            while entry_index < list.count.get() {
                let object = list.objects[entry_index as usize].get();
                if let Some(object) = object
                    && self.is_enemy(&Self::read_only(&object))
                    && !object.is_dying()
                {
                    let distance = (object.get_position() - self.get_position()).magnitude();
                    if distance < nearest {
                        nearest = distance;
                        best = Some(object);
                    }
                }
                entry_index += 1;
            }
        }
        best
    }
    pub fn previous_enemy(&self) -> Option<Rc<dyn SpaceObject>> {
        let mut best: Option<Rc<dyn SpaceObject>> = None;
        let mut best_distance = -1.0f32;
        let mut current_distance = 1.0e9f32;
        if let Some(target) = self.target.get()
            && self.is_enemy(&Self::read_only(&target))
        {
            current_distance = (target.get_position() - self.get_position()).magnitude();
        }
        let scanner = Ship::scanner_of(&self.base.equip_manager)?;
        let list = scanner.scan_list.clone();
        let mut entry_index = 0;
        while entry_index < list.count.get() {
            let object = list.objects[entry_index as usize].get();
            if let Some(object) = object
                && self.is_enemy(&Self::read_only(&object))
                && !object.is_dying()
            {
                let distance = (object.get_position() - self.get_position()).magnitude();
                if distance > best_distance && distance < current_distance {
                    best_distance = distance;
                    best = Some(object);
                }
            }
            entry_index += 1;
        }
        if best.is_none() {
            let mut farthest = -1.0f32;
            let mut entry_index = 0;
            while entry_index < list.count.get() {
                let object = list.objects[entry_index as usize].get();
                if let Some(object) = object
                    && self.is_enemy(&Self::read_only(&object))
                    && !object.is_dying()
                {
                    let distance = (object.get_position() - self.get_position()).magnitude();
                    if distance > farthest {
                        farthest = distance;
                        best = Some(object);
                    }
                }
                entry_index += 1;
            }
        }
        best
    }
    pub fn set_sub_target(&self, sub_object_id: u16) {
        self.sub_target.set(sub_object_id);
    }
    pub fn get_renderable_subtarget(&self) -> Option<Rc<EngineInstance>> {
        let target = self.target.get()?;
        if self.sub_target.get() == SubObjectIds::NONE {
            return None;
        }
        let object = EquippedObjectBase::cast_game_object(Ship::object_of(&target).as_ref());
        object.and_then(|object| object.sub_object_id_to_instance(self.sub_target.get()))
    }
    pub fn get_target(&self) -> Option<Rc<dyn SpaceObject>> {
        self.target.get()
    }
    pub fn set_target(&self, new_target: Option<&Rc<dyn SpaceObject>>) {
        let current = self.target.get();
        let same = match (current.as_ref(), new_target) {
            (None, None) => true,
            (Some(left), Some(right)) => Rc::ptr_eq(left, right),
            _ => false,
        };
        if same {
            return;
        }
        if let Some(old_target) = current {
            let ship = Ship::ship_of(&old_target);
            if let Some(ship) = ship {
                ship.notify_set_target(&self.rc(), false);
            }
        }
        if let Some(new_target) = new_target {
            let ship = Ship::ship_of(new_target);
            if let Some(ship) = ship {
                ship.notify_set_target(&self.rc(), true);
            }
        }
        self.target.set_t(new_target);
    }
    pub fn get_targeted_enemy_count(&self) -> i32 {
        let mut count = 0;
        let targeted_by = self.targeted_by.borrow().clone();
        for enemy in &targeted_by {
            if enemy.get().is_some() {
                count += 1;
            }
        }
        count
    }
    pub fn notify_set_target(&self, ship: &Rc<Ship>, targeting: bool) {
        let ship_id = ship.simple_object_base().id.get();
        if !ship
            .simple_object_base()
            .r#type
            .get()
            .is_fighter_or_freighter()
        {
            return;
        }
        if targeting {
            let targeted_by = self.targeted_by.borrow().clone();
            for watcher in &targeted_by {
                if watcher.get().is_none() {
                    watcher.copy_from(Some(ship));
                    return;
                }
            }
            self.targeted_by.borrow_mut().push(Watcher::new(Some(ship)));
        } else {
            let targeted_by = self.targeted_by.borrow().clone();
            for watcher in &targeted_by {
                if let Some(watched) = watcher.get()
                    && watched.simple_object_base().id.get() == ship_id
                {
                    watcher.copy_from(None);
                }
            }
        }
    }
    pub fn get_group_name(&self) -> StringId {
        let mut affiliation = ReputationGroupId::default();
        if ReputationVibe::get_affiliation(self.get_vibe(), &mut affiliation, false) {
            return Reputation::get_name(affiliation);
        }
        StringId::None
    }
    pub fn initialize_create_parameters_2(&self, parms: &Rc<ShipCreateParameters>) {
        let parameters: Rc<dyn EquippedObjectCreateParameters> = parms.clone();
        self.initialize_create_parameters(&parameters);
        self.using_tradelane.set(parms.using_tradelane.get());
        let universe_base = Universe::get_base(self.base.base_2.get());
        if let Some(universe_base) = universe_base {
            universe_base.set_system(self.required_object_database().required_system().get_id());
        }
        self.enable_controllers();
        let ship_archetype = self.ship_archetype();
        let bay_door_animation = ship_archetype.bay_door_animation.borrow().value.clone();
        if !bay_door_animation.is_empty() {
            let instance = self.engine_object_base().instance.borrow().clone();
            let script_set = ship_archetype.get_script_set();
            let handle = script_set.and_then(|set| {
                set.borrow()
                    .create_instance(instance.as_ref(), Some(&bay_door_animation), None)
            });
            self.bay_animation.borrow_mut().handle = handle;
        }
        for equip in self.base.equip_manager.equipment(EquipType::Gun, false) {
            let gun = equip
                .downcast::<GunEquip>()
                .expect("Unable to cast the equipment to GunEquip.");
            if !gun
                .required_projectile()
                .archetype_projectile_base()
                .requires_ammo
                .get()
            {
                gun.activate(true);
            }
        }
        for plant in self.base.equip_manager.equipment(EquipType::Power, false) {
            let capacity = if plant.is_destroyed() {
                0.0
            } else {
                equipment_archetype_as::<ArchetypePower>(&plant.get_archetype())
                    .thrust_capacity
                    .get()
            };
            self.max_thrust_power
                .set(self.max_thrust_power.get() + capacity);
        }
        self.thrust_power.set(self.max_thrust_power.get());
        self.steering.activate(true);
        self.nudge_engine.activate(true);
        self.base.base_2.set(parms.base.base_2.get());
        self.initialize_docking_points(parms.base.base_2.get());
        ReputationVibe::set_rank(self.base.vibe.get(), parms.rank.get());
        self.player
            .set(self.simple_object_base().owner_player.get() != ClientId::none());
    }
    pub fn launch(
        &self,
        this_value: Option<&Rc<dyn SpaceObject>>,
        from: &Rc<dyn EquippedObject>,
        index: i32,
    ) {
        let action = Launch::new(this_value, from.clone(), index);
        let object_action: Rc<dyn ObjectAction> = action.clone();
        self.actions.add(Some(&object_action));
        action.start();
    }
    pub fn open_bay(&self) -> f32 {
        let count = self.bay_open_count.get();
        self.bay_open_count.set(count.wrapping_add(1));
        let handle = self.bay_animation.borrow().handle.clone();
        if count != 0 {
            return handle.as_ref().map_or(0.0, |handle| handle.duration())
                - handle.as_ref().map_or(-1.0, |handle| handle.current_time());
        }
        let mut result = 0.0f32;
        if self.bay_state.get() == BayState::Closing || self.bay_state.get() == BayState::Closed {
            if let Some(handle) = handle {
                self.bay_state.set(BayState::Opening);
                handle.start(ScriptStart::new(
                    AnimationOptions::default(),
                    AnimationTime::CURRENT,
                ));
                AnimationDatabase::add_script(Some(&handle));
                let time = handle.current_time();
                result = handle.duration() - time;
                if self.base.notifier.borrow().is_some() {
                    let notification: Rc<dyn Notification> = BayDoorsNotification::new(true);
                    self.notify(&notification);
                }
                for shield in self.base.equip_manager.equipment(EquipType::Shield, false) {
                    shield.activate(false);
                }
            } else {
                self.bay_state.set(BayState::Open);
            }
        }
        result
    }
    pub fn close_bay(&self) {
        let count = self.bay_open_count.get().wrapping_sub(1);
        self.bay_open_count.set(count);
        if count != 0 {
            return;
        }
        if self.bay_state.get() == BayState::Opening || self.bay_state.get() == BayState::Open {
            let handle = self.bay_animation.borrow().handle.clone();
            if let Some(handle) = handle {
                self.bay_state.set(BayState::Closing);
                handle.start(ScriptStart::new(
                    AnimationOptions {
                        backwards: true,
                        ..Default::default()
                    },
                    AnimationTime::CURRENT,
                ));
                AnimationDatabase::add_script(Some(&handle));
                if self.base.notifier.borrow().is_some() {
                    let notification: Rc<dyn Notification> = BayDoorsNotification::new(false);
                    self.notify(&notification);
                }
                for shield in self.base.equip_manager.equipment(EquipType::Shield, false) {
                    shield.activate(true);
                }
            } else {
                self.bay_state.set(BayState::Closed);
            }
        }
    }
    pub fn jump_in(
        &self,
        this_value: Option<&Rc<dyn SpaceObject>>,
        position: Vector,
        orientation: Matrix3,
        delay: f32,
    ) {
        let action: Rc<dyn ObjectAction> = JumpIn::new(this_value, position, orientation, delay);
        self.actions.add(Some(&action));
    }
    pub fn airlock_in(&self, position: Vector, orientation: Matrix3) {
        self.set_throttle(1.0);
        self.beam_object(position, orientation, false);
    }
    pub fn get_cargo_hold_remaining(&self) -> f32 {
        let mut used = 0.0f32;
        for equip in self
            .base
            .equip_manager
            .equipment(EquipType::Internal, false)
        {
            if equip.get_type() == EquipType::Cargo {
                let cargo = equip
                    .downcast::<CargoEquip>()
                    .expect("Unable to cast the equipment to CargoEquip.");
                used += cargo.get_count() as f32
                    * equip
                        .get_archetype()
                        .archetype_equipment_base()
                        .volume
                        .get();
            } else {
                used += equip
                    .get_archetype()
                    .archetype_equipment_base()
                    .volume
                    .get();
            }
        }
        let hold = self.ship_archetype().hold_size.get();
        if used <= hold { hold - used } else { 0.0 }
    }
    pub fn get_repair_kit_capacity_remaining(&self) -> i32 {
        Ship::capacity_remaining(
            &self.base.equip_manager,
            self.ship_archetype().nanobot_limit.get(),
            ArchetypeClassType::RepairKit,
        )
    }
    pub fn get_shield_battery_capacity_remaining(&self) -> i32 {
        Ship::capacity_remaining(
            &self.base.equip_manager,
            self.ship_archetype().shield_battery_limit.get(),
            ArchetypeClassType::ShieldBattery,
        )
    }
    pub fn get_ammo_capacity_remaining(&self, equipment: &Rc<dyn ArchetypeEquipment>) -> i32 {
        self.get_ammo_capacity_remaining_archetype_id(equipment.get_id())
    }
    pub fn get_ammo_capacity_remaining_archetype_id(&self, archetype_id: ArchetypeId) -> i32 {
        let limit = GameConstants::max_player_ammo();
        if archetype_id == ArchetypeId::none() {
            return -1;
        }
        for equip in self.base.equip_manager.equipment(EquipType::Cargo, false) {
            if equip.get_archetype().get_id() == archetype_id {
                let r#type = equip.get_archetype().get_class_type();
                if r#type != ArchetypeClassType::Munition
                    && r#type != ArchetypeClassType::Mine
                    && r#type != ArchetypeClassType::CounterMeasure
                {
                    return -1;
                }
                let count = equip
                    .downcast::<CargoEquip>()
                    .expect("Unable to cast the equipment to CargoEquip.")
                    .get_count() as i32;
                return if count <= limit { limit - count } else { 0 };
            }
        }
        limit
    }
    pub fn get_space_for_cargo_type(&self, equipment: &Rc<dyn ArchetypeEquipment>) -> i32 {
        let mut space = 0x7FFFFFFF;
        let volume = equipment.archetype_equipment_base().volume.get();
        if volume > 0.0 {
            space =
                FloatConversion::float_to_int((self.get_cargo_hold_remaining() / volume).floor());
        }
        match equipment.get_class_type() {
            ArchetypeClassType::RepairKit => {
                space = space.min(self.get_repair_kit_capacity_remaining())
            }
            ArchetypeClassType::ShieldBattery => {
                space = space.min(self.get_shield_battery_capacity_remaining())
            }
            ArchetypeClassType::Munition
            | ArchetypeClassType::Mine
            | ArchetypeClassType::CounterMeasure => {
                space = space.min(self.get_ammo_capacity_remaining(equipment))
            }
            _ => {}
        }
        space
    }
    pub fn get_pilot_name(&self) -> Option<String> {
        let mut name: Option<String> = None;
        let first = FormattedText::new();
        let last = FormattedText::new();
        ReputationVibe::get_name(self.base.vibe.get(), &first, &last, &mut name);
        name
    }
    pub fn get_linear_drag(&self) -> f32 {
        let mut drag = self.ship_archetype().linear_drag.get();
        for equip in self.base.equip_manager.equipment(EquipType::Engine, false) {
            let engine = equip
                .downcast::<EngineEquip>()
                .expect("Unable to cast the equipment to EngineEquip.");
            if engine.is_active() {
                drag += if engine.is_cruise_engaged() {
                    engine.get_cruise_drag()
                } else {
                    engine.get_linear_drag()
                };
            }
        }
        let zone = self
            .simple_object_base()
            .current_flight_zone
            .borrow()
            .clone();
        if let Some(zone) = zone {
            drag *= zone.get_drag_modifier();
        }
        drag
    }
    pub fn get_angular_drag(&self) -> Vector {
        self.ship_archetype().angular_drag.get() * self.angular_drag_factor.get()
    }
    pub fn get_time_to_accelerate(
        &self,
        throttle_value: f32,
        start_speed: f32,
        end_speed: f32,
        r#type: MotionEstimateThrustEquipType,
    ) -> f32 {
        let mut throttle_value = throttle_value;
        let mut start_speed = start_speed;
        let mut end_speed = end_speed;
        if start_speed < 0.0 {
            start_speed = 0.0;
        }
        if end_speed < 0.0 {
            end_speed = 0.0;
        }
        throttle_value = throttle_value.clamp(-1.0, 1.0);
        if start_speed == 0.0 && throttle_value == 0.0 {
            return 0.0;
        }
        let mass = self.get_mass();
        if mass as f64 > 0.01 {
            let mut thrust = 0.0f32;
            let mut drag = 0.0f32;
            self.collect_force_components(throttle_value, r#type, &mut thrust, &mut drag);
            return self.get_time_to_accelerate_acceleration_mass_drag(
                thrust / mass,
                mass,
                drag,
                start_speed,
                end_speed,
            );
        }
        0.0
    }
    pub fn get_distance_traveled(
        &self,
        throttle_value: f32,
        start_speed: f32,
        time: f32,
        r#type: MotionEstimateThrustEquipType,
    ) -> f32 {
        let mut throttle_value = throttle_value;
        let mut start_speed = start_speed;
        if time < 0.0 {
            return 0.0;
        }
        if start_speed < 0.0 {
            start_speed = 0.0;
        }
        throttle_value = throttle_value.clamp(-1.0, 1.0);
        let mass = self.get_mass();
        if mass as f64 > 0.01 {
            let mut thrust = 0.0f32;
            let mut drag = 0.0f32;
            self.collect_force_components(throttle_value, r#type, &mut thrust, &mut drag);
            return self.get_distance_traveled_acceleration_mass_drag(
                thrust / mass,
                mass,
                drag,
                start_speed,
                time,
            );
        }
        0.0
    }
    pub fn get_initial_speed_to_coast_distance(&self, distance: f32, engine: bool) -> f32 {
        if distance <= 0.0 {
            return 0.0;
        }
        let mass = self.get_mass();
        if mass as f64 > 0.01 {
            let mut thrust = 0.0f32;
            let mut drag = 0.0f32;
            self.collect_force_components(
                0.0,
                if engine {
                    MotionEstimateThrustEquipType::Normal
                } else {
                    MotionEstimateThrustEquipType::None
                },
                &mut thrust,
                &mut drag,
            );
            return self.get_initial_speed_to_coast_distance_mass_drag(distance, mass, drag);
        }
        0.0
    }
    pub fn get_projected_throttle(&self, speed: f32, r#type: MotionEstimateThrustEquipType) -> f32 {
        let direction = if speed > 0.0 { 1.0 } else { -1.0 };
        let mut thrust = 0.0f32;
        let mut drag = 0.0f32;
        self.collect_force_components(direction, r#type, &mut thrust, &mut drag);
        if drag < 0.0 || thrust.abs() <= 0.01 {
            return 0.0;
        }
        let result = speed.abs() * drag / thrust;
        if result > 1.0 { 1.0 } else { result }
    }
    pub fn get_speed(&self, throttle_value: f32, r#type: MotionEstimateThrustEquipType) -> f32 {
        let mut throttle_value = throttle_value;
        throttle_value = throttle_value.clamp(-1.0, 1.0);
        if self.get_mass() as f64 > 0.01 {
            let mut thrust = 0.0f32;
            let mut drag = 0.0f32;
            self.collect_force_components(throttle_value, r#type, &mut thrust, &mut drag);
            if drag > 0.001 {
                return thrust / drag;
            }
        }
        0.0
    }
    pub fn get_time_to_accelerate_angularly(
        &self,
        throttle_x: f32,
        throttle_y: f32,
        start_speed: f32,
        end_speed: f32,
    ) -> f32 {
        let inertia = self.get_moment_of_inertia();
        let mut torque_x = 0.0f32;
        let mut drag_x = 0.0f32;
        self.collect_angular_force_components(0, throttle_x, &mut torque_x, &mut drag_x);
        let acceleration_x = torque_x / inertia.x;
        let mut torque_y = 0.0f32;
        let mut drag_y = 0.0f32;
        self.collect_angular_force_components(1, throttle_y, &mut torque_y, &mut drag_y);
        let acceleration_y = torque_y / inertia.y;
        let moment = (inertia.x * inertia.x + inertia.y * inertia.y).sqrt();
        self.get_time_to_accelerate_acceleration_mass_drag(
            (acceleration_x * acceleration_x + acceleration_y * acceleration_y).sqrt(),
            moment,
            drag_y,
            start_speed,
            end_speed,
        )
    }
    pub fn get_angular_distance_traveled_throttle_x_throttle_y(
        &self,
        throttle_x: f32,
        throttle_y: f32,
        start_speed: f32,
        time: f32,
    ) -> f32 {
        let inertia = self.get_moment_of_inertia();
        let mut torque_x = 0.0f32;
        let mut drag_x = 0.0f32;
        self.collect_angular_force_components(0, throttle_x, &mut torque_x, &mut drag_x);
        let acceleration_x = torque_x / inertia.x;
        let mut torque_y = 0.0f32;
        let mut drag_y = 0.0f32;
        self.collect_angular_force_components(1, throttle_y, &mut torque_y, &mut drag_y);
        let acceleration_y = torque_y / inertia.y;
        let acceleration =
            (acceleration_x * acceleration_x + acceleration_y * acceleration_y).sqrt();
        let moment = (inertia.x * inertia.x + inertia.y * inertia.y).sqrt();
        self.get_distance_traveled_acceleration_mass_drag(
            acceleration,
            moment,
            drag_y,
            start_speed,
            time,
        )
    }
    pub fn get_angular_distance_traveled(
        &self,
        throttle_z: f32,
        start_speed: f32,
        time: f32,
    ) -> f32 {
        let inertia = self.get_moment_of_inertia();
        let mut torque = 0.0f32;
        let mut drag = 0.0f32;
        self.collect_angular_force_components(2, throttle_z, &mut torque, &mut drag);
        self.get_distance_traveled_acceleration_mass_drag(
            torque / inertia.z,
            inertia.z,
            drag,
            start_speed,
            time,
        )
    }
    pub fn get_projected_axis_throttle_xy(&self, speed: f32) -> f32 {
        let inertia = self.get_moment_of_inertia();
        let mut torque_x = 0.0f32;
        let mut drag_x = 0.0f32;
        self.collect_angular_force_components(0, 1.0, &mut torque_x, &mut drag_x);
        let acceleration_x = torque_x / inertia.x;
        let mut torque_y = 0.0f32;
        let mut drag_y = 0.0f32;
        self.collect_angular_force_components(1, 1.0, &mut torque_y, &mut drag_y);
        let acceleration_y = torque_y / inertia.y;
        let acceleration =
            (acceleration_x * acceleration_x + acceleration_y * acceleration_y).sqrt();
        if acceleration.abs() > 0.01 {
            return drag_y * speed / (inertia.y * acceleration);
        }
        0.0
    }
    pub fn get_angular_speed_xy(&self, throttle_x: f32, throttle_y: f32) -> f32 {
        let mut torque_x = 0.0f32;
        let mut drag_x = 0.0f32;
        self.collect_angular_force_components(0, throttle_x, &mut torque_x, &mut drag_x);
        let speed_x = torque_x / drag_x;
        let mut torque_y = 0.0f32;
        let mut drag_y = 0.0f32;
        self.collect_angular_force_components(1, throttle_y, &mut torque_y, &mut drag_y);
        let speed_y = torque_y / drag_y;
        (speed_x * speed_x + speed_y * speed_y).sqrt()
    }
    pub fn get_angular_speed_z(&self, throttle_z: f32) -> f32 {
        let mut torque = 0.0f32;
        let mut drag = 0.0f32;
        self.collect_angular_force_components(2, throttle_z, &mut torque, &mut drag);
        torque / drag
    }
    fn get_time_to_accelerate_acceleration_mass_drag(
        &self,
        acceleration: f32,
        mass: f32,
        drag: f32,
        start_speed: f32,
        end_speed: f32,
    ) -> f32 {
        let mut acceleration = acceleration;
        let mut start_speed = start_speed;
        let mut end_speed = end_speed;
        if start_speed * end_speed < 0.0 || start_speed < 0.0 || end_speed < 0.0 {
            return 0.0;
        }
        acceleration *= mass;
        if drag == 0.0 {
            return mass / acceleration * (end_speed - start_speed);
        }
        acceleration /= drag;
        if acceleration > 0.0 {
            let limit = acceleration * 0.99;
            if end_speed > limit {
                end_speed = limit;
            }
        } else if (end_speed as f64) < 0.01 {
            end_speed = 0.01;
        }
        start_speed -= acceleration;
        if start_speed == 0.0 {
            return 0.0;
        }
        let ratio = (end_speed - acceleration) / start_speed;
        if ratio > 0.0 {
            return -(ratio.ln() * mass / drag);
        }
        0.0
    }
    fn get_distance_traveled_acceleration_mass_drag(
        &self,
        acceleration: f32,
        mass: f32,
        drag: f32,
        start_speed: f32,
        time: f32,
    ) -> f32 {
        let mut start_speed = start_speed;
        let mut time = time;
        if time < 0.0 || drag < 0.01 {
            return 0.0;
        }
        if start_speed < 0.0 {
            start_speed = 0.0;
        }
        if time > Ship::MAX_MOTION_TIME {
            time = Ship::MAX_MOTION_TIME;
        }
        let terminal = mass * acceleration / drag;
        ((1.0 - (-1.0f32 / mass * drag * time).exp() as f64)
            * ((start_speed - terminal) * mass) as f64
            / drag as f64
            + (terminal * time) as f64) as f32
    }
    fn get_initial_speed_to_coast_distance_mass_drag(
        &self,
        distance: f32,
        mass: f32,
        drag: f32,
    ) -> f32 {
        if distance <= 0.0 || drag < 0.01 || mass < 0.0 {
            return 0.0;
        }
        distance / mass * drag
    }
    fn collect_force_components(
        &self,
        throttle_value: f32,
        r#type: MotionEstimateThrustEquipType,
        thrust: &mut f32,
        drag: &mut f32,
    ) {
        *thrust = 0.0;
        *drag = 0.0;
        let mut has_engine = false;
        for equip in self.base.equip_manager.equipment(EquipType::Engine, false) {
            let engine = equip
                .downcast::<EngineEquip>()
                .expect("Unable to cast the equipment to EngineEquip.");
            match r#type {
                MotionEstimateThrustEquipType::Normal | MotionEstimateThrustEquipType::Thruster => {
                    *thrust += engine.get_thrust(throttle_value);
                    *drag += engine.get_linear_drag();
                }
                MotionEstimateThrustEquipType::Cruise => {
                    if !has_engine {
                        *thrust += engine.get_cruise_thrust(throttle_value);
                    }
                    *drag += engine.get_cruise_drag();
                }
                MotionEstimateThrustEquipType::Nudge => {
                    *drag += engine.get_linear_drag();
                }
                _ => {}
            }
            has_engine = true;
        }
        if r#type == MotionEstimateThrustEquipType::Thruster {
            for equip in self
                .base
                .equip_manager
                .equipment(EquipType::Thruster, false)
            {
                let thruster = equip
                    .downcast::<ThrusterEquip>()
                    .expect("Unable to cast the equipment to ThrusterEquip.");
                *thrust += thruster.get_thrust();
            }
        } else if r#type == MotionEstimateThrustEquipType::Nudge {
            *thrust += throttle_value * self.ship_archetype().nudge_force.get();
        }
        *drag += self.ship_archetype().linear_drag.get();
        let total = *drag;
        let zone = self
            .simple_object_base()
            .current_flight_zone
            .borrow()
            .clone();
        if let Some(zone) = zone {
            *drag += zone.get_drag_modifier()
                * self.simple_object_base().zone_immersion_factor.get()
                * total;
        }
    }
    fn collect_angular_force_components(
        &self,
        axis: u32,
        throttle_value: f32,
        torque: &mut f32,
        drag: &mut f32,
    ) {
        *torque = self.steering.get_axis_steering_torque(axis, throttle_value);
        let angular = self.get_angular_drag();
        if axis == 0 {
            *drag = angular.x;
        } else if axis == 1 {
            *drag = angular.y;
        } else if axis == 2 {
            *drag = angular.z;
        }
    }
    pub fn add_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        match self.formation_leader.get() {
            Some(leader) if leader.get_id() == self.simple_object_base().id.get() => {}
            _ => return,
        }
        let mut present = false;
        let slot = match follower {
            Some(follower) => {
                let watchers = self.formation_followers.borrow().clone();
                Ship::follower_slot(&watchers, follower, &mut present)
            }
            None => None,
        };
        match slot {
            None => self
                .formation_followers
                .borrow_mut()
                .push(Watcher::new(follower)),
            Some(slot) => {
                if !present {
                    slot.copy_from(follower);
                }
            }
        }
    }
    pub fn remove_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        let watchers = self.formation_followers.borrow().clone();
        Ship::remove_follower(&watchers, follower);
    }
    pub fn get_formation_follower_count(&self) -> i32 {
        let mut count = 0;
        let watchers = self.formation_followers.borrow().clone();
        for follower in &watchers {
            if follower.get().is_some() {
                count += 1;
            }
        }
        count
    }
    pub fn get_formation_followers(
        &self,
        followers: &mut [Option<Rc<dyn SpaceObject>>],
        capacity: u32,
    ) -> i32 {
        let mut count = 0u32;
        let watchers = self.formation_followers.borrow().clone();
        for follower in &watchers {
            if follower.get().is_some() {
                if count < capacity {
                    followers[count as usize] = follower.get();
                }
                count = count.wrapping_add(1);
            }
        }
        count as i32
    }
    pub fn leaving_system_update(&self, object_id: &mut ObjectId) {
        let watchers = self.formation_followers.borrow().clone();
        for follower in &watchers {
            if let Some(followed) = follower.get()
                && followed.get_id() == *object_id
            {
                follower.copy_from(None);
            }
        }
        let watchers = self.followers.borrow().clone();
        for follower in &watchers {
            if let Some(followed) = follower.get()
                && followed.get_id() == *object_id
            {
                follower.copy_from(None);
            }
        }
        let targeted_by = self.targeted_by.borrow().clone();
        for enemy in &targeted_by {
            if let Some(watched) = enemy.get()
                && watched.simple_object_base().id.get() == *object_id
            {
                enemy.copy_from(None);
            }
        }
    }
    pub fn add_follow_follower(&self, follower: &Rc<dyn SpaceObject>) {
        if follower.get_id() == self.simple_object_base().id.get() {
            return;
        }
        let mut present = false;
        let watchers = self.followers.borrow().clone();
        let slot = Ship::follower_slot(&watchers, follower, &mut present);
        match slot {
            None => self
                .followers
                .borrow_mut()
                .push(Watcher::new(Some(follower))),
            Some(slot) => {
                if !present {
                    slot.copy_from(Some(follower));
                }
            }
        }
    }
    pub fn remove_follow_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        let watchers = self.followers.borrow().clone();
        Ship::remove_follower(&watchers, follower);
    }
    pub fn set_follow_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        self.follow_leader.set_t(leader);
    }
    pub fn set_follow_offset(&self, offset: Vector) {
        self.follow_offset.set(offset);
    }
    pub fn get_follow_leader(&self) -> Option<Rc<dyn SpaceObject>> {
        self.follow_leader.get()
    }
    pub fn get_follow_offset(&self) -> Vector {
        self.follow_offset.get()
    }
    pub fn generate_follow_offset(
        &self,
        leader: Option<&Rc<dyn ReadOnlySpaceObject>>,
        offset: &mut Transform,
    ) -> bool {
        let Some(leader) = leader else {
            return false;
        };
        let watchers = self.followers.borrow().clone();
        for (index, follower) in (1i32..).zip(watchers.iter()) {
            if let Some(followed) = follower.get()
                && followed.get_id() == leader.get_id()
            {
                let rank = ((index - 1) / Ship::FOLLOWERS_PER_RANK + 1) as f32;
                let place = Vector::new(
                    Ship::FOLLOWER_SIDE_SPACING * rank,
                    0.0 * rank,
                    rank * Ship::FOLLOWER_BACK_SPACING,
                );
                let mut turn = Matrix3::default();
                turn.set_z_rotation(
                    ((((index - 1) % Ship::FOLLOWERS_PER_RANK) as f32 * MathConstants::PI) as f64
                        * 0.5) as f32,
                );
                offset.translation = turn * place;
                let mut center = Vector::default();
                self.get_physical_radius(&mut center);
                let orientation = self.get_orientation();
                offset.translation = orientation * offset.translation + center;
                offset.orientation = orientation;
                return true;
            }
        }
        false
    }
    pub fn ship_of(object: &Rc<dyn SpaceObject>) -> Option<Rc<Ship>> {
        Ship::cast_game_object_2(object.get_common_object().as_ref())
    }
    pub fn object_of(object: &Rc<dyn SpaceObject>) -> Option<Rc<dyn GameObject>> {
        object.get_common_object()
    }
    pub fn scanner_of(equipment: &Rc<EquipManager>) -> Option<Rc<ScannerEquip>> {
        equipment.find_first(EquipType::Scanner).map(|equip| {
            equip
                .downcast::<ScannerEquip>()
                .expect("Unable to cast the equipment to ScannerEquip.")
        })
    }
    pub fn capacity_remaining(
        equipment: &Rc<EquipManager>,
        limit: i32,
        r#type: ArchetypeClassType,
    ) -> i32 {
        if limit == -1 {
            return limit;
        }
        for equip in equipment.equipment(EquipType::Cargo, false) {
            if equip.get_archetype().get_class_type() == r#type {
                let count = equip
                    .downcast::<CargoEquip>()
                    .expect("Unable to cast the equipment to CargoEquip.")
                    .get_count() as i32;
                return if count <= limit { limit - count } else { 0 };
            }
        }
        limit
    }
    pub fn follower_slot(
        watchers: &[SpaceObjectWatcher],
        follower: &Rc<dyn SpaceObject>,
        present: &mut bool,
    ) -> Option<SpaceObjectWatcher> {
        *present = false;
        for watcher in watchers {
            let Some(watched) = watcher.get() else {
                return Some(watcher.clone());
            };
            if watched.get_id() == follower.get_id() {
                *present = true;
                return Some(watcher.clone());
            }
        }
        None
    }
    fn find_lane_action(&self) -> Option<Rc<LaneAction>> {
        let action = self.actions.find(Some("LaneAction"))?;
        let any: Rc<dyn Any> = action;
        Some(
            any.downcast::<LaneAction>()
                .unwrap_or_else(|_| panic!("Unable to cast the action to LaneAction.")),
        )
    }
    fn read_only(object: &Rc<dyn SpaceObject>) -> Rc<dyn ReadOnlySpaceObject> {
        object.clone()
    }
    pub fn remove_follower(
        watchers: &[SpaceObjectWatcher],
        follower: Option<&Rc<dyn SpaceObject>>,
    ) {
        if let Some(follower) = follower {
            for watcher in watchers {
                if let Some(watched) = watcher.get()
                    && watched.get_id() == follower.get_id()
                {
                    watcher.copy_from(None);
                    return;
                }
            }
        }
    }
}

impl EngineObject for Ship {
    fn engine_object_base(&self) -> &EngineObjectBase {
        &self.base.base.base.base
    }
    fn engine_object_rc(&self) -> Rc<dyn EngineObject> {
        self.rc()
    }
    fn destruct(&self) {
        self.actions.free();
        self.flush_animations();
        self.actions.delete();
        self.strafe_engine.delete();
        self.nudge_engine.delete();
        self.steering.delete();
        let mut bay_animation = self.bay_animation.borrow().clone();
        bay_animation.destruct();
        *self.bay_animation.borrow_mut() = bay_animation;
        self.target.delete();
        let targeted_by = self.targeted_by.borrow().clone();
        for watcher in &targeted_by {
            watcher.delete();
        }
        let followers = self.followers.borrow().clone();
        for watcher in &followers {
            watcher.delete();
        }
        self.follow_leader.delete();
        let formation_followers = self.formation_followers.borrow().clone();
        for watcher in &formation_followers {
            watcher.delete();
        }
        self.formation_leader.delete();
        self.controller_state.delete();
        crate::common::equipped_object_destruct(self);
    }
}

impl GameObject for Ship {
    fn game_object_base(&self) -> &GameObjectBase {
        &self.base.base.base
    }
    fn game_object_rc(&self) -> Rc<dyn GameObject> {
        self.rc()
    }
    fn open(&self, root: Rc<dyn ArchetypeRoot>) {
        crate::common::simple_object_open(self, root)
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> i32 {
        if level != UpdateLevel::Dumb {
            self.actions.update(delta);
        }
        self.update_zones();
        crate::common::equipped_object_update(self, delta, level);
        let this: Rc<dyn GameObject> = self.rc();
        if level != UpdateLevel::Dumb {
            PhysicsSystem::wakeup(&this);
            let linear = self.get_linear_drag() / self.get_mass();
            let angular = self.get_angular_drag();
            let inertia = PhysicsSystem::get_moment_of_inertia(&this);
            let damping = Vector::new(
                angular.x / inertia.x,
                angular.y / inertia.y,
                angular.z / inertia.z,
            );
            PhysicsSystem::set_damping(&this, linear, damping);
        }
        let handle = self.bay_animation.borrow().handle.clone();
        if self.bay_state.get() == BayState::Opening {
            let duration = handle.as_ref().map_or(0.0, |handle| handle.duration());
            if handle.as_ref().map_or(-1.0, |handle| handle.current_time()) >= duration {
                self.bay_state.set(BayState::Open);
            }
        } else if self.bay_state.get() == BayState::Closing
            && handle.as_ref().map_or(-1.0, |handle| handle.current_time()) <= 0.0
        {
            self.bay_state.set(BayState::Closed);
        }
        *self.atmosphere_solar.borrow_mut() = None;
        let database = self.simple_object_base().object_database.borrow().clone();
        if let Some(database) = database
            && PhysicsSystem::get_collision_state(&this)
        {
            let spatial = database.get_spatial(ObjectTypeSet::solars());
            if let Some(spatial) = spatial {
                let found = Ship::atmosphere_query();
                found.clear();
                if spatial.query(
                    GeometrySphere::new_sphere_center_sphere_radius(
                        self.get_position(),
                        Ship::ATMOSPHERE_SEARCH_RADIUS,
                    ),
                    &found,
                ) > 0
                {
                    let mut result_index = 0u32;
                    while result_index < found.count.get() {
                        let solar = Solar::cast_game_object_2(
                            Ship::object_of(&found.require(result_index)).as_ref(),
                        );
                        if let Some(solar) = solar
                            && solar.get_atmosphere_immersion(self.get_position()) > 0.0
                        {
                            *self.atmosphere_solar.borrow_mut() = Some(solar);
                            break;
                        }
                        result_index += 1;
                    }
                }
                found.clear();
            }
        }
        if let Some(target) = self.target.get()
            && !target.is_targetable()
        {
            self.set_target(None);
            self.sub_target.set(SubObjectIds::NONE);
        }
        0
    }
    fn disable_controllers(&self) {
        crate::common::equipped_object_disable_controllers(self);
        self.steering.disable_controller();
        self.nudge_engine.disable_controller();
        self.strafe_engine.disable_controller();
        let controller: Rc<dyn PhysicsSystemIController> = self.rc();
        <dyn PhysicsSystemIController>::un_register(&controller);
    }
    fn enable_controllers(&self) {
        crate::common::equipped_object_enable_controllers(self);
        self.steering.enable_controller();
        self.nudge_engine.enable_controller();
        self.strafe_engine.enable_controller();
        let controller: Rc<dyn PhysicsSystemIController> = self.rc();
        let object: Rc<dyn GameObject> = self.rc();
        <dyn PhysicsSystemIController>::register(&controller, &object);
    }
    fn unmake_physical(&self) {
        crate::common::simple_object_unmake_physical(self)
    }
    fn get_physical_radius(&self, center: &mut Vector) -> f32 {
        crate::common::simple_object_get_physical_radius(self, center)
    }
    fn beam_object(&self, position: Vector, orientation: Matrix3, wake: bool) {
        crate::common::simple_object_beam_object(self, position, orientation, wake)
    }
}

impl SimpleObject for Ship {
    fn simple_object_base(&self) -> &SimpleObjectBase {
        &self.base.base
    }
    fn simple_object_rc(&self) -> Rc<dyn SimpleObject> {
        self.rc()
    }
    fn is_targetable(&self) -> bool {
        crate::common::equipped_object_is_targetable(self)
    }
    fn initialize_physics(&self, velocity: Vector, angular_velocity: Vector) {
        let parms = PhysicsSystemCreateParameters::new();
        parms.collision_group.set(PhysicsSystem::collision_group_of(
            self.simple_object_base().id.get(),
        ));
        parms.unmovable.set(false);
        parms
            .mass
            .set(self.ship_archetype().archetype_root_base().mass.get());
        parms.anim_technique.set(GameObjectBase::ANIM_ATTACHED);
        parms
            .system
            .set(self.required_object_database().required_system().get_id());
        parms.collision_state.set(false);
        if self
            .ship_archetype()
            .archetype_root_base()
            .has_rotation_inertia
            .get()
        {
            parms.has_inertia.set(true);
            parms.moment_of_inertia.set(
                self.ship_archetype()
                    .archetype_root_base()
                    .rotation_inertia
                    .get(),
            );
        }
        let this: Rc<dyn GameObject> = self.rc();
        PhysicsSystem::make_physical(this.clone(), &parms);
        if self.game_object_base().physical.borrow().is_some() {
            PhysicsSystem::add_to_velocity(&this, velocity);
            PhysicsSystem::add_to_local_angular_velocity(
                &this,
                self.get_orientation().transpose() * angular_velocity,
            );
        } else {
            liberty_platform::Log::error(&format!(
                "Ship.InitializePhysics: Failed to create the physics object for {}. Expect a crash.",
                self.ship_archetype()
                    .archetype_root_base()
                    .archetype_file
                    .borrow()
                    .value
            ));
        }
    }
    fn get_name(&self) -> StringId {
        self.get_archetype().archetype_root_base().ids_name.get()
    }
    fn connect(&self, database: Option<Rc<dyn SpaceObjectDatabase>>) {
        crate::common::equipped_object_connect(self, database)
    }
    fn disconnect(&self, database: Option<&Rc<dyn SpaceObjectDatabase>>) {
        crate::common::equipped_object_disconnect(self, database)
    }
}

impl EquippedObject for Ship {
    fn equipped_object_base(&self) -> &EquippedObjectBase {
        &self.base
    }
    fn equipped_object_rc(&self) -> Rc<dyn EquippedObject> {
        self.rc()
    }
    fn alloc_equip(
        &self,
        id: u16,
        equipment_archetype: &Rc<dyn ArchetypeEquipment>,
        temporary: bool,
    ) -> Option<Rc<dyn Equip>> {
        let owner: Rc<dyn EquippedObject> = self.rc();
        match equipment_archetype.get_class_type() {
            ArchetypeClassType::Engine => Some(EngineEquip::new(
                &self.rc(),
                id,
                &equipment_archetype_as::<ArchetypeEngine>(equipment_archetype),
                temporary,
            )),
            ArchetypeClassType::Thruster => Some(ThrusterEquip::new(
                &owner,
                id,
                &equipment_archetype_as::<ArchetypeThruster>(equipment_archetype),
                temporary,
            )),
            ArchetypeClassType::Tractor => Some(TractorEquip::new(
                &self.rc(),
                id,
                &equipment_archetype_as::<ArchetypeTractor>(equipment_archetype),
                temporary,
            )),
            _ => {
                crate::common::equipped_object_alloc_equip(self, id, equipment_archetype, temporary)
            }
        }
    }
    fn flush_animations(&self) {
        let handle = self.bay_animation.borrow().handle.clone();
        AnimationDatabase::remove_script(handle.as_ref());
        if let Some(handle) = handle {
            handle.stop();
            handle.dispose();
            self.bay_animation.borrow_mut().handle = None;
        }
        crate::common::equipped_object_flush_animations(self);
    }
}

impl IInstanceHandler for Ship {
    fn bounds(&self) -> BoundingSphere {
        crate::common::engine_object_bounds(self)
    }
    fn set_bounds(&self, bounds: BoundingSphere) {
        crate::common::engine_object_set_bounds(self, bounds)
    }
    fn initialize_instance(&self, instance: &Rc<EngineInstance>) {
        crate::common::engine_object_initialize_instance(self, instance)
    }
    fn create_instance(&self) {
        crate::common::engine_object_create_instance(self)
    }
    fn destroy_instance(&self) {
        crate::common::game_object_destroy_instance(self)
    }
    fn set_position(&self, position: Vector) {
        crate::common::engine_object_set_position(self, position)
    }
    fn get_position(&self) -> Vector {
        crate::common::engine_object_get_position(self)
    }
    fn set_orientation(&self, orientation: Matrix3) {
        crate::common::engine_object_set_orientation(self, orientation)
    }
    fn get_orientation(&self) -> Matrix3 {
        crate::common::engine_object_get_orientation(self)
    }
    fn set_transform(&self, transform: Transform) {
        crate::common::engine_object_set_transform(self, transform)
    }
    fn get_transform(&self) -> Transform {
        crate::common::engine_object_get_transform(self)
    }
    fn joint_changed(&self) -> bool {
        crate::common::engine_object_joint_changed(self)
    }
}

impl IPhysicsObjectUser for Ship {
    fn has_part(&self, part: u32) -> bool {
        crate::common::game_object_has_part(self, part)
    }
}

impl IWatchable for Ship {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::simple_object_watchable_state(self)
    }
}

impl PhysicsSystemIController for Ship {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for Ship {
    fn simulate(&self, _delta_time: f32) {}
}

pub struct ShipCreateParameters {
    pub this: Weak<Self>,
    pub base: EquippedObjectCreateParametersBase,
    pub rank: Cell<u32>,
    pub using_tradelane: Cell<bool>,
}

impl ShipCreateParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EquippedObjectCreateParametersBase::new(),
            rank: Cell::new(0),
            using_tradelane: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl SimpleObjectCreateParameters for ShipCreateParameters {
    fn simple_object_create_parameters_base(&self) -> &SimpleObjectCreateParametersBase {
        &self.base.base
    }
    fn simple_object_create_parameters_rc(&self) -> Rc<dyn SimpleObjectCreateParameters> {
        self.rc()
    }
}

impl EquippedObjectCreateParameters for ShipCreateParameters {
    fn equipped_object_create_parameters_base(&self) -> &EquippedObjectCreateParametersBase {
        &self.base
    }
    fn equipped_object_create_parameters_rc(&self) -> Rc<dyn EquippedObjectCreateParameters> {
        self.rc()
    }
}
