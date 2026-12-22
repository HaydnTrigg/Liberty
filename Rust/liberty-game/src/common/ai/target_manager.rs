use crate::common::AttackWeapons;
use crate::common::ClientId;
use crate::common::DirectiveInfoKind;
use crate::common::GeometrySphere;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::ReadOnlySpaceObject;
use crate::common::Reputation;
use crate::common::Ship;
use crate::common::SpaceObject;
use crate::common::SubObjectIds;
use crate::common::ZoneProperties;
use crate::common::ai::BehaviorType;
use crate::common::ai::CombatState;
use crate::common::ai::Formation;
use crate::common::ai::PilotState;
use crate::common::ai::ShipInfo;
use crate::game_random::GameRandom;
use crate::server::AttackTarget;
use crate::server::FieldTargeting;
use crate::server::ShipAiDirectivePriority;
use crate::server::ShipAiPersonality;
use crate::server::ShipAiScanResponse;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static TARGET_MANAGER_ATTACK_TYPE_MASKS: RefCell<Vec<ObjectTypeSet>> = RefCell::new(initial_attack_type_masks());
    static TARGET_MANAGER_PLAYER_ENEMY_CLAMP_MINIMUM: Cell<i32> = const { Cell::new(2) };
    static TARGET_MANAGER_PLAYER_ENEMY_CLAMP_MAXIMUM: Cell<i32> = const { Cell::new(2) };
    static TARGET_MANAGER_ZONE_DENSITY_DENSITY_LEVELS: RefCell<Vec<Vec<i32>>> = RefCell::new(initial_density_levels());
}

pub struct TargetManager {
    pub this: Weak<Self>,
    pub pilot: Weak<PilotState>,
    pub mode: Cell<CombatState>,
    pub threat: Cell<f32>,
    pub forced_target_count: Cell<i32>,
    pub forced_targets: RefCell<Vec<ObjectId>>,
    pub combat_position: Cell<Vector>,
    pub drifting: Cell<bool>,
    pub drift_time: Cell<f32>,
    pub weapons: Cell<AttackWeapons>,
}

impl TargetManager {
    pub const MAX_CANDIDATES: i32 = 16;
    pub const MAX_FORCED_TARGETS: i32 = 8;
    pub const COMBAT_DRIFT_TIME: f32 = 10.0;
    pub fn with_attack_type_masks<R>(f: impl FnOnce(&RefCell<Vec<ObjectTypeSet>>) -> R) -> R {
        TARGET_MANAGER_ATTACK_TYPE_MASKS.with(f)
    }
    pub fn player_enemy_clamp_minimum() -> i32 {
        TARGET_MANAGER_PLAYER_ENEMY_CLAMP_MINIMUM.with(Cell::get)
    }
    pub fn set_player_enemy_clamp_minimum(value: i32) {
        TARGET_MANAGER_PLAYER_ENEMY_CLAMP_MINIMUM.with(|cell| cell.set(value));
    }
    pub fn player_enemy_clamp_maximum() -> i32 {
        TARGET_MANAGER_PLAYER_ENEMY_CLAMP_MAXIMUM.with(Cell::get)
    }
    pub fn set_player_enemy_clamp_maximum(value: i32) {
        TARGET_MANAGER_PLAYER_ENEMY_CLAMP_MAXIMUM.with(|cell| cell.set(value));
    }
    pub fn new(pilot: Weak<PilotState>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            pilot,
            mode: Cell::new(CombatState::default()),
            threat: Cell::new(0.0),
            forced_target_count: Cell::new(0),
            forced_targets: RefCell::new(vec![
                ObjectId::default();
                Self::MAX_FORCED_TARGETS as usize
            ]),
            combat_position: Cell::new(Vector::default()),
            drifting: Cell::new(false),
            drift_time: Cell::new(0.0),
            weapons: Cell::new(AttackWeapons::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pilot(&self) -> Rc<PilotState> {
        self.pilot.upgrade().expect("The pilot is gone.")
    }
    pub fn get_target(&self) -> Option<Rc<dyn SpaceObject>> {
        let mut target = None;
        self.pilot().required_ship().get_target(&mut target);
        target
    }
    pub fn initialize(&self) {
        self.mode.set(CombatState::NoTarget);
        self.forced_target_count.set(0);
        self.threat.set(0.5);
        self.combat_position.set(Vector::default());
        self.drift_time.set(0.0);
        self.drifting.set(false);
    }
    pub fn get_zone_density(
        &self,
        game_object: &Rc<dyn SpaceObject>,
        density: &Rc<TargetManagerZoneDensity>,
    ) -> bool {
        let system = self.pilot().manager().required_database().required_system();
        let properties = system.get_zone_properties(
            GeometrySphere::new_sphere_center_sphere_radius(game_object.get_position(), 20.0),
        );
        if (properties & ZoneProperties::Damage) != ZoneProperties::None {
            return false;
        }

        density.clear();
        let mut levels = density.levels.borrow_mut();
        if (properties & ZoneProperties::ObjectDensityLow) != ZoneProperties::None {
            levels[0] = 1;
        }
        if (properties & ZoneProperties::ObjectDensityMedium) != ZoneProperties::None {
            levels[0] = 2;
        }
        if (properties & ZoneProperties::ObjectDensityHigh) != ZoneProperties::None {
            levels[0] = 3;
        }
        if (properties & ZoneProperties::DangerDensityLow) != ZoneProperties::None {
            levels[1] = 1;
        }
        if (properties & ZoneProperties::DangerDensityMedium) != ZoneProperties::None {
            levels[1] = 2;
        }
        if (properties & ZoneProperties::DangerDensityHigh) != ZoneProperties::None {
            levels[1] = 3;
        }
        if (properties & ZoneProperties::Nebula) != ZoneProperties::None {
            levels[2] = 1;
        }
        true
    }
    pub fn in_field_range(
        &self,
        game_object: &Rc<dyn SpaceObject>,
        field_targeting: FieldTargeting,
    ) -> bool {
        let density = TargetManagerZoneDensity::new();
        if !self.get_zone_density(game_object, &density) {
            return false;
        }
        density.get_level() <= field_targeting as i32
    }
    pub fn update(&self, delta_time: f32) {
        if self.drifting.get() {
            self.drift_time.set(self.drift_time.get() + delta_time);
            if self.drift_time.get() > Self::COMBAT_DRIFT_TIME {
                self.drift_time.set(0.0);
                self.combat_position.set(Vector::default());
                self.drifting.set(false);
            }
        }
    }
    pub fn choose_target(&self) {
        let pilot = self.pilot();
        let manager = pilot.manager();
        let pathfinder = manager.pathfind_manager.clone();
        let personality = pilot.personality.clone();

        let leader = pilot.formation.get_formation_leader();
        let mut leader_target: Option<Rc<dyn SpaceObject>> = None;
        let mut follower = false;
        let leader_is_other = match leader.as_ref() {
            Some(leader) => !same_object(Some(leader), pilot.ship.get().as_ref()),
            None => false,
        };
        if leader_is_other {
            if pilot.formation.leader_holds_fire.get() {
                self.set_target(None, SubObjectIds::NONE);
                return;
            }
            follower = true;
            leader
                .as_ref()
                .expect("The leader exists.")
                .get_target(&mut leader_target);
            if personality.job.wait_for_leader_target.get() && leader_target.is_none() {
                return;
            }
        } else {
            let directive = manager.get_current_directive();
            let holds_fire = directive.kind.get() == DirectiveInfoKind::Behavior
                && directive.fire_weapons.get() == ShipAiDirectivePriority::HoldFire;
            let behavior = directive.behavior.get();
            if behavior != BehaviorType::Delay && behavior != BehaviorType::Idle && holds_fire {
                return;
            }
        }

        if self.drifting.get() {
            return;
        }

        let position = pilot.required_ship().get_position();
        if self.mode.get() == CombatState::Attacking
            && FastMath::length(self.combat_position.get() - position)
                >= personality.job.combat_drift_distance.get()
        {
            let callback = manager.content_callback.borrow().clone();
            if let Some(callback) = callback {
                callback.combat_drift_event();
            }
            self.drifting.set(true);
            self.set_mode(CombatState::NoTarget);
            self.set_target(None, SubObjectIds::NONE);
            return;
        }

        let field_check = self.in_field_range(
            &pilot.own_ship.get_ship(),
            personality.job.field_targeting.get(),
        );

        let mut attitude_limit = Reputation::HOSTILE_REPUTATION;
        let ships = pilot.surroundings.get_ships();
        for ship in &ships {
            let mut my_attitude = 0.0f32;
            let mut their_attitude = 0.0f32;
            ship.get_attitude(&mut my_attitude, &mut their_attitude);
            if my_attitude <= Reputation::MIN_REPUTATION
                && FastMath::length(ship.get_transform().translation - position)
                    < personality.get_range_threshold_value()
            {
                attitude_limit = Reputation::MIN_REPUTATION;
            }
        }

        let ratio =
            personality.get_toughness_ratio(personality.job.scene_toughness_threshold.get());
        self.threat.set(self.get_threat());
        if self.threat.get() != 0.0 && self.threat.get() > ratio {
            self.set_mode(CombatState::TooHostile);
            return;
        }

        let mut zone_direction = Vector::default();
        let anywhere = pathfinder.get_user_zone_direction(&mut zone_direction);

        let mut count = 0usize;
        let mut candidates: Vec<Rc<ShipInfo>> = Vec::with_capacity(Self::MAX_CANDIDATES as usize);
        let mut forced_index = 0i32;
        while forced_index < self.forced_target_count.get() {
            let forced_id = self.forced_targets.borrow()[forced_index as usize];
            let forced = pilot.surroundings.find(forced_id);
            if let Some(forced) = forced {
                if count < Self::MAX_CANDIDATES as usize {
                    candidates.push(ShipInfo::new(pilot.ship.get().as_ref(), &forced));
                    count += 1;
                }
            } else {
                self.forced_target_count
                    .set(self.forced_target_count.get() - 1);
                let mut forced_targets = self.forced_targets.borrow_mut();
                forced_targets[forced_index as usize] =
                    forced_targets[self.forced_target_count.get() as usize];
                forced_index -= 1;
            }
            forced_index += 1;
        }

        for ship in &ships {
            if ship.get_object_type().is_solar() {
                let mut hit_points = 1.0f32;
                ship.get_ship().get_status(&mut hit_points);
                if hit_points == 0.0 {
                    continue;
                }
            }

            if !personality.job.allow_player_targeting.get() && ship.is_player() {
                continue;
            }
            if ship
                .get_my_attitude()
                .partial_cmp(&attitude_limit)
                .is_none_or(Ordering::is_gt)
            {
                continue;
            }
            if FastMath::length(ship.get_ship().get_transform().translation - position)
                .partial_cmp(&personality.get_range_threshold_value())
                .is_none_or(Ordering::is_ge)
            {
                continue;
            }
            if leader_is_other {
                let from_leader = ship.get_ship().get_transform().translation
                    - leader.as_ref().expect("The leader exists.").get_position();
                if FastMath::length(from_leader)
                    > personality.job.maximum_leader_target_distance.get()
                {
                    continue;
                }
            }
            if field_check
                && !self.in_field_range(&ship.get_ship(), personality.job.field_targeting.get())
            {
                continue;
            }
            if (anywhere || pathfinder.in_user_zone(ship.get_center()))
                && count < Self::MAX_CANDIDATES as usize
            {
                candidates.push(ship.clone());
                count += 1;
            }
        }

        let mut attack_weapons = AttackWeapons::all();
        if count > 0 {
            let current = self.get_target();
            let chosen = self.pick_target(
                &mut candidates,
                count as i32,
                current.as_ref(),
                &mut attack_weapons,
            );
            if let Some(chosen) = chosen {
                self.weapons.set(attack_weapons);
                let chosen_ship = chosen.get_ship();
                self.set_target(Some(&chosen_ship), SubObjectIds::NONE);
                self.set_mode(CombatState::Attacking);

                if personality.job.force_attack_formation.get() {
                    if follower {
                        if !same_object(leader_target.as_ref(), self.get_target().as_ref()) {
                            self.set_target(leader_target.as_ref(), SubObjectIds::NONE);
                        }
                    } else {
                        let mut followers: Vec<Option<Rc<dyn SpaceObject>>> =
                            vec![None; Formation::MAX_FOLLOWERS as usize];
                        let ship_object = pilot.required_ship();
                        let ship_object: &dyn ReadOnlySpaceObject = &*ship_object;
                        let own = ship_object.require_common_object::<Ship>();
                        let follower_count = own.get_formation_followers(
                            &mut followers,
                            Formation::MAX_FOLLOWERS as u32,
                        ) as u32;
                        for follower_index in 0..follower_count {
                            if let Some(wingman) = &followers[follower_index as usize]
                                && !wingman.is_player()
                            {
                                wingman.set_target(
                                    Some(&chosen_ship),
                                    SubObjectIds::NONE,
                                    ClientId::local(),
                                );
                            }
                        }
                    }
                }
                return;
            }
        }

        self.set_target(None, SubObjectIds::NONE);
        self.set_mode(CombatState::NoTarget);
    }
    pub fn set_mode(&self, new_mode: CombatState) {
        if self.mode.get() == new_mode {
            return;
        }

        self.mode.set(new_mode);
        let pilot = self.pilot();
        let callback = pilot.manager().content_callback.borrow().clone();
        if let Some(callback) = callback {
            let receiver = if new_mode == CombatState::Attacking {
                self.get_target()
                    .map(|target| target.get_id())
                    .unwrap_or(ObjectId::none())
            } else {
                ObjectId::none()
            };
            callback.combat_state_notification(new_mode, pilot.required_ship().get_id(), receiver);
        }
        if new_mode == CombatState::Attacking {
            self.combat_position
                .set(pilot.own_ship.get_transform().translation);
        }
    }
    pub fn get_threat(&self) -> f32 {
        let pilot = self.pilot();
        let mut hostile = 0.0f32;
        let mut friendly = pilot.required_ship().get_toughness() as f32;

        for ship in pilot.surroundings.get_ships() {
            let r#type = ship.get_object_type();
            if r#type.is_ship()
                || r#type == ObjectType::Satellite
                || r#type == ObjectType::Station
                || r#type == ObjectType::MissionSatellite
            {
                if ship.get_their_attitude() <= Reputation::HOSTILE_REPUTATION
                    || ship.get_my_attitude() <= Reputation::HOSTILE_REPUTATION
                {
                    hostile += ship.get_ship().get_toughness() as f32;
                } else if ship.get_their_attitude() >= Reputation::FRIENDLY_REPUTATION {
                    friendly += ship.get_ship().get_toughness() as f32;
                }
            }
        }

        let total = friendly + hostile;
        if total > 0.01 {
            return hostile / total;
        }
        0.0
    }
    pub fn in_attack_order(&self, ship: &Rc<ShipInfo>) -> bool {
        let pilot = self.pilot();
        let orders = Self::count_attack_orders(&pilot.personality);
        for order_index in 0..orders {
            let order_type =
                pilot.personality.job.attack_orders.borrow()[order_index as usize].r#type;
            if Self::with_attack_type_masks(|masks| masks.borrow()[order_type as usize])
                .contains(ship.get_object_type())
            {
                return true;
            }
        }
        false
    }
    pub fn set_player_enemy_clamp(&self, minimum: i32, maximum: i32) {
        Self::set_player_enemy_clamp_minimum(minimum);
        Self::set_player_enemy_clamp_maximum(maximum);
    }
    pub fn pick_target(
        &self,
        candidates: &mut [Rc<ShipInfo>],
        count: i32,
        current: Option<&Rc<dyn SpaceObject>>,
        target_weapons: &mut AttackWeapons,
    ) -> Option<Rc<ShipInfo>> {
        let pilot = self.pilot();
        let mut match_count = 0usize;
        *target_weapons = AttackWeapons::all();

        for candidate in &candidates[..count.max(0) as usize] {
            if self.is_forced(candidate.get_id()) {
                return Some(candidate.clone());
            }
        }

        let orders = Self::count_attack_orders(&pilot.personality);
        let mut matches: Vec<Option<Rc<ShipInfo>>> = vec![None; Self::MAX_CANDIDATES as usize];
        let mut order_index = 0;
        while order_index < orders && match_count == 0 {
            let order = pilot.personality.job.attack_orders.borrow()[order_index as usize];
            let types = Self::with_attack_type_masks(|masks| masks.borrow()[order.r#type as usize]);
            for candidate in &candidates[..count.max(0) as usize] {
                let candidate = candidate.clone();
                let mut r#match = types.contains(candidate.get_object_type());
                if candidate.get_ship().is_player() {
                    r#match = types.overlaps(ObjectTypeSet::create(&[
                        ObjectType::Fighter,
                        ObjectType::Freighter,
                    ]));
                }
                if r#match
                    && FastMath::length(
                        candidate.get_center() - pilot.required_ship().get_position(),
                    ) <= order.distance
                {
                    matches[match_count] = Some(candidate);
                    match_count += 1;
                    *target_weapons = order.weapons;
                }
            }
            order_index += 1;
        }

        let mut pick: i32 = -1;
        let mut match_index: i32 = 0;
        while match_index < match_count as i32 {
            let entry = matches[match_index as usize]
                .clone()
                .expect("The match exists.");
            if !entry.is_player() {
                match_index += 1;
                continue;
            }
            let Some(ship) =
                Ship::cast_game_object_2(entry.get_ship().get_common_object().as_ref())
            else {
                match_index += 1;
                continue;
            };
            let attackers = ship.get_targeted_enemy_count();
            if attackers > Self::player_enemy_clamp_maximum() && match_count > 1 {
                let start = match_index as usize;
                for index in 0..match_count - (start + 1) {
                    matches[start + index] = matches[start + 1 + index].clone();
                }
                match_count -= 1;
                continue;
            }
            if attackers < Self::player_enemy_clamp_minimum() {
                pick = match_index;
                break;
            }
            match_index += 1;
        }

        if match_count > 0 {
            let mut chosen_index = GameRandom::next(match_count as i32);
            if pick != -1 {
                chosen_index = pick;
            } else if let Some(current) = current {
                for (index, entry) in matches.iter().take(match_count).enumerate() {
                    if same_object(
                        entry.as_ref().map(|entry| entry.get_ship()).as_ref(),
                        Some(current),
                    ) {
                        chosen_index = index as i32;
                        break;
                    }
                }
            }
            return matches[chosen_index as usize].clone();
        }
        None
    }
    pub fn set_target(&self, target: Option<&Rc<dyn SpaceObject>>, subtarget_id: u16) {
        let current = self.get_target();
        if !same_object(current.as_ref(), target) {
            let different = match (current.as_ref(), target) {
                (Some(current), Some(target)) => current.get_id() != target.get_id(),
                _ => true,
            };
            if different {
                self.pilot()
                    .required_ship()
                    .set_target(target, subtarget_id, ClientId::local());
            }
        }
    }
    pub fn get_scan_response(&self) -> ShipAiScanResponse {
        let pilot = self.pilot();
        pilot.surroundings.invalidate();
        if self.get_threat()
            >= pilot
                .personality
                .get_toughness_ratio(pilot.personality.job.loot_flee_threshold.get())
        {
            return ShipAiScanResponse::Comply;
        }
        ShipAiScanResponse::Refuse
    }
    pub fn is_forced(&self, target: ObjectId) -> bool {
        let forced_targets = self.forced_targets.borrow();
        forced_targets
            .iter()
            .take(self.forced_target_count.get().max(0) as usize)
            .any(|forced| *forced == target)
    }
    pub fn clear_forced_targets(&self) {
        self.forced_target_count.set(0);
    }
    pub fn submit_forced_target(&self, target: ObjectId) -> bool {
        if self.forced_target_count.get() >= Self::MAX_FORCED_TARGETS {
            return false;
        }
        if self.is_forced(target) {
            return false;
        }
        let index = self.forced_target_count.get() as usize;
        self.forced_targets.borrow_mut()[index] = target;
        self.forced_target_count
            .set(self.forced_target_count.get() + 1);
        true
    }
    pub fn count_attack_orders(personality: &Rc<ShipAiPersonality>) -> i32 {
        let mut orders = 0;
        while personality.job.attack_orders.borrow()[orders as usize].r#type != AttackTarget::End {
            orders += 1;
        }
        orders
    }
}

fn same_object(first: Option<&Rc<dyn SpaceObject>>, second: Option<&Rc<dyn SpaceObject>>) -> bool {
    match (first, second) {
        (Some(first), Some(second)) => std::ptr::addr_eq(Rc::as_ptr(first), Rc::as_ptr(second)),
        (None, None) => true,
        _ => false,
    }
}

fn initial_attack_type_masks() -> Vec<ObjectTypeSet> {
    vec![
        ObjectTypeSet::create(&[ObjectType::Fighter]),
        ObjectTypeSet::create(&[ObjectType::Freighter]),
        ObjectTypeSet::create(&[ObjectType::Transport]),
        ObjectTypeSet::create(&[ObjectType::Gunboat]),
        ObjectTypeSet::create(&[ObjectType::Cruiser]),
        ObjectTypeSet::create(&[ObjectType::Capital]),
        ObjectTypeSet::create(&[ObjectType::TradelaneRing]),
        ObjectTypeSet::create(&[ObjectType::JumpGate]),
        ObjectTypeSet::create(&[ObjectType::WeaponsPlatform]),
        ObjectTypeSet::create(&[ObjectType::DestroyableDepot]),
        ObjectTypeSet::create(&[
            ObjectType::Moon,
            ObjectType::Planet,
            ObjectType::Sun,
            ObjectType::BlackHole,
            ObjectType::Satellite,
            ObjectType::DockingRing,
            ObjectType::Station,
            ObjectType::AirlockGate,
            ObjectType::JumpHole,
            ObjectType::NonTargetable,
            ObjectType::MissionSatellite,
        ]),
        ObjectTypeSet::all(),
        ObjectTypeSet::create(&[]),
    ]
}

fn initial_density_levels() -> Vec<Vec<i32>> {
    vec![vec![0, 0, 0], vec![1, 0, 0], vec![2, 1, 1]]
}

#[derive(Default)]
pub struct TargetManagerZoneDensity {
    pub this: Weak<Self>,
    pub levels: RefCell<Vec<i32>>,
}

impl TargetManagerZoneDensity {
    pub fn with_density_levels<R>(f: impl FnOnce(&RefCell<Vec<Vec<i32>>>) -> R) -> R {
        TARGET_MANAGER_ZONE_DENSITY_DENSITY_LEVELS.with(f)
    }
    pub fn new() -> Rc<Self> {
        let density = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            levels: RefCell::new(vec![0; 3]),
        });
        density.clear();
        density
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        let mut levels = self.levels.borrow_mut();
        for kind in 0..3 {
            levels[kind] = 0;
        }
    }
    pub fn get_level(&self) -> i32 {
        let levels = self.levels.borrow();
        Self::with_density_levels(|density_levels| {
            let density_levels = density_levels.borrow();
            for level in 0..3 {
                let mut fits = true;
                for kind in 0..3 {
                    if levels[kind] > density_levels[level][kind] {
                        fits = false;
                    }
                }
                if fits {
                    return level as i32;
                }
            }
            3
        })
    }
}
