use crate::common::BaseId;
use crate::common::BaseWatcher;
use crate::common::DamageCause;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::Reputation;
use crate::common::ScanList;
use crate::common::SpaceObject;
use crate::common::SpaceObjectDatabaseIterator;
use crate::common::SpaceObjectWatcher;
use crate::common::WatchableState;
use crate::common::Watcher;
use crate::common::ai::BoxExtents;
use crate::common::ai::DamageEvent;
use crate::common::ai::DamageTrigger;
use crate::common::ai::IntersectionTests;
use crate::common::ai::MissileEvent;
use crate::common::ai::PilotState;
use crate::common::ai::ShipInfo;
use crate::common::ai::TurnHelper;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::Vector;
use liberty_platform::ListSort;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SURROUNDINGS_SCAN_TYPES: Cell<ObjectTypeSet> = Cell::new(initial_scan_types());
    static SURROUNDINGS_OBSTACLE_TYPES: Cell<ObjectTypeSet> = Cell::new(initial_obstacle_types());
}

type FoundShip = (f32, Rc<ShipInfo>, Rc<dyn SpaceObject>);

pub struct Surroundings {
    pub this: Weak<Self>,
    pub pilot: Weak<PilotState>,
    pub scanner: Cell<u16>,
    pub ships: RefCell<Vec<Rc<ShipInfo>>>,
    ship_watchers: RefCell<Vec<SpaceObjectWatcher>>,
    obstacles: RefCell<Vec<SpaceObjectWatcher>>,
    found: RefCell<Vec<FoundShip>>,
    spare_ships: RefCell<Vec<Rc<ShipInfo>>>,
    spare_watchers: RefCell<Vec<SpaceObjectWatcher>>,
    candidate: RefCell<Option<Rc<ShipInfo>>>,
    pub ships_valid: Cell<bool>,
    obstacles_valid: Cell<bool>,
    gone_count: Cell<i32>,
    pub scan_list_held: Cell<bool>,
    pub max_hit_points: Cell<f32>,
    pub recent_damage: Cell<f32>,
    pub evade_break: Cell<DamageTrigger>,
    pub evade_dodge_more: Cell<DamageTrigger>,
    pub brake_reverse: Cell<DamageTrigger>,
    pub engine_kill_face: Cell<DamageTrigger>,
    pub afterburner: Cell<DamageTrigger>,
    pub roll: Cell<DamageTrigger>,
    pub fire_guns: Cell<DamageTrigger>,
    pub drop_mines: Cell<DamageTrigger>,
    pub fire_missiles: Cell<DamageTrigger>,
    pub break_formation: Cell<DamageTrigger>,
    pub break_apart_formation: Cell<DamageTrigger>,
    pub damage_fade: f32,
    pub missiles: RefCell<Vec<SpaceObjectWatcher>>,
    pub closest_missile: SpaceObjectWatcher,
    pub time_until_missile_hit: Cell<f32>,
}

impl Surroundings {
    pub const TRAILING_ATTITUDE: f32 = -0.2;
    pub fn scan_types() -> ObjectTypeSet {
        SURROUNDINGS_SCAN_TYPES.with(Cell::get)
    }
    pub fn set_scan_types(value: ObjectTypeSet) {
        SURROUNDINGS_SCAN_TYPES.with(|cell| cell.set(value));
    }
    pub fn obstacle_types() -> ObjectTypeSet {
        SURROUNDINGS_OBSTACLE_TYPES.with(Cell::get)
    }
    pub fn set_obstacle_types(value: ObjectTypeSet) {
        SURROUNDINGS_OBSTACLE_TYPES.with(|cell| cell.set(value));
    }
    pub fn new(pilot: Weak<PilotState>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            pilot,
            scanner: Cell::new(0),
            ships: RefCell::new(Vec::new()),
            ship_watchers: RefCell::new(Vec::new()),
            obstacles: RefCell::new(Vec::new()),
            found: RefCell::new(Vec::new()),
            spare_ships: RefCell::new(Vec::new()),
            spare_watchers: RefCell::new(Vec::new()),
            candidate: RefCell::new(None),
            ships_valid: Cell::new(false),
            obstacles_valid: Cell::new(false),
            gone_count: Cell::new(0),
            scan_list_held: Cell::new(false),
            max_hit_points: Cell::new(0.0),
            recent_damage: Cell::new(0.0),
            evade_break: Cell::new(DamageTrigger::new()),
            evade_dodge_more: Cell::new(DamageTrigger::new()),
            brake_reverse: Cell::new(DamageTrigger::new()),
            engine_kill_face: Cell::new(DamageTrigger::new()),
            afterburner: Cell::new(DamageTrigger::new()),
            roll: Cell::new(DamageTrigger::new()),
            fire_guns: Cell::new(DamageTrigger::new()),
            drop_mines: Cell::new(DamageTrigger::new()),
            fire_missiles: Cell::new(DamageTrigger::new()),
            break_formation: Cell::new(DamageTrigger::new()),
            break_apart_formation: Cell::new(DamageTrigger::new()),
            damage_fade: 0.5,
            missiles: RefCell::new(Vec::new()),
            closest_missile: Watcher::new(None),
            time_until_missile_hit: Cell::new(f32::MAX),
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
    pub fn destruct(&self) {
        self.closest_missile.delete();
        let missiles = self.missiles.borrow().clone();
        for watcher in &missiles {
            watcher.delete();
        }
        self.forget_ships();
        let mut obstacles = std::mem::take(&mut *self.obstacles.borrow_mut());
        self.forget(&mut obstacles);
        *self.obstacles.borrow_mut() = obstacles;
    }
    fn watch(&self, watched: &Rc<dyn SpaceObject>) -> SpaceObjectWatcher {
        let spare = self.spare_watchers.borrow_mut().pop();
        if let Some(watcher) = spare {
            watcher.set_t(Some(watched));
            return watcher;
        }
        Watcher::new(Some(watched))
    }
    fn unwatch(&self, watcher: &SpaceObjectWatcher) {
        watcher.clear();
        self.spare_watchers.borrow_mut().push(watcher.clone());
    }
    fn forget(&self, watchers: &mut Vec<SpaceObjectWatcher>) {
        for watcher in watchers.iter() {
            self.unwatch(watcher);
        }
        watchers.clear();
    }
    fn forget_ships(&self) {
        let mut ship_watchers = std::mem::take(&mut *self.ship_watchers.borrow_mut());
        self.forget(&mut ship_watchers);
        *self.ship_watchers.borrow_mut() = ship_watchers;
        let ships = std::mem::take(&mut *self.ships.borrow_mut());
        self.spare_ships.borrow_mut().extend(ships);
    }
    fn forget_destroyed(&self) {
        if self.gone_count.get() == WatchableState::gone_count() {
            return;
        }
        self.gone_count.set(WatchableState::gone_count());
        let count = self.ships.borrow().len();
        for index in (0..count).rev() {
            let watcher = self.ship_watchers.borrow()[index].clone();
            if watcher.get().is_none() {
                self.unwatch(&watcher);
                self.ship_watchers.borrow_mut().remove(index);
                let ship = self.ships.borrow_mut().remove(index);
                self.spare_ships.borrow_mut().push(ship);
            }
        }
        let count = self.obstacles.borrow().len();
        for index in (0..count).rev() {
            let watcher = self.obstacles.borrow()[index].clone();
            if watcher.get().is_none() {
                self.unwatch(&watcher);
                self.obstacles.borrow_mut().remove(index);
            }
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn initialize(&self) {
        let pilot = self.pilot();
        let mut ids = [self.scanner.get()];
        let result = pilot
            .required_ship()
            .find_equipment(&mut ids, 1, EquipType::Scanner);
        self.scanner.set(ids[0]);
        if result != ObjectResult::Ok {
            return;
        }

        let mut current_level = 0.0f32;
        let mut hull_maximum = 0.0f32;
        pilot
            .required_ship()
            .get_status_max_hit_points(&mut current_level, &mut hull_maximum);
        let mut shield_maximum = 0.0f32;
        pilot
            .required_ship()
            .get_shield_status_max_health(&mut current_level, &mut shield_maximum);
        self.ships_valid.set(false);
        self.scan_list_held.set(false);
        self.max_hit_points.set(shield_maximum + hull_maximum);
    }
    pub fn update_missiles(&self) {
        let pilot = self.pilot();
        self.closest_missile.set_t(None);
        let mut found = false;
        let mut closest_distance = f32::MAX;
        let mut velocity = Vector::default();

        let mut index = 0usize;
        while index < self.missiles.borrow().len() {
            let watcher = self.missiles.borrow()[index].clone();
            let Some(missile) = watcher.get() else {
                self.missiles.borrow_mut().remove(index);
                continue;
            };
            let from_missile = pilot.own_ship.get_center() - missile.get_position();
            if Vector::dot(from_missile, missile.get_velocity()) > 0.0 {
                let distance = from_missile.magnitude();
                if distance
                    < pilot
                        .personality
                        .missile_reaction
                        .evade_missile_distance
                        .get()
                    && distance < closest_distance
                {
                    closest_distance = distance;
                    velocity = missile.get_velocity();
                    self.closest_missile.set_t(Some(&missile));
                    found = true;
                }
            }
            index += 1;
        }

        if found {
            let own_direction = TurnHelper::normalized(pilot.own_ship.get_velocity());
            let missile_direction = TurnHelper::normalized(velocity);
            let cosine = TurnHelper::clamped_dot(own_direction, missile_direction);
            let time = closest_distance
                / (velocity.magnitude() - pilot.own_ship.get_velocity().magnitude() * cosine);
            if time < self.time_until_missile_hit.get() && time > 0.0 {
                self.time_until_missile_hit.set(time);
            }
        } else {
            self.time_until_missile_hit.set(f32::MAX);
        }
    }
    pub fn update(&self, delta_time: f32) {
        self.update_missiles();
        let recent_damage = self.recent_damage.get();
        for trigger in [
            &self.evade_break,
            &self.evade_dodge_more,
            &self.brake_reverse,
            &self.engine_kill_face,
            &self.afterburner,
            &self.roll,
            &self.fire_guns,
            &self.drop_mines,
            &self.fire_missiles,
            &self.break_formation,
            &self.break_apart_formation,
        ] {
            let mut value = trigger.get();
            value.update(delta_time, recent_damage);
            trigger.set(value);
        }
        if self.recent_damage.get() > 0.0 {
            self.recent_damage.set(
                self.recent_damage.get()
                    - self.damage_fade * self.max_hit_points.get() * delta_time,
            );
            if self.recent_damage.get() < 0.0 {
                self.recent_damage.set(0.0);
            }
        }
    }
    pub fn set_personality(&self) {
        let personality = self.pilot().personality.clone();
        let reaction = &personality.damage_reaction;
        let formation = &personality.formation;
        let max_hit_points = self.max_hit_points.get();
        let set = |trigger: &Cell<DamageTrigger>, threshold: f32, duration: f32| {
            let mut value = trigger.get();
            value.set(threshold, duration);
            trigger.set(value);
        };
        set(
            &self.evade_break,
            reaction.evade_break_damage_trigger_percent.get() * max_hit_points,
            1.0,
        );
        set(
            &self.evade_dodge_more,
            reaction.evade_dodge_more_damage_trigger_percent.get() * max_hit_points,
            1.0,
        );
        set(
            &self.brake_reverse,
            reaction.brake_reverse_damage_trigger_percent.get() * max_hit_points,
            1.0,
        );
        set(
            &self.engine_kill_face,
            reaction.engine_kill_face_damage_trigger_percent.get() * max_hit_points,
            reaction.engine_kill_face_damage_trigger_time.get(),
        );
        set(
            &self.afterburner,
            reaction.afterburner_damage_trigger_percent.get() * max_hit_points,
            reaction.afterburner_damage_trigger_time.get(),
        );
        set(
            &self.roll,
            reaction.roll_damage_trigger_percent.get() * max_hit_points,
            reaction.roll_damage_trigger_time.get(),
        );
        set(
            &self.fire_guns,
            reaction.fire_guns_damage_trigger_percent.get() * max_hit_points,
            reaction.fire_guns_damage_trigger_time.get(),
        );
        set(
            &self.drop_mines,
            reaction.drop_mines_damage_trigger_percent.get() * max_hit_points,
            reaction.drop_mines_damage_trigger_time.get(),
        );
        set(
            &self.fire_missiles,
            reaction.fire_missiles_damage_trigger_percent.get() * max_hit_points,
            reaction.fire_missiles_damage_trigger_time.get(),
        );
        set(
            &self.break_formation,
            formation.break_formation_damage_trigger_percent.get() * max_hit_points,
            formation.break_formation_damage_trigger_time.get(),
        );
        set(
            &self.break_apart_formation,
            formation.break_apart_formation_damage_trigger_percent.get() * max_hit_points,
            formation.break_apart_formation_damage_trigger_time.get(),
        );
    }
    pub fn get_dock_parent(
        &self,
        planet: Option<&Rc<dyn SpaceObject>>,
    ) -> Option<Rc<dyn SpaceObject>> {
        let planet = planet?;
        let planet_type = TurnHelper::get_object_type(Some(planet));
        if planet_type != ObjectType::Moon && planet_type != ObjectType::Planet {
            return None;
        }

        let mut base = BaseId::none();
        planet.get_base(&mut base);
        let iterator = SpaceObjectDatabaseIterator::new();
        *iterator.list.borrow_mut() = None;
        *iterator.node.borrow_mut() = None;
        iterator
            .types
            .set(ObjectTypeSet::create(&[ObjectType::DockingRing]));
        let database = self.pilot().manager().required_database();
        let mut parent = database.traverse(&iterator);
        while let Some(current) = parent {
            let mut target = BaseId::none();
            current.get_dock_target(&mut target);
            if target == base {
                return Some(current);
            }
            parent = database.traverse(&iterator);
        }
        None
    }
    pub fn find(&self, object_id: ObjectId) -> Option<Rc<dyn SpaceObject>> {
        if object_id != ObjectId::none() {
            let database = self.pilot().manager().database.borrow().clone();
            if let Some(database) = database {
                let found = database.find_object(object_id);
                if let Some(found) = found
                    && found.get_id() == object_id
                {
                    return Some(found);
                }
            }
        }
        None
    }
    pub fn get_scan_list(&self, list: &mut Option<Rc<ScanList>>, types: ObjectTypeSet) -> bool {
        let pilot = self.pilot();
        if pilot.ship.get().is_none() {
            return false;
        }
        let mut status = EquipStatus::default();
        pilot
            .required_ship()
            .get_equipment_status(&mut status, self.scanner.get());
        if status.destroyed {
            return false;
        }
        pilot
            .required_ship()
            .get_scanlist(list, types, self.scan_list_held.get())
            == ObjectResult::Ok
            && list.is_some()
    }
    pub fn get_ships(&self) -> Vec<Rc<ShipInfo>> {
        if !self.ships_valid.get() {
            self.ships_valid.set(true);
            self.forget_ships();
            let mut list: Option<Rc<ScanList>> = None;
            if self.get_scan_list(&mut list, Self::scan_types()) {
                let list = list.expect("The scan list exists.");
                let pilot = self.pilot();
                let position = pilot.required_ship().get_position();
                for entry in &list.objects[..list.count.get().max(0) as usize] {
                    if let Some(ship) = entry.get() {
                        let spare = self.spare_ships.borrow_mut().pop();
                        let ship_info = match spare {
                            Some(spare) => {
                                spare.set(pilot.ship.get(), ship.clone());
                                spare
                            }
                            None => ShipInfo::new(pilot.ship.get().as_ref(), &ship),
                        };
                        if Self::scan_types().contains(ship_info.get_object_type()) {
                            self.found.borrow_mut().push((
                                (ship.get_position() - position).magnitude_squared(),
                                ship_info,
                                ship,
                            ));
                        } else {
                            self.spare_ships.borrow_mut().push(ship_info);
                        }
                    }
                }
                let mut found = std::mem::take(&mut *self.found.borrow_mut());
                ListSort::sort_as_dotnet(&mut found, |first, second| {
                    compare_single(first.0, second.0)
                });
                for (_, ship_info, ship) in &found {
                    self.ships.borrow_mut().push(ship_info.clone());
                    let watcher = self.watch(ship);
                    self.ship_watchers.borrow_mut().push(watcher);
                }
                found.clear();
                *self.found.borrow_mut() = found;
            }
        }
        self.forget_destroyed();
        self.ships.borrow().clone()
    }
    fn get_obstacles(&self) -> Vec<SpaceObjectWatcher> {
        if !self.obstacles_valid.get() {
            self.obstacles_valid.set(true);
            let mut obstacles = std::mem::take(&mut *self.obstacles.borrow_mut());
            self.forget(&mut obstacles);
            *self.obstacles.borrow_mut() = obstacles;
            let mut list: Option<Rc<ScanList>> = None;
            if self.get_scan_list(&mut list, Self::obstacle_types()) {
                let list = list.expect("The scan list exists.");
                for entry in &list.objects[..list.count.get().max(0) as usize] {
                    if let Some(obstacle) = entry.get() {
                        let watcher = self.watch(&obstacle);
                        self.obstacles.borrow_mut().push(watcher);
                    }
                }
            }
        }
        self.forget_destroyed();
        self.obstacles.borrow().clone()
    }
    pub fn invalidate(&self) {
        self.ships_valid.set(false);
        self.obstacles_valid.set(false);
        self.forget_ships();
    }
    pub fn get_closest_trailing_ship(&self) -> f32 {
        let pilot = self.pilot();
        let mut closest = f32::MAX;
        for other in pilot.surroundings.get_ships() {
            if !other.get_object_type().is_ship() || other.is_player() {
                continue;
            }
            let target = other.get_target();
            if let Some(target) = target
                && target.get_id() == pilot.own_ship.get_id()
                && TurnHelper::is_closing(&other, &pilot.own_ship, 0.0)
                && other.get_my_attitude() <= Self::TRAILING_ATTITUDE
            {
                let own_center = pilot.own_ship.get_center();
                let other_center = other.get_center();
                let length = FastMath::length(other_center - own_center);
                closest = if length < closest { length } else { closest };
            }
        }
        closest
    }
    pub fn find_obstacle(
        &self,
        ignored_id: ObjectId,
        types: ObjectTypeSet,
    ) -> Option<Rc<dyn SpaceObject>> {
        let pilot = self.pilot();
        let speed = pilot.own_ship.get_speed();
        if speed < 5.0 {
            return None;
        }

        let mut obstacle: Option<Rc<dyn SpaceObject>> = None;
        let mut closest = 1.0e12f32;
        let transform = pilot.own_ship.get_transform();
        let position = transform.translation;
        let radius = pilot.own_ship.get_radius();
        let forward = TurnHelper::get_heading(pilot.ship.get().as_ref());
        if TurnHelper::get_speed(
            pilot.ship.get().as_ref(),
            1.0,
            MotionEstimateThrustEquipType::Nudge,
        ) * 0.5
            <= 1.0
        {
            return None;
        }

        let time = TurnHelper::get_acceleration_distance(
            pilot.ship.get().as_ref(),
            0.0,
            MotionEstimateThrustEquipType::Nudge,
        ) / speed
            + 6.0;
        let range = time * speed;
        let range_squared = range * range;

        let mut r#box = BoxExtents::default();
        let mut box_min = Vector::default();
        let mut box_max = Vector::default();
        if pilot
            .required_ship()
            .get_archetype_extents(&mut box_min, &mut box_max)
            == ObjectResult::Ok
        {
            r#box.low_x = box_min.x * 1.5;
            r#box.low_y = box_min.y * 1.5;
            r#box.low_z = box_min.z * 1.5;
            r#box.high_x = box_max.x * 1.5;
            r#box.high_y = box_max.y * 1.5;
            r#box.high_z = box_max.z * 1.5;
        }

        let mut leader: Option<Rc<dyn SpaceObject>> = None;
        pilot.required_ship().get_formation_leader(&mut leader);
        for watcher in self.get_obstacles() {
            let Some(candidate) = watcher.get() else {
                continue;
            };

            let existing = self.candidate.borrow().clone();
            let other = match existing {
                Some(other) => other,
                None => {
                    let other = ShipInfo::new(pilot.ship.get().as_ref(), &candidate);
                    *self.candidate.borrow_mut() = Some(other.clone());
                    other
                }
            };
            other.set(pilot.ship.get(), candidate.clone());
            if !types.contains(other.get_object_type()) {
                continue;
            }
            let to_other = other.get_center() - position;
            if Vector::dot(to_other, forward) < 0.0
                || to_other.magnitude_squared() > range_squared
                || other.get_id() == ignored_id
                || other.get_id() == pilot.own_ship.get_id()
            {
                continue;
            }
            if !Self::obstacle_types().contains(other.get_object_type())
                || other.get_radius() > 1000.0
            {
                continue;
            }

            let mut look_ahead_time = time;
            let mut compare_boxes = other.get_object_type() == ObjectType::Asteroid;
            let mut other_leader: Option<Rc<dyn SpaceObject>> = None;
            other.get_ship().get_formation_leader(&mut other_leader);
            if let (Some(other_leader), Some(leader)) = (other_leader.as_ref(), leader.as_ref())
                && other_leader.get_id() == leader.get_id()
            {
                compare_boxes = true;
                look_ahead_time = 0.3;
            }

            let center = other.get_center();
            let ahead = look_ahead_time * speed;
            let other_ahead = other.get_speed() * look_ahead_time;

            let hit = if compare_boxes {
                let mut other_min = Vector::default();
                let mut other_max = Vector::default();
                if other
                    .get_ship()
                    .get_archetype_extents(&mut other_min, &mut other_max)
                    != ObjectResult::Ok
                {
                    continue;
                }
                let mut swept = r#box;
                swept.low_z -= ahead;
                let other_box = BoxExtents {
                    low_x: other_min.x,
                    low_y: other_min.y,
                    low_z: other_min.z - other_ahead,
                    high_x: other_max.x,
                    high_y: other_max.y,
                    high_z: other_max.z,
                };
                IntersectionTests::boxes_collide(transform, swept, other.get_transform(), other_box)
            } else {
                let mut collision_time = 0.0f32;
                let other_radius = TurnHelper::get_radius_ship(&other);
                let other_end = center + other.get_heading() * other_ahead;
                let end = forward * ahead + position;
                TurnHelper::get_collision_time(
                    radius,
                    position,
                    end,
                    other_radius,
                    center,
                    other_end,
                    &mut collision_time,
                )
            };

            if hit {
                let distance = FastMath::length(center - position);
                if distance < closest {
                    closest = distance;
                    obstacle = Some(other.get_ship());
                }
            }
        }
        obstacle
    }
    pub fn find_threat(&self, range: f32) -> Option<Rc<dyn SpaceObject>> {
        let pilot = self.pilot();
        let mut threat: Option<Rc<dyn SpaceObject>> = None;
        let mut closest = 100000.0f32;
        let position = TurnHelper::get_center(pilot.ship.get().as_ref());
        for other in self.get_ships() {
            if !other.get_object_type().is_ship() {
                continue;
            }
            if other.get_my_attitude() <= Reputation::HOSTILE_REPUTATION
                && (range < 0.0 || TurnHelper::get_distance_other(&pilot.own_ship, &other) < range)
            {
                let distance = TurnHelper::get_distance_first_second(position, other.get_center());
                if distance < closest {
                    closest = distance;
                    threat = Some(other.ship.borrow().clone());
                }
            }
        }
        threat
    }
    pub fn is_enemy_behind(&self, angle: f32, range: f32) -> bool {
        let pilot = self.pilot();
        for other in self.get_ships() {
            if !other.get_object_type().is_ship() {
                continue;
            }
            let other_center = other.get_center();
            let from_other = pilot.own_ship.get_center() - other_center;
            let along = Vector::dot(from_other, pilot.own_ship.get_heading());
            if along > 0.0
                && from_other.magnitude_squared() < range * range
                && other.get_velocity().magnitude_squared() > 100.0
                && Vector::dot(other.get_heading(), pilot.own_ship.get_heading()) > 0.95
                && other.get_my_attitude() <= Reputation::HOSTILE_REPUTATION
            {
                let ratio = along / from_other.magnitude();
                let cosine = if 1.0 < ratio { 1.0 } else { ratio };
                if cosine.acos() <= angle {
                    return true;
                }
            }
        }
        false
    }
    pub fn on_damage(&self, damage_event: &Rc<DamageEvent>) {
        let cause = damage_event.cause.get();
        if damage_event.ship.get() == self.pilot().own_ship.get_id()
            && cause.0 >= DamageCause::Gun.0
            && cause.0 <= DamageCause::Mine.0
        {
            self.recent_damage
                .set(self.recent_damage.get() + damage_event.amount.get());
        }
    }
    pub fn add_missile(&self, missile_event: &Rc<MissileEvent>) {
        let missile = self
            .pilot()
            .manager()
            .required_database()
            .find_object(missile_event.missile.get());
        self.missiles
            .borrow_mut()
            .push(Watcher::new(missile.as_ref()));
    }
    pub fn evade_break_active(&self) -> bool {
        self.evade_break.get().active
    }
    pub fn evade_dodge_more_active(&self) -> bool {
        self.evade_dodge_more.get().active
    }
    pub fn engine_kill_face_active(&self) -> bool {
        self.engine_kill_face.get().active
    }
    pub fn roll_active(&self) -> bool {
        self.roll.get().active
    }
    pub fn afterburner_active(&self) -> bool {
        self.afterburner.get().active
    }
    pub fn brake_reverse_active(&self) -> bool {
        self.brake_reverse.get().active
    }
    pub fn is_missile_near(&self) -> bool {
        self.time_until_missile_hit.get() > 0.0
            && (self.is_missile_break_time()
                || self.is_missile_slide_time()
                || self.is_missile_afterburn_time())
    }
    pub fn is_missile_break_time(&self) -> bool {
        let time = self.time_until_missile_hit.get();
        time > 0.0
            && time
                <= self
                    .pilot()
                    .personality
                    .missile_reaction
                    .evade_break_missile_reaction_time
                    .get()
    }
    pub fn is_missile_slide_time(&self) -> bool {
        let time = self.time_until_missile_hit.get();
        time > 0.0
            && time
                <= self
                    .pilot()
                    .personality
                    .missile_reaction
                    .evade_slide_missile_reaction_time
                    .get()
    }
    pub fn is_missile_afterburn_time(&self) -> bool {
        let time = self.time_until_missile_hit.get();
        time > 0.0
            && time
                <= self
                    .pilot()
                    .personality
                    .missile_reaction
                    .evade_afterburn_missile_reaction_time
                    .get()
    }
    pub fn is_missile_break_formation_time(&self) -> bool {
        let time = self.time_until_missile_hit.get();
        time > 0.0
            && time
                <= self
                    .pilot()
                    .personality
                    .formation
                    .break_formation_missile_reaction_time
                    .get()
    }
    pub fn is_missile_break_apart_formation_time(&self) -> bool {
        let time = self.time_until_missile_hit.get();
        time > 0.0
            && time
                <= self
                    .pilot()
                    .personality
                    .formation
                    .break_apart_formation_missile_reaction_time
                    .get()
    }
}

fn compare_single(first: f32, second: f32) -> i32 {
    if first < second {
        return -1;
    }
    if first > second {
        return 1;
    }
    if first == second {
        return 0;
    }
    if first.is_nan() {
        if second.is_nan() { 0 } else { -1 }
    } else {
        1
    }
}

fn initial_scan_types() -> ObjectTypeSet {
    ObjectTypeSet::ships().union(ObjectTypeSet::solars())
}

fn initial_obstacle_types() -> ObjectTypeSet {
    ObjectTypeSet::ships().union(ObjectTypeSet::create(&[
        ObjectType::Satellite,
        ObjectType::MissionSatellite,
        ObjectType::Asteroid,
    ]))
}
