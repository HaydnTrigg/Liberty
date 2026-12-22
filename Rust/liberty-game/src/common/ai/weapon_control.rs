use crate::arrays::Arrays;
use crate::common::BaseWatcher;
use crate::common::ClientId;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::EquipmentValue;
use crate::common::EquipmentValueType;
use crate::common::EquippedObject;
use crate::common::EquippedObjectBase;
use crate::common::LauncherEquip;
use crate::common::LauncherEquipBase;
use crate::common::MunitionKind;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemRayHit;
use crate::common::RandomPoints;
use crate::common::Reputation;
use crate::common::Ship;
use crate::common::Solar;
use crate::common::SpaceObject;
use crate::common::SubObjectIds;
use crate::common::Watcher;
use crate::common::ai::BehaviorManager;
use crate::common::ai::CombatState;
use crate::common::ai::FireSlot;
use crate::common::ai::GunFireCheck;
use crate::common::ai::NpcCreationType;
use crate::common::ai::PilotState;
use crate::common::ai::RandomTimer;
use crate::common::ai::TurnHelper;
use crate::common::ai::WeaponInfo;
use crate::common::ai::WeaponKind;
use crate::game_random::GameRandom;
use crate::server::FireStyle;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

pub struct WeaponControl {
    pub this: Weak<Self>,
    pub pilot: Weak<PilotState>,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub target_type: Cell<ObjectType>,
    pub aim_offset: Cell<Vector>,
    pub aim_time: Cell<f32>,
    pub target_cruise_time: Cell<f32>,
    pub turret_timer: Cell<RandomTimer>,
    pub guns: Vec<Rc<WeaponInfo>>,
    pub gun_count: Cell<i32>,
    pub mines: Vec<Rc<WeaponInfo>>,
    pub mine_count: Cell<i32>,
    pub gun_fire_interval_time: Cell<f32>,
    pub gun_fire_interval_variance_percent: Cell<f32>,
    pub auto_turret_interval_time: Cell<f32>,
    pub gun_fire_burst_interval_time: Cell<f32>,
    pub gun_fire_burst_interval_variance_percent: Cell<f32>,
    pub gun_fire_no_burst_interval_time: Cell<f32>,
    pub auto_turret_burst_interval_time: Cell<f32>,
    pub auto_turret_no_burst_interval_time: Cell<f32>,
    pub auto_turret_burst_interval_variance_percent: Cell<f32>,
    pub missile_launch_interval_time: Cell<f32>,
    pub missile_launch_interval_variance_percent: Cell<f32>,
    pub missile_launch_cone_angle: Cell<f32>,
    pub missile_launch_range: Cell<f32>,
    pub mine_launch_cone_angle: Cell<f32>,
    pub time_since_mine_check: Cell<f32>,
    pub enemy_behind: Cell<bool>,
    pub gun_fire_accuracy_cone_angle: Cell<f32>,
    pub gun_range: Cell<f32>,
    pub fire_multiple: Cell<bool>,
    pub unguided_cone_angle: f32,
    pub enabled: Cell<bool>,
    pub slots: RefCell<Vec<FireSlot>>,
    block_hits: Vec<Rc<PhysicsSystemRayHit>>,
}

impl WeaponControl {
    pub const MAX_SLOTS: i32 = 16;
    pub const MAX_WEAPONS: i32 = 64;
    pub const TURRET_PERIOD: f32 = 1.0;
    pub const MINE_CHECK_INTERVAL: f32 = 1.0;
    pub const POINTING_TOLERANCE: f32 = 0.05235988;
    pub fn new(pilot: Weak<PilotState>) -> Rc<Self> {
        let time_since_mine_check = BehaviorManager::random_phase(Self::MINE_CHECK_INTERVAL);
        let control = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            pilot,
            target: Watcher::new(None),
            target_type: Cell::new(ObjectType::None),
            aim_offset: Cell::new(Vector::default()),
            aim_time: Cell::new(0.0),
            target_cruise_time: Cell::new(0.0),
            turret_timer: Cell::new(RandomTimer::new()),
            guns: Arrays::new_make(Self::MAX_WEAPONS, &mut WeaponInfo::new),
            gun_count: Cell::new(0),
            mines: Arrays::new_make(Self::MAX_WEAPONS, &mut WeaponInfo::new),
            mine_count: Cell::new(0),
            gun_fire_interval_time: Cell::new(0.5),
            gun_fire_interval_variance_percent: Cell::new(0.2),
            auto_turret_interval_time: Cell::new(0.5),
            gun_fire_burst_interval_time: Cell::new(4.0),
            gun_fire_burst_interval_variance_percent: Cell::new(0.3),
            gun_fire_no_burst_interval_time: Cell::new(2.0),
            auto_turret_burst_interval_time: Cell::new(4.0),
            auto_turret_no_burst_interval_time: Cell::new(2.0),
            auto_turret_burst_interval_variance_percent: Cell::new(0.3),
            missile_launch_interval_time: Cell::new(3.0),
            missile_launch_interval_variance_percent: Cell::new(0.5),
            missile_launch_cone_angle: Cell::new(MathConstants::PI),
            missile_launch_range: Cell::new(800.0),
            mine_launch_cone_angle: Cell::new(MathConstants::PI / 8.0),
            time_since_mine_check: Cell::new(time_since_mine_check),
            enemy_behind: Cell::new(false),
            gun_fire_accuracy_cone_angle: Cell::new(0.05),
            gun_range: Cell::new(1100.0),
            fire_multiple: Cell::new(false),
            unguided_cone_angle: MathConstants::PI / 32.0,
            enabled: Cell::new(true),
            slots: RefCell::new(Arrays::new_make(Self::MAX_SLOTS, &mut FireSlot::new)),
            block_hits: Arrays::new_make(8, &mut PhysicsSystemRayHit::new),
        });
        control.target.set_t(None);
        control
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pilot(&self) -> Rc<PilotState> {
        self.pilot.upgrade().expect("The pilot is gone.")
    }
    pub fn destruct(&self) {
        self.target.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn initialize(&self) {
        self.gun_count.set(0);
        self.find_weapons();
        for gun_index in 0..self.gun_count.get().max(0) as usize {
            self.randomize_fire_intervals(&self.guns[gun_index]);
        }
        let mut timer = self.turret_timer.get();
        timer.start(Self::TURRET_PERIOD);
        self.turret_timer.set(timer);
    }
    pub fn randomize_fire_intervals(&self, weapon: &Rc<WeaponInfo>) {
        match weapon.kind.get() {
            WeaponKind::Gun => {
                if weapon.auto_turret.get() {
                    let variance = self.auto_turret_burst_interval_variance_percent.get();
                    weapon.interval.set(
                        self.auto_turret_burst_interval_time.get()
                            + GameRandom::next_single_minimum_limit(-variance, variance)
                                * self.auto_turret_burst_interval_time.get(),
                    );
                    weapon.burst.set(
                        self.auto_turret_no_burst_interval_time.get()
                            + GameRandom::next_single_minimum_limit(-variance, variance)
                                * self.auto_turret_no_burst_interval_time.get(),
                    );
                    weapon.cycle.set(
                        (GameRandom::next_single() * 0.5 + 0.75)
                            * self.auto_turret_interval_time.get(),
                    );
                } else {
                    let variance = self.gun_fire_burst_interval_variance_percent.get();
                    weapon.interval.set(
                        self.gun_fire_burst_interval_time.get()
                            + GameRandom::next_single_minimum_limit(-variance, variance)
                                * self.gun_fire_burst_interval_time.get(),
                    );
                    weapon.burst.set(
                        self.gun_fire_no_burst_interval_time.get()
                            + GameRandom::next_single_minimum_limit(-variance, variance)
                                * self.gun_fire_no_burst_interval_time.get(),
                    );
                    let interval_variance = self.gun_fire_interval_variance_percent.get();
                    weapon.cycle.set(
                        self.gun_fire_interval_time.get()
                            + GameRandom::next_single_minimum_limit(
                                -interval_variance,
                                interval_variance,
                            ) * self.gun_fire_interval_time.get(),
                    );
                }
            }
            WeaponKind::MissileLauncher => {
                let variance = self.missile_launch_interval_variance_percent.get();
                weapon.cycle.set(
                    self.missile_launch_interval_time.get()
                        + GameRandom::next_single_minimum_limit(-variance, variance)
                            * self.missile_launch_interval_time.get(),
                );
            }
            WeaponKind::CruiseDisruptor => {
                weapon.cycle.set(
                    self.pilot()
                        .personality
                        .missile
                        .anti_cruise_missile_interval_time
                        .get(),
                );
            }
            WeaponKind::TorpedoLauncher | WeaponKind::MineDropper => {
                weapon.interval.set(0.0);
                weapon.burst.set(0.0);
                weapon.cycle.set(
                    (GameRandom::next_single() * 0.4 + 0.8)
                        * self.missile_launch_interval_time.get(),
                );
            }
            WeaponKind::Unknown => {}
        }
        weapon.timer.set(GameRandom::next_single_minimum_limit(
            -weapon.cycle.get(),
            0.0,
        ));
    }
    pub fn initialize_weapons(
        &self,
        ids: Option<&[u16]>,
        capacity: i32,
        weapons: Option<&[Rc<WeaponInfo>]>,
        mine_droppers: bool,
    ) -> u32 {
        let (Some(ids), Some(weapons)) = (ids, weapons) else {
            return 0;
        };

        let mut count = 0u32;
        while (count as i32) < capacity && ids[count as usize] != SubObjectIds::NONE {
            let weapon = &weapons[count as usize];
            weapon.id.set(ids[count as usize]);
            weapon.auto_turret.set(false);
            weapon.kind.set(WeaponKind::Unknown);
            count += 1;
        }

        let ship = self.pilot().required_ship();
        for weapon_index in 0..count {
            let weapon = &weapons[weapon_index as usize];
            let mut value = EquipmentValue::default();
            if mine_droppers {
                weapon.kind.set(WeaponKind::MineDropper);
            } else if ship.get_equipment_value(
                &mut value,
                weapon.id.get(),
                EquipmentValueType::MunitionKind,
                0.0,
            ) == ObjectResult::Ok
            {
                match value.as_munition_kind {
                    MunitionKind::Other => weapon.kind.set(WeaponKind::Gun),
                    MunitionKind::Seeking => weapon.kind.set(WeaponKind::MissileLauncher),
                    MunitionKind::Torpedo => weapon.kind.set(WeaponKind::TorpedoLauncher),
                    MunitionKind::CruiseDisruptor => weapon.kind.set(WeaponKind::CruiseDisruptor),
                }
            }
            if ship.get_equipment_value(
                &mut value,
                weapon.id.get(),
                EquipmentValueType::AutoTurret,
                0.0,
            ) == ObjectResult::Ok
                && value.as_bool
            {
                weapon.auto_turret.set(true);
            }
            if ship.get_equipment_value(
                &mut value,
                weapon.id.get(),
                EquipmentValueType::Seeking,
                0.0,
            ) == ObjectResult::Ok
            {
                weapon.seeker.set(value.as_bool);
            }
            let mut status = EquipStatus::default();
            if ship.get_equipment_status(&mut status, weapon.id.get()) == ObjectResult::Ok
                && !ship.is_player()
                && !status.active
            {
                ship.toggle_item(ids[weapon_index as usize], true, ClientId::local());
            }
        }
        count
    }
    pub fn find_weapons(&self) {
        let pilot = self.pilot();
        if pilot.ship.get().is_none() {
            return;
        }

        let mut gun_ids = vec![0u16; Self::MAX_WEAPONS as usize];
        self.gun_count.set(0);
        if pilot.required_ship().find_equipment(
            &mut gun_ids,
            Self::MAX_WEAPONS as u32,
            EquipType::Gun,
        ) == ObjectResult::Ok
        {
            self.gun_count.set(self.initialize_weapons(
                Some(&gun_ids),
                Self::MAX_WEAPONS,
                Some(&self.guns),
                false,
            ) as i32);
        }

        let mut mine_ids = vec![0u16; Self::MAX_WEAPONS as usize];
        self.mine_count.set(0);
        if pilot.required_ship().find_equipment(
            &mut mine_ids,
            Self::MAX_WEAPONS as u32,
            EquipType::MineDropper,
        ) == ObjectResult::Ok
        {
            self.mine_count.set(self.initialize_weapons(
                Some(&mine_ids),
                Self::MAX_WEAPONS,
                Some(&self.mines),
                true,
            ) as i32);
        }
    }
    pub fn enable_shield(&self, enable: bool) {
        let pilot = self.pilot();
        if pilot.ship.get().is_none() {
            return;
        }
        let mut shield = [SubObjectIds::NONE];
        if pilot
            .required_ship()
            .find_equipment(&mut shield, 1, EquipType::Shield)
            == ObjectResult::Ok
        {
            pilot
                .required_ship()
                .toggle_item(shield[0], enable, ClientId::local());
        }
    }
    pub fn set_target(&self, new_target: Option<&Rc<dyn SpaceObject>>) -> bool {
        let Some(new_target) = new_target else {
            return false;
        };
        let same = match self.target.get() {
            Some(current) => std::ptr::addr_eq(Rc::as_ptr(&current), Rc::as_ptr(new_target)),
            None => false,
        };
        if !same {
            let pilot = self.pilot();
            self.target.set_t(Some(new_target));
            self.target_type.set(ObjectType::None);
            let mut target_type = ObjectType::None;
            new_target.query_object_type(&mut target_type);
            self.target_type.set(target_type);
            pilot.required_ship().set_target(
                self.target.get().as_ref(),
                SubObjectIds::NONE,
                ClientId::local(),
            );
            if !pilot.required_ship().is_player() {
                for gun in &self.guns[..self.gun_count.get().max(0) as usize] {
                    pilot.required_ship().set_gun_target(
                        gun.id.get(),
                        Some(new_target),
                        SubObjectIds::NONE,
                        ClientId::local(),
                    );
                }
            }
        }
        true
    }
    pub fn clear_gun_targets(&self) {
        let pilot = self.pilot();
        for gun in &self.guns[..self.gun_count.get().max(0) as usize] {
            pilot.required_ship().set_gun_target(
                gun.id.get(),
                None,
                SubObjectIds::NONE,
                ClientId::local(),
            );
        }
    }
    pub fn update_turrets(&self, delta_time: f32) {
        let mut timer = self.turret_timer.get();
        let due = timer.update(delta_time);
        self.turret_timer.set(timer);
        if !due {
            return;
        }

        let pilot = self.pilot();
        let mut subtarget = SubObjectIds::NONE;
        let range = self.gun_range.get() * 1.2;
        let range_squared = range * range;
        let mut player_target: Option<Rc<dyn SpaceObject>> = None;
        if pilot.own_ship.is_player() {
            player_target = pilot.own_ship.get_target();
            if player_target.is_some() {
                subtarget = pilot.own_ship.get_subtarget();
            }
        }

        let own_type = pilot.own_ship.get_object_type();
        let not_docking_or_tradelane_ring =
            own_type != ObjectType::DockingRing && own_type != ObjectType::TradelaneRing;
        let mut hostile = false;
        for entry in &self.guns[..self.gun_count.get().max(0) as usize] {
            let gun = entry.clone();
            if !gun.auto_turret.get() {
                continue;
            }

            let mut closest_distance_squared = f32::MAX;
            let mut closest_hostile: Option<Rc<dyn SpaceObject>> = None;
            for other in pilot.surroundings.get_ships() {
                if !pilot.targets.in_attack_order(&other) {
                    continue;
                }
                let Some(launcher) = Self::find_launcher(&pilot.required_ship(), gun.id.get())
                else {
                    continue;
                };

                let barrel = launcher.get_barrel_world_position(0);
                let other_ship = other.get_ship();
                let distance_squared = (other_ship.get_position() - barrel).magnitude_squared();
                let ship = Ship::cast_game_object_2(other_ship.get_common_object().as_ref());
                if let Some(ship) = ship
                    && let Some(manager) = ship.get_behavior_interface()
                    && manager.creation_type.get() == NpcCreationType::Mission
                    && !not_docking_or_tradelane_ring
                {
                    continue;
                }

                if other.get_my_attitude() <= Reputation::HOSTILE_REPUTATION {
                    hostile = true;
                    if distance_squared > range_squared {
                        continue;
                    }
                    let mut pointing = false;
                    pilot.required_ship().can_point_at(
                        &mut pointing,
                        gun.id.get(),
                        other_ship.get_position(),
                        0.3,
                    );
                    if pointing && distance_squared < closest_distance_squared {
                        closest_distance_squared = distance_squared;
                        closest_hostile = Some(other_ship.clone());
                    }
                }
            }
            let same = match (closest_hostile.as_ref(), player_target.as_ref()) {
                (Some(first), Some(second)) => {
                    std::ptr::addr_eq(Rc::as_ptr(first), Rc::as_ptr(second))
                }
                (None, None) => true,
                _ => false,
            };
            pilot.required_ship().set_gun_target(
                gun.id.get(),
                closest_hostile.as_ref(),
                if same { subtarget } else { SubObjectIds::NONE },
                ClientId::local(),
            );
        }
        if !pilot.own_ship.get_object_type().is_ship() {
            pilot.targets.set_mode(if hostile {
                CombatState::Attacking
            } else {
                CombatState::NoTarget
            });
        }
    }
    pub fn fire_turrets(&self) {
        let pilot = self.pilot();
        if !self.enabled.get() || pilot.targets.mode.get() != CombatState::Attacking {
            return;
        }

        let cone = if pilot.own_ship.is_player() {
            0.0
        } else {
            self.gun_fire_accuracy_cone_angle.get()
        };
        let fire = pilot.surroundings.fire_guns.get().active;
        for gun_index in 0..self.gun_count.get().max(0) as usize {
            let gun = self.guns[gun_index].clone();
            if !(((gun.timer.get() >= 0.0 && gun.ready.get()) || fire) && gun.auto_turret.get()) {
                continue;
            }
            let mut value = EquipmentValue::default();
            if pilot.required_ship().get_equipment_value(
                &mut value,
                gun.id.get(),
                EquipmentValueType::TargetId,
                0.0,
            ) != ObjectResult::Ok
                || !value.as_object_id.is_valid()
            {
                continue;
            }
            let gun_target = pilot
                .manager()
                .required_database()
                .find_object(value.as_object_id);
            if let Some(gun_target) = gun_target
                && self.can_fire(gun.id.get(), Some(&gun_target), self.gun_range.get())
                    == GunFireCheck::CanFire
            {
                let mut pointing = false;
                pilot.required_ship().is_pointing_at(
                    &mut pointing,
                    gun.id.get(),
                    Self::POINTING_TOLERANCE,
                );
                if pointing {
                    let aim = self.get_aim(&gun_target, true, cone, gun.id.get());
                    pilot.required_ship().fire_weapons(
                        &[gun.id.get()],
                        1,
                        Some(aim),
                        ClientId::local(),
                    );
                    if gun.kind.get() != WeaponKind::Gun {
                        gun.timer.set(-gun.cycle.get());
                    }
                }
            }
        }
    }
    pub fn update(&self, delta_time: f32) {
        self.aim_time.set(self.aim_time.get() - delta_time);
        self.time_since_mine_check
            .set(self.time_since_mine_check.get() + delta_time);
        for slot in self.slots.borrow_mut().iter_mut() {
            slot.update(delta_time);
        }

        if let Some(target) = self.target.get() {
            let mut cruise = false;
            target.is_cruise_active(&mut cruise);
            self.target_cruise_time.set(if cruise {
                self.target_cruise_time.get() + delta_time
            } else {
                0.0
            });
        } else {
            self.target_cruise_time.set(0.0);
        }

        for gun in &self.guns[..self.gun_count.get().max(0) as usize] {
            gun.update(delta_time);
        }
        for mine in &self.mines[..self.mine_count.get().max(0) as usize] {
            mine.update(delta_time);
        }
    }
    pub fn is_blocked(&self, blocked_target: &Rc<dyn SpaceObject>, gun: u16) -> bool {
        let target_id = blocked_target.get_id();
        let target_object = blocked_target.get_common_object();

        let mut free_slot_index: i32 = -1;
        for slot_index in 0..Self::MAX_SLOTS as usize {
            let slot = self.slots.borrow()[slot_index];
            if !slot.in_use {
                if free_slot_index == -1 {
                    free_slot_index = slot_index as i32;
                }
                continue;
            }
            if slot.target != target_id || slot.gun != gun {
                continue;
            }

            if slot.check_due {
                {
                    let mut slots = self.slots.borrow_mut();
                    slots[slot_index].check_due = false;
                    slots[slot_index].blocked = false;
                    slots[slot_index].time_since_check = 0.0;
                }

                let pilot = self.pilot();
                let launcher = Self::find_launcher(&pilot.required_ship(), gun);
                if let Some(launcher) = launcher
                    && !launcher.is_destroyed()
                    && !launcher.is_disabled()
                {
                    let position = launcher.get_barrel_world_position(0);
                    let direction = launcher.get_barrel_world_direction(0);
                    let system = pilot
                        .manager()
                        .required_database()
                        .required_system()
                        .get_id();
                    let target_position = blocked_target.get_position();
                    let hits = &self.block_hits;
                    let count = PhysicsSystem::find_ray_collisions(
                        system,
                        position + direction * 20.0,
                        position + direction * 2000.0,
                        hits,
                    );
                    for entry in &hits[..count.max(0) as usize] {
                        let hit = entry.object.borrow().clone();
                        let Some(hit) = hit else {
                            continue;
                        };
                        let is_target = match target_object.as_ref() {
                            Some(target_object) => {
                                std::ptr::addr_eq(Rc::as_ptr(&hit), Rc::as_ptr(target_object))
                            }
                            None => false,
                        };
                        if (hit.is::<Solar>() || hit.is::<Ship>()) && !is_target {
                            if (entry.position.get() - position).magnitude_squared()
                                < (target_position - position).magnitude_squared()
                            {
                                self.slots.borrow_mut()[slot_index].blocked = true;
                            }
                            break;
                        }
                    }
                }
            }
            return self.slots.borrow()[slot_index].blocked;
        }

        if free_slot_index != -1 {
            self.slots.borrow_mut()[free_slot_index as usize].set(target_id, gun);
        }
        false
    }
    pub fn can_fire(
        &self,
        id: u16,
        fire_target: Option<&Rc<dyn SpaceObject>>,
        range: f32,
    ) -> GunFireCheck {
        let pilot = self.pilot();
        let Some(fire_target) = fire_target else {
            return GunFireCheck::NoTarget;
        };
        if pilot.ship.get().is_none() {
            return GunFireCheck::NoTarget;
        }

        let mut result = GunFireCheck::NoTarget;
        let mut status = EquipStatus::default();
        if pilot.required_ship().get_equipment_status(&mut status, id) == ObjectResult::Ok
            && status.active
            && !status.destroyed
            && !status.disabled
            && (status.refire_ready || status.powered)
        {
            let position = TurnHelper::get_center(Some(fire_target));
            let Some(launcher) = Self::find_launcher(&pilot.required_ship(), id) else {
                return GunFireCheck::Inactive;
            };
            result = if FastMath::length(position - launcher.get_barrel_world_position(0)) < range {
                GunFireCheck::CanFire
            } else {
                GunFireCheck::OutOfRange
            };
        } else {
            if !status.active {
                result = GunFireCheck::Inactive;
            }
            if status.no_ammo {
                result = GunFireCheck::NoAmmo;
            }
            if status.powered {
                result = GunFireCheck::Powered;
            }
        }
        if result == GunFireCheck::CanFire && self.is_blocked(fire_target, id) {
            result = GunFireCheck::Blocked;
        }
        result
    }
    pub fn get_aim(
        &self,
        aim_target: &Rc<dyn SpaceObject>,
        lead: bool,
        cone: f32,
        id: u16,
    ) -> Vector {
        let pilot = self.pilot();
        let mut aim_transform = aim_target.get_transform();
        if lead {
            if id != SubObjectIds::NONE {
                pilot
                    .required_ship()
                    .get_target_lead_fire_position(id, &mut aim_transform.translation);
            } else {
                let ship =
                    Ship::cast_game_object_2(pilot.required_ship().get_common_object().as_ref());
                let found = match ship {
                    Some(ship) => {
                        ship.get_target_lead_fire_position(&mut aim_transform.translation)
                    }
                    None => false,
                };
                if !found {
                    aim_transform.translation = aim_target.get_position();
                }
            }
        }

        let to_aim = aim_transform.translation - pilot.own_ship.get_center();
        let accuracy_random = GameRandom::next_single();

        let angle = if aim_target.is_player() {
            if aim_target.get_velocity().magnitude_squared() < 10.0 {
                return aim_transform.translation;
            }
            accuracy_random.powf(pilot.personality.gun.gun_fire_accuracy_power.get()) * cone
        } else {
            accuracy_random.powf(pilot.personality.gun.gun_fire_accuracy_power_npc.get()) * cone
        };

        let random = RandomPoints::vector_of_length(1.0);
        if angle > 0.01 {
            let mut axis = TurnHelper::normalized(Vector::cross(random, to_aim));
            axis *= to_aim.magnitude() * angle.tan();
            return aim_transform.translation + axis;
        }
        aim_transform.translation
    }
    pub fn fire_guns(&self) {
        let pilot = self.pilot();
        if !pilot.targets.weapons.get().guns {
            return;
        }
        if pilot.ship.get().is_none() {
            return;
        }
        let Some(target) = self.target.get() else {
            return;
        };

        let mut forced = false;
        let mut cone = self.gun_fire_accuracy_cone_angle.get();
        let target_type = self.target_type.get();
        if target_type == ObjectType::Loot || target_type == ObjectType::Asteroid {
            forced = true;
            cone = 0.0;
        }
        let fire = pilot.surroundings.fire_guns.get().active;

        if self.aim_time.get() <= 0.0 {
            let target_transform = target.get_transform();
            let aim = self.get_aim(&target, false, cone, SubObjectIds::NONE);
            self.aim_offset
                .set(target_transform.inverse_rotate_translate(aim));
            self.aim_time
                .set(pilot.personality.gun.gun_target_point_switch_time.get());
        }

        let mut ids = vec![0u16; Self::MAX_WEAPONS as usize];
        let mut count = 0usize;
        for gun_index in 0..self.gun_count.get().max(0) as usize {
            let gun = self.guns[gun_index].clone();
            if ((gun.timer.get() >= 0.0 && gun.ready.get()) || forced || fire)
                && gun.kind.get() == WeaponKind::Gun
                && !gun.auto_turret.get()
            {
                let result = self.can_fire(gun.id.get(), Some(&target), self.gun_range.get());
                if result == GunFireCheck::CanFire || fire {
                    pilot.required_ship().set_gun_target(
                        gun.id.get(),
                        Some(&target),
                        SubObjectIds::NONE,
                        ClientId::local(),
                    );
                    let mut pointing = false;
                    pilot.required_ship().is_pointing_at(
                        &mut pointing,
                        gun.id.get(),
                        Self::POINTING_TOLERANCE,
                    );
                    if pointing || fire {
                        ids[count] = gun.id.get();
                        count += 1;
                    }
                    if !self.fire_multiple.get() {
                        break;
                    }
                }
            }
        }

        if count > 0 {
            let mut lead_transform = target.get_transform();
            let mut lead = Vector::default();
            let ship = Ship::cast_game_object_2(pilot.required_ship().get_common_object().as_ref());
            let found = match ship {
                Some(ship) => ship.get_target_lead_fire_position(&mut lead),
                None => false,
            };
            if !found {
                lead = target.get_position();
            }
            lead_transform.translation = lead;
            let point = lead_transform.rotate_translate(self.aim_offset.get());
            pilot
                .required_ship()
                .fire_weapons(&ids, count as u32, Some(point), ClientId::local());
        }
    }
    pub fn fire_missiles(&self) {
        let pilot = self.pilot();
        let Some(target) = self.target.get() else {
            return;
        };
        if pilot.ship.get().is_none() {
            return;
        }
        let target_type = self.target_type.get();
        if target_type == ObjectType::Loot || target_type == ObjectType::Asteroid {
            return;
        }

        let allowed = pilot.targets.weapons.get();
        let fire = pilot.surroundings.fire_missiles.get().active;
        for gun_index in 0..self.gun_count.get().max(0) as usize {
            let weapon = self.guns[gun_index].clone();
            if !(weapon.timer.get() >= 0.0 && weapon.ready.get()) {
                continue;
            }

            let mut unguided = false;
            match weapon.kind.get() {
                WeaponKind::MissileLauncher => {
                    if weapon.seeker.get() {
                        if !allowed.guided {
                            continue;
                        }
                    } else {
                        unguided = true;
                        if !allowed.unguided {
                            continue;
                        }
                    }
                }
                WeaponKind::TorpedoLauncher => {
                    unguided = true;
                    if !allowed.torpedo {
                        continue;
                    }
                }
                WeaponKind::CruiseDisruptor => {
                    if self
                        .target_cruise_time
                        .get()
                        .partial_cmp(
                            &pilot
                                .personality
                                .missile
                                .anti_cruise_missile_pre_fire_delay
                                .get(),
                        )
                        .is_none_or(Ordering::is_le)
                    {
                        continue;
                    }
                    let distance =
                        FastMath::length(target.get_position() - pilot.own_ship.get_center());
                    if !(distance
                        > pilot
                            .personality
                            .missile
                            .anti_cruise_missile_min_distance
                            .get()
                        && distance
                            < pilot
                                .personality
                                .missile
                                .anti_cruise_missile_max_distance
                                .get())
                    {
                        continue;
                    }
                }
                _ => continue,
            }

            let result = self.can_fire(
                weapon.id.get(),
                Some(&target),
                self.missile_launch_range.get(),
            );
            if result != GunFireCheck::CanFire {
                continue;
            }
            pilot.required_ship().set_gun_target(
                weapon.id.get(),
                Some(&target),
                SubObjectIds::NONE,
                ClientId::local(),
            );
            let mut pointing = false;
            pilot.required_ship().is_pointing_at(
                &mut pointing,
                weapon.id.get(),
                if unguided {
                    self.unguided_cone_angle
                } else {
                    self.missile_launch_cone_angle.get()
                },
            );
            if pointing || fire {
                pilot
                    .required_ship()
                    .fire_weapons(&[weapon.id.get()], 1, None, ClientId::local());
                if weapon.kind.get() != WeaponKind::Gun {
                    weapon.timer.set(-weapon.cycle.get());
                }
            }
        }
    }
    pub fn drop_mines_behind(&self) {
        let pilot = self.pilot();
        if self.mine_count.get() == 0 || self.target.get().is_none() || pilot.ship.get().is_none() {
            return;
        }
        let target_type = self.target_type.get();
        if target_type == ObjectType::Loot || target_type == ObjectType::Asteroid {
            return;
        }
        if self.time_since_mine_check.get() >= Self::MINE_CHECK_INTERVAL {
            self.time_since_mine_check
                .set(self.time_since_mine_check.get() % Self::MINE_CHECK_INTERVAL);
            self.enemy_behind.set(pilot.surroundings.is_enemy_behind(
                self.mine_launch_cone_angle.get(),
                pilot.personality.mine.mine_launch_range.get(),
            ));
        }

        let drop = pilot.surroundings.drop_mines.get().active;
        if pilot.own_ship.get_velocity().magnitude() > 20.0 && (drop || self.enemy_behind.get()) {
            let mut status = EquipStatus::default();
            for entry in &self.mines[..self.mine_count.get().max(0) as usize] {
                let mine = entry.clone();
                if drop || (mine.timer.get() >= 0.0 && mine.ready.get()) {
                    pilot
                        .required_ship()
                        .get_equipment_status(&mut status, mine.id.get());
                    if status.refire_ready && status.powered {
                        pilot.required_ship().fire_weapons(
                            &[mine.id.get()],
                            1,
                            None,
                            ClientId::local(),
                        );
                        if mine.kind.get() != WeaponKind::Gun {
                            mine.timer.set(-mine.cycle.get());
                        }
                    }
                }
            }
        }
    }
    pub fn drop_mines(&self) {
        let pilot = self.pilot();
        for mine in &self.mines[..self.mine_count.get().max(0) as usize] {
            pilot
                .required_ship()
                .fire_weapons(&[mine.id.get()], 1, None, ClientId::local());
        }
    }
    pub fn get_gun_range(&self, longest: &mut f32) -> bool {
        let pilot = self.pilot();
        let mut maximum_range = 0.0f32;
        let mut count = 0;
        for gun in &self.guns[..self.gun_count.get().max(0) as usize] {
            if gun.kind.get() != WeaponKind::Gun {
                continue;
            }
            let mut range = EquipmentValue::default();
            if pilot.required_ship().get_equipment_value(
                &mut range,
                gun.id.get(),
                EquipmentValueType::Range,
                0.0,
            ) == ObjectResult::Ok
            {
                count += 1;
                maximum_range = if maximum_range < range.as_float {
                    range.as_float
                } else {
                    maximum_range
                };
            }
        }
        if count > 0 {
            *longest = maximum_range;
            return true;
        }
        false
    }
    pub fn update_weapons(&self, new_target: Option<&Rc<dyn SpaceObject>>) {
        if !self.enabled.get() || !self.set_target(new_target) {
            return;
        }
        self.fire_guns();
        self.fire_missiles();
        self.drop_mines_behind();
    }
    pub fn set_personality(&self) {
        let personality = PilotState::get_personality_source(&self.pilot())
            .personality
            .clone();
        let gun = &personality.gun;
        self.gun_fire_interval_time
            .set(gun.gun_fire_interval_time.get());
        self.gun_fire_interval_variance_percent
            .set(gun.gun_fire_interval_variance_percent.get());
        self.auto_turret_interval_time
            .set(gun.auto_turret_interval_time.get());
        self.gun_fire_burst_interval_time
            .set(gun.gun_fire_burst_interval_time.get());
        self.gun_fire_burst_interval_variance_percent
            .set(gun.gun_fire_burst_interval_variance_percent.get());
        self.auto_turret_burst_interval_time
            .set(gun.auto_turret_burst_interval_time.get());
        self.auto_turret_burst_interval_variance_percent
            .set(gun.auto_turret_burst_interval_variance_percent.get());
        self.gun_fire_no_burst_interval_time
            .set(gun.gun_fire_no_burst_interval_time.get());
        self.auto_turret_no_burst_interval_time
            .set(gun.auto_turret_no_burst_interval_time.get());
        self.gun_fire_accuracy_cone_angle
            .set(gun.gun_fire_accuracy_cone_angle.get());
        let variance = gun.gun_range_threshold_variance_percent.get();
        let range = (GameRandom::next_single_minimum_limit(-variance, variance) + 1.0)
            * gun.gun_range_threshold.get();
        let mut longest = 0.0f32;
        if self.get_gun_range(&mut longest) {
            self.gun_range.set(longest * range);
        }
        self.missile_launch_range
            .set(personality.missile.missile_launch_range.get());
        self.fire_multiple
            .set(gun.fire_style.get() == FireStyle::Multiple);
        self.missile_launch_interval_time
            .set(personality.missile.missile_launch_interval_time.get());
        self.missile_launch_interval_variance_percent.set(
            personality
                .missile
                .missile_launch_interval_variance_percent
                .get(),
        );
        self.missile_launch_cone_angle
            .set(personality.missile.missile_launch_cone_angle.get());
        self.mine_launch_cone_angle
            .set(personality.mine.mine_launch_cone_angle.get());
        for gun_index in 0..self.gun_count.get().max(0) as usize {
            self.randomize_fire_intervals(&self.guns[gun_index]);
        }
        for mine_index in 0..self.mine_count.get().max(0) as usize {
            self.randomize_fire_intervals(&self.mines[mine_index]);
        }
    }
    pub fn has_weapons(&self) -> bool {
        let pilot = self.pilot();
        for gun in &self.guns[..self.gun_count.get().max(0) as usize] {
            let mut kind = EquipmentValue::default();
            if pilot.required_ship().get_equipment_value(
                &mut kind,
                gun.id.get(),
                EquipmentValueType::MunitionKind,
                0.0,
            ) == ObjectResult::Ok
                && kind.as_munition_kind != MunitionKind::CruiseDisruptor
            {
                let mut status = EquipStatus::default();
                pilot
                    .required_ship()
                    .get_equipment_status(&mut status, gun.id.get());
                if !status.destroyed && !status.disabled {
                    return true;
                }
            }
        }
        false
    }
    pub fn find_launcher(ship: &Rc<dyn SpaceObject>, id: u16) -> Option<Rc<dyn LauncherEquip>> {
        let equipped = EquippedObjectBase::cast_game_object(ship.get_common_object().as_ref())
            .expect("The space object has no EquippedObject.");
        LauncherEquipBase::cast_equip_2(
            equipped
                .equipped_object_base()
                .equip_manager
                .find_by_id(id)
                .as_ref(),
        )
    }
}
