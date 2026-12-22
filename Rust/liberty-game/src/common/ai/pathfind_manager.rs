use crate::arrays::Arrays;
use crate::common::BaseWatcher;
use crate::common::GameObject;
use crate::common::GeometrySphere;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemRayHit;
use crate::common::ScanList;
use crate::common::SpaceObject;
use crate::common::SpaceObjectDatabase;
use crate::common::SpatialPartitionQueryResult;
use crate::common::SystemId;
use crate::common::Watcher;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorType;
use crate::common::ai::IntersectionTests;
use crate::common::ai::PathfindRay;
use crate::common::ai::SteeringKind;
use crate::common::ai::SteeringMode;
use crate::common::ai::TurnHelper;
use crate::common::ai::WayResult;
use crate::common::ai::WayRoundState;
use crate::game_random::GameRandom;
use crate::server::UserZoneType;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static PATHFIND_MANAGER_FREE_FLIGHT_BEHAVIORS: RefCell<Vec<BehaviorType>> = RefCell::new(vec![
        BehaviorType::Buzz,
        BehaviorType::Trail,
        BehaviorType::Evade,
        BehaviorType::LargeShip,
        BehaviorType::Strafe,
        BehaviorType::DrasticEvade,
    ]);
}

pub struct PathfindManager {
    pub this: Weak<Self>,
    pub has_user_zone: Cell<bool>,
    pub zone: Rc<PathfindManagerUserZone>,
    pub target: Cell<ObjectId>,
    pub way_round: Rc<PathfindManagerAvoidance>,
    pub avoid_time: Cell<f32>,
    pub avoid_direction: Cell<Vector>,
    pub path_valid: Cell<bool>,
    pub destination: Cell<Vector>,
    pub owner: Option<Weak<BehaviorManager>>,
    pub ship_type: ObjectType,
    pub rays_timer: Cell<PathfindManagerTimer>,
    pub stop_distance_from300: Cell<f32>,
    pub goal_position: Cell<Vector>,
    pub goal_timer: Cell<PathfindManagerTimer>,
    nearby: Rc<SpatialPartitionQueryResult<dyn SpaceObject>>,
    capsule: Rc<PathfindManagerCapsule>,
    best_capsule: Rc<PathfindManagerCapsule>,
    pub steering_goal: Rc<PathfindManagerGoal>,
    pub ramp_nudge: Cell<bool>,
    pub enabled: Cell<bool>,
    pub obstacle_types: Cell<ObjectTypeSet>,
    pub give_way: Cell<bool>,
    pub avoid_obstacles: Cell<bool>,
    pub obstacle: Cell<ObjectId>,
    pub avoiding: Cell<bool>,
    pub rays: Rc<PathfindRay>,
}

impl PathfindManager {
    pub const STOP_MEASURE_TIME: f32 = 1000.0;
    pub const AVOIDANCE_DURATION: f32 = 4.0;
    pub fn with_free_flight_behaviors<R>(f: impl FnOnce(&RefCell<Vec<BehaviorType>>) -> R) -> R {
        PATHFIND_MANAGER_FREE_FLIGHT_BEHAVIORS.with(f)
    }
    pub fn new(manager: Weak<BehaviorManager>, ship: &Rc<dyn SpaceObject>) -> Rc<Self> {
        let zone = PathfindManagerUserZone::new();
        let way_round = PathfindManagerAvoidance::new();
        let mut rays_timer = PathfindManagerTimer::new();
        let mut goal_timer = PathfindManagerTimer::new();
        let nearby = SpatialPartitionQueryResult::<dyn SpaceObject>::new();
        let capsule = PathfindManagerCapsule::new();
        let best_capsule = PathfindManagerCapsule::new();
        let steering_goal = PathfindManagerGoal::new();
        let mut ship_type = ObjectType::default();
        ship.query_object_type(&mut ship_type);
        let rays = PathfindRay::new(manager.clone(), ship);
        rays.system.set(SystemId::none());
        rays_timer.set(0.5);
        goal_timer.set(0.1);
        let stop_distance_from300 = PathfindManager::stop_distance_of(ship);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            has_user_zone: Cell::new(false),
            zone,
            target: Cell::new(ObjectId::default()),
            way_round,
            avoid_time: Cell::new(0.0),
            avoid_direction: Cell::new(Vector::new(0.0, 1.0, 0.0)),
            path_valid: Cell::new(false),
            destination: Cell::new(Vector::default()),
            owner: Some(manager),
            ship_type,
            rays_timer: Cell::new(rays_timer),
            stop_distance_from300: Cell::new(stop_distance_from300),
            goal_position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            goal_timer: Cell::new(goal_timer),
            nearby,
            capsule,
            best_capsule,
            steering_goal,
            ramp_nudge: Cell::new(false),
            enabled: Cell::new(true),
            obstacle_types: Cell::new(ObjectTypeSet::all()),
            give_way: Cell::new(true),
            avoid_obstacles: Cell::new(true),
            obstacle: Cell::new(ObjectId::default()),
            avoiding: Cell::new(false),
            rays,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn owner(&self) -> Rc<BehaviorManager> {
        self.owner
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The behavior manager is gone.")
    }
    fn stop_distance_of(ship: &Rc<dyn SpaceObject>) -> f32 {
        let speed = ship.get_speed(1.0, MotionEstimateThrustEquipType::Normal);
        if speed == -1.0 {
            0.0
        } else {
            ship.get_distance_traveled(
                0.0,
                300.0,
                PathfindManager::STOP_MEASURE_TIME,
                MotionEstimateThrustEquipType::Normal,
            )
        }
    }
    pub fn is_avoiding_obstacle(&self) -> bool {
        if self.obstacle.get() == ObjectId::none() {
            return false;
        }
        self.avoiding.get()
    }
    pub fn destruct(&self) {
        self.steering_goal.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn measure_stop_distance(&self) {
        let ship = self.owner().required_owner();
        self.stop_distance_from300
            .set(PathfindManager::stop_distance_of(&ship));
    }
    pub fn connect(&self, database: Option<&Rc<dyn SpaceObjectDatabase>>) {
        self.rays.system.set(match database {
            Some(database) => database.required_system().get_id(),
            None => SystemId::none(),
        });
    }
    pub fn submit_user_zone(&self, zone: &Rc<PathfindManagerUserZone>) {
        self.has_user_zone.set(true);
        self.zone.copy_from(zone);
    }
    pub fn clear_user_zone(&self) {
        self.has_user_zone.set(false);
    }
    pub fn in_user_zone(&self, position: Vector) -> bool {
        if !self.has_user_zone.get() {
            return true;
        }

        let owner = self.owner();
        let ship_center = TurnHelper::get_center(Some(&owner.required_owner()));
        let zone = &self.zone;
        let radius_squared = zone.sphere.radius.get() * zone.sphere.radius.get();

        let inside = match zone.r#type.get() {
            UserZoneType::Sphere => {
                (ship_center - zone.sphere.center.get()).magnitude_squared() < radius_squared
            }
            UserZoneType::Box => zone.r#box.contains(position),
            UserZoneType::ObjectSphere => {
                let database = owner.database.borrow().clone();
                let Some(database) = database else {
                    return false;
                };
                let Some(zone_object) = database.find_object(zone.object.get()) else {
                    return false;
                };
                (ship_center - zone_object.get_position()).magnitude_squared() < radius_squared
            }
        };

        if zone.exclude.get() != 0 {
            !inside
        } else {
            inside
        }
    }
    pub fn get_obstacle_capsule(
        &self,
        obstacle: &Rc<dyn SpaceObject>,
        capsule: &Rc<PathfindManagerCapsule>,
    ) {
        let transform = obstacle.get_transform();
        let mut low_corner = Vector::default();
        let mut high_corner = Vector::default();
        if obstacle.get_archetype_extents(&mut low_corner, &mut high_corner) != ObjectResult::Ok {
            let mut radius = 0.0f32;
            let mut center = Vector::default();
            obstacle.get_physical_radius(&mut radius, &mut center);
            capsule.axis.start.set(center);
            capsule.axis.delta.set(Vector::new(0.0, 1.0, 0.0));
            capsule.radius.set(radius);

            let mut atmosphere = 0.0f32;
            obstacle.get_atmosphere_range(&mut atmosphere);
            if atmosphere > radius {
                capsule.radius.set(atmosphere);
            }
            return;
        }

        let box_center = (low_corner + high_corner) * 0.5;
        let size_x = high_corner.x - low_corner.x;
        let size_y = high_corner.y - low_corner.y;
        let size_z = high_corner.z - low_corner.z;
        if size_x > size_y && size_x > size_z {
            capsule
                .axis
                .start
                .set(Vector::new(low_corner.x, box_center.y, box_center.z));
            capsule.axis.delta.set(
                Vector::new(high_corner.x, box_center.y, box_center.z) - capsule.axis.start.get(),
            );
            capsule
                .radius
                .set((if size_y < size_z { size_z } else { size_y }) * 0.5);
        } else if size_y > size_x && size_y > size_z {
            capsule
                .axis
                .start
                .set(Vector::new(box_center.x, low_corner.y, box_center.z));
            capsule.axis.delta.set(
                Vector::new(box_center.x, high_corner.y, box_center.z) - capsule.axis.start.get(),
            );
            capsule
                .radius
                .set((if size_x < size_z { size_z } else { size_x }) * 0.5);
        } else {
            capsule
                .axis
                .start
                .set(Vector::new(box_center.x, box_center.y, low_corner.z));
            capsule.axis.delta.set(
                Vector::new(box_center.x, box_center.y, high_corner.z) - capsule.axis.start.get(),
            );
            capsule
                .radius
                .set((if size_x < size_y { size_y } else { size_x }) * 0.5);
        }
        capsule
            .axis
            .start
            .set(transform.rotate_translate(capsule.axis.start.get()));
        capsule
            .axis
            .delta
            .set(transform.rotate(capsule.axis.delta.get()));
    }
    pub fn get_way_round(
        &self,
        capsule: &Rc<PathfindManagerCapsule>,
        goal: Vector,
        ship_transform: Transform,
        way: &mut Vector,
        facing: bool,
    ) -> WayResult {
        let capsule_center = capsule.get_center();
        let mut from_center = ship_transform.translation - capsule_center;
        from_center.normalize();
        let mut hit = Vector::default();
        if !IntersectionTests::intersect_capsule(capsule_center, from_center, capsule, &mut hit) {
            return WayResult::NoWay;
        }

        let mut to_ship = ship_transform.translation - capsule_center;
        let ship_distance = to_ship.magnitude();
        if ship_distance < 1.0 {
            return WayResult::Clear;
        }
        to_ship /= ship_distance;

        let mut to_goal = goal - capsule_center;
        let goal_distance = to_goal.magnitude();
        if goal_distance < 1.0 {
            return WayResult::Clear;
        }
        to_goal /= goal_distance;

        let mut ahead = goal - ship_transform.translation;
        let ahead_distance = ahead.magnitude();
        if ahead_distance < 1.0 {
            return WayResult::Clear;
        }
        ahead /= ahead_distance;

        if Vector::dot(to_ship, to_goal) > 0.9
            && (!facing
                || Vector::dot(ahead, -ship_transform.orientation.get_k())
                    .partial_cmp(&0.85)
                    .is_none_or(Ordering::is_ge))
        {
            return WayResult::Clear;
        }

        if FastMath::length(ship_transform.translation - capsule_center)
            > FastMath::length(hit - capsule_center) * 1.2
        {
            return WayResult::Outside;
        }

        if FastMath::length(goal - ship_transform.translation) > 100.0 {
            let side = PathfindManager::rotate_toward(to_ship, to_goal, 0.3);
            if !IntersectionTests::intersect_capsule(capsule_center, side, capsule, way) {
                return WayResult::NoWay;
            }
        } else {
            *way = goal;
        }
        WayResult::Found
    }
    pub fn update_avoidance(&self, interval: f32) {
        let found = self.find_path();
        let transform = self.owner().required_owner().get_transform();
        if found == WayResult::Found {
            self.avoid_direction.set(self.way_round.direction.get());
            self.avoid_time.set(PathfindManager::AVOIDANCE_DURATION);
        } else if found == WayResult::Clear
            || {
                self.avoid_time.set(self.avoid_time.get() - interval);
                self.avoid_time.get() < 0.0
            }
            || !self.path_valid.get()
        {
            self.avoid_time.set(0.0);
            self.way_round.reset();
        } else {
            let mut to_destination = self.destination.get() - transform.translation;
            to_destination.normalize();
            let turn_fraction = (PathfindManager::AVOIDANCE_DURATION - self.avoid_time.get())
                * (1.0 / PathfindManager::AVOIDANCE_DURATION);
            self.way_round.sharp_turn.set(false);
            self.way_round.state.set(WayRoundState::TurningBack);
            self.way_round.direction.set(PathfindManager::turn_toward(
                self.avoid_direction.get(),
                to_destination,
                turn_fraction,
            ));
        }
    }
    pub fn find_path(&self) -> WayResult {
        let way_round = &self.way_round;
        way_round.reset();
        self.obstacle.set(ObjectId::none());
        self.avoiding.set(false);

        let owner = self.owner();
        let mut destination = self.goal_position.get();
        self.destination.set(destination);
        let behavior = owner.current_behavior.get();
        if behavior == BehaviorType::Formation {
            return WayResult::NothingToAvoid;
        }

        let free_flight = PathfindManager::with_free_flight_behaviors(|behaviors| {
            behaviors.borrow().contains(&behavior)
        });

        let ship = owner.required_owner();
        let transform = ship.get_transform();
        if destination.magnitude_squared() < 1.0 {
            if !free_flight {
                self.path_valid.set(false);
                return WayResult::NothingToAvoid;
            }
            destination = transform.rotate_translate(Vector::new(0.0, 0.0, -2000.0));
        }
        self.path_valid.set(true);

        let mut throttle = 1.0f32;
        ship.get_throttle(&mut throttle);
        if throttle < 0.1 {
            return WayResult::NothingToAvoid;
        }

        let solid_types = ObjectTypeSet::create(&[
            ObjectType::BlackHole,
            ObjectType::Satellite,
            ObjectType::JumpGate,
            ObjectType::Station,
            ObjectType::AirlockGate,
            ObjectType::JumpHole,
            ObjectType::WeaponsPlatform,
            ObjectType::DestroyableDepot,
            ObjectType::NonTargetable,
            ObjectType::MissionSatellite,
        ]);
        let mut scan: Option<Rc<ScanList>> = None;
        owner
            .pilot
            .surroundings
            .get_scan_list(&mut scan, solid_types);
        let Some(scan) = scan else {
            return WayResult::NothingToAvoid;
        };

        let nearby = &self.nearby;
        nearby.clear();
        let planetary_types =
            ObjectTypeSet::create(&[ObjectType::Moon, ObjectType::Planet, ObjectType::Sun]);
        let spatial = owner.required_database().get_spatial(planetary_types);
        if let Some(spatial) = spatial {
            spatial.query(
                GeometrySphere::new_sphere_center_sphere_radius(transform.translation, 20000.0),
                nearby,
            );
        }

        let mut best_distance = f32::MAX;
        let mut best_obstacle: Option<Rc<dyn SpaceObject>> = None;
        let best_capsule = &self.best_capsule;
        for pass in 0..2 {
            let object_count = if pass == 0 {
                scan.count.get() as u32
            } else {
                nearby.count.get()
            };
            let types = if pass == 0 {
                solid_types
            } else {
                planetary_types
            };
            for object_index in 0..object_count {
                let candidate = if pass == 0 {
                    scan.objects[object_index as usize].get()
                } else {
                    nearby.get(object_index)
                };
                let Some(candidate) = candidate else {
                    continue;
                };
                let mut object_type = ObjectType::None;
                candidate.query_object_type(&mut object_type);
                if !types.contains(object_type) {
                    continue;
                }
                let is_planetary = object_type.is_planetary();

                let capsule = &self.capsule;
                self.get_obstacle_capsule(&candidate, capsule);
                if capsule.radius.get() < 100.0 || capsule.radius.get() > 20000.0 {
                    continue;
                }

                let clearance = capsule.radius.get() * 0.15;
                let minimum_margin = if is_planetary && free_flight {
                    750.0
                } else {
                    250.0
                };
                let margin = if minimum_margin < clearance {
                    clearance
                } else {
                    minimum_margin
                };
                capsule.radius.set(capsule.radius.get() + margin);
                capsule
                    .radius
                    .set(capsule.radius.get() + self.stop_distance_from300.get() * 0.5);
                if IntersectionTests::in_capsule(transform.translation, capsule) {
                    let distance_to_destination =
                        FastMath::length(capsule.get_center() - destination);
                    if distance_to_destination < best_distance {
                        best_distance = distance_to_destination;
                        best_capsule.copy_from(capsule);
                        best_obstacle = Some(candidate);
                    }
                }
            }
        }

        let Some(best_obstacle) = best_obstacle else {
            return WayResult::NothingToAvoid;
        };

        if behavior == BehaviorType::Goto
            && FastMath::length(best_obstacle.get_position() - destination) <= 1.0
        {
            return WayResult::NothingToAvoid;
        }

        self.obstacle.set(best_obstacle.get_id());
        self.avoiding.set(true);

        let mut obstacle_type = ObjectType::None;
        best_obstacle.query_object_type(&mut obstacle_type);
        let obstacle_is_planetary = obstacle_type.is_planetary();
        if obstacle_is_planetary {
            let obstacle_distance =
                FastMath::length(best_obstacle.get_position() - transform.translation);
            let mut atmosphere = 0.0f32;
            best_obstacle.get_atmosphere_range(&mut atmosphere);
            if obstacle_distance <= atmosphere {
                way_round.in_atmosphere.set(true);
            }

            if free_flight {
                let mut target_object: Option<Rc<dyn SpaceObject>> = None;
                ship.get_target(&mut target_object);
                if let Some(target_object) = target_object {
                    let target_position = target_object.get_position();
                    if FastMath::length(target_position - transform.translation) > 500.0 {
                        destination = target_position;
                    } else {
                        way_round.state.set(WayRoundState::AwayFromPlanet);
                        way_round.sharp_turn.set(true);
                        let mut away = best_capsule.get_center() - transform.translation;
                        away.normalize();
                        way_round.direction.set(-away);
                        return WayResult::Found;
                    }
                }
            }
        }

        let mut way = Vector::default();
        if IntersectionTests::in_capsule(destination, best_capsule) {
            let result = self.get_way_round(
                best_capsule,
                destination,
                transform,
                &mut way,
                way_round.in_atmosphere.get(),
            );
            if result != WayResult::Found {
                return result;
            }
        } else {
            if obstacle_is_planetary {
                let mut radius = 0.0f32;
                let mut atmosphere = 0.0f32;
                let mut center = Vector::default();
                best_obstacle.get_physical_radius(&mut radius, &mut center);
                best_obstacle.get_atmosphere_range(&mut atmosphere);
                radius = (if radius < atmosphere {
                    atmosphere
                } else {
                    radius
                }) + 200.0;
                let mut direction = destination - transform.translation;
                direction.normalize();
                if !IntersectionTests::intersect_sphere(
                    transform.translation,
                    direction,
                    center,
                    radius,
                )
                .0
                {
                    return WayResult::NothingToAvoid;
                }
            } else {
                let ray_hits = Arrays::new_make(1, &mut PhysicsSystemRayHit::new);
                let simple = best_obstacle
                    .get_common_object()
                    .and_then(|object| object.as_simple_object())
                    .expect("The space object has no SimpleObject.");
                let simple: Rc<dyn GameObject> = simple;
                if PhysicsSystem::find_ray_intersect(
                    &simple,
                    transform.translation,
                    destination,
                    &ray_hits,
                ) == 0
                {
                    return WayResult::NothingToAvoid;
                }
            }

            let result = self.get_way_round(best_capsule, destination, transform, &mut way, false);
            if result != WayResult::Found {
                return result;
            }
        }

        way_round.state.set(WayRoundState::Found);
        way_round.sharp_turn.set(false);
        let mut direction = way - transform.translation;
        direction.normalize();
        way_round.direction.set(direction);
        if Vector::dot(-transform.orientation.get_k(), way_round.direction.get()) < 0.5 {
            way_round.sharp_turn.set(true);
        }
        WayResult::Found
    }
    pub fn set_avoidance(&self, enable: bool) {
        self.avoid_obstacles.set(enable);
        self.give_way.set(enable);
        if !enable {
            let goal = &self.steering_goal;
            if goal.mode.get() == SteeringMode::GiveWay {
                self.owner()
                    .pilot
                    .thrust()
                    .set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
            }
            goal.mode.set(SteeringMode::None);
            goal.object.set_t(None);
            goal.nudge.set(Vector::new(0.0, 0.0, 0.0));
            goal.point.set(Vector::new(0.0, 0.0, 0.0));
            goal.throttle.set(1.0);
            goal.kind.set(SteeringKind::None);
        }
    }
    pub fn update_goal(&self) {
        let goal = &self.steering_goal;
        goal.object.copy_from(None);
        goal.mode.set(SteeringMode::None);
        goal.point.set(Vector::new(0.0, 0.0, 0.0));
        goal.nudge.set(Vector::new(0.0, 0.0, 0.0));
        goal.throttle.set(1.0);
        goal.kind.set(SteeringKind::None);

        let mut kind = SteeringKind::None;
        let mut point = goal.point.get();
        let mut throttle = goal.throttle.get();
        let steering = self.get_steering(&mut point, &mut throttle, &mut kind);
        goal.point.set(point);
        goal.throttle.set(throttle);
        if steering {
            goal.object.copy_from(None);
            goal.mode.set(SteeringMode::Point);
            goal.kind.set(kind);
        } else if self.ship_type == ObjectType::Fighter
            || self.ship_type == ObjectType::Freighter
            || self.ship_type == ObjectType::Transport
        {
            let mut give_way_object: Option<Rc<dyn SpaceObject>> = None;
            let mut nudge = Vector::default();
            if self.find_object_to_give_way_to(&mut nudge, &mut give_way_object, self.target.get())
            {
                goal.object.copy_from(give_way_object.as_ref());
                goal.kind.set(SteeringKind::GiveWay);
                let owner = self.owner();
                let mut cruise = false;
                owner.required_owner().is_cruise_active(&mut cruise);
                let mut r#type = ObjectType::None;
                if let Some(blocker) = goal.object.get() {
                    blocker.query_object_type(&mut r#type);
                }

                self.ramp_nudge.set(!cruise || r#type.is_ship());
                if !self.ramp_nudge.get() {
                    owner.pilot.thrust().set_nudge_vector(nudge);
                }
                goal.mode.set(SteeringMode::GiveWay);
                goal.nudge.set(nudge);
            }
        }
    }
    pub fn update(&self, interval: f32) {
        if !self.ship_type.is_ship() {
            return;
        }

        let owner = self.owner();
        let behavior = owner.current_behavior.get();
        if PathfindManager::without_pathfinding(behavior) {
            self.rays.blockage.reset();
            self.way_round.reset();
            return;
        }

        let previous_mode = self.steering_goal.mode.get();
        let mut goal_timer = self.goal_timer.get();
        let goal_due = goal_timer.update(interval);
        self.goal_timer.set(goal_timer);
        if goal_due {
            self.update_goal();
        }
        if self.steering_goal.mode.get() == SteeringMode::GiveWay {
            if self.ramp_nudge.get() {
                owner
                    .pilot
                    .thrust()
                    .ramp_nudge_vector(self.steering_goal.nudge.get(), interval);
            }
        } else if previous_mode == SteeringMode::GiveWay {
            owner
                .pilot
                .thrust()
                .set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
        }

        if self.enabled.get() && self.avoid_obstacles.get() {
            self.update_avoidance(interval);
            let mut rays_timer = self.rays_timer.get();
            let rays_due = rays_timer.update(interval);
            self.rays_timer.set(rays_timer);
            if rays_due {
                self.rays.update(self.rays_timer.get().period);
                let mut rays_timer = self.rays_timer.get();
                rays_timer.period = if self.rays.is_blocked() { 0.1 } else { 0.5 };
                self.rays_timer.set(rays_timer);
            }
        }
    }
    pub fn get_steering(
        &self,
        position: &mut Vector,
        throttle: &mut f32,
        kind: &mut SteeringKind,
    ) -> bool {
        if !self.enabled.get() || !self.avoid_obstacles.get() {
            return false;
        }

        let ship = self.owner().required_owner();
        let mut zone_direction = Vector::default();
        if self.get_user_zone_direction(&mut zone_direction) {
            *kind = SteeringKind::UserZone;
            *position = zone_direction * 100.0 + ship.get_transform().translation;
            return true;
        }

        let way_round = &self.way_round;
        if way_round.state.get() != WayRoundState::None {
            let transform = ship.get_transform();
            *position = way_round.direction.get() * 100.0 + transform.translation;
            *throttle = TurnHelper::get_approach_throttle(&ship, *position, 0.0, 0.0);

            if way_round.in_atmosphere.get()
                && Vector::dot(-transform.orientation.get_k(), way_round.direction.get()) < 0.93
            {
                *throttle = 0.0;
            }
            *kind = SteeringKind::WayRound;
            if position.magnitude_squared() > 1.0 {
                return true;
            }
        } else {
            let mut escape = Vector::default();
            let mut obstacle = ObjectId::none();
            if self.rays.get_point(&mut escape, &mut obstacle) && obstacle != self.target.get() {
                *position = escape;
                *throttle = self.rays.get_throttle();
                *kind = SteeringKind::ProbeRays;
                return true;
            }
            *kind = SteeringKind::None;
        }
        false
    }
    pub fn get_user_zone_direction(&self, direction: &mut Vector) -> bool {
        if !self.has_user_zone.get() {
            return false;
        }

        let owner = self.owner();
        let ship_center = TurnHelper::get_center(Some(&owner.required_owner()));
        let zone = &self.zone;
        let distance;
        let mut to_zone;
        match zone.r#type.get() {
            UserZoneType::Box => {
                let distance_squared = zone.r#box.get_distance_squared(ship_center);
                distance = if distance_squared < 0.0 {
                    -(-distance_squared).sqrt()
                } else {
                    distance_squared.sqrt()
                };
                to_zone = zone.r#box.transform.get().translation - ship_center;
                to_zone.normalize();
            }
            UserZoneType::Sphere | UserZoneType::ObjectSphere => {
                if zone.r#type.get() == UserZoneType::ObjectSphere {
                    let database = owner.database.borrow().clone();
                    let Some(database) = database else {
                        return false;
                    };
                    let Some(zone_object) = database.find_object(zone.object.get()) else {
                        return false;
                    };
                    zone.sphere.center.set(zone_object.get_position());
                }
                distance = zone.sphere.get_distance(ship_center);
                to_zone = zone.sphere.center.get() - ship_center;
                to_zone.normalize();
            }
        }

        if zone.exclude.get() == 0 {
            if distance > 0.0 {
                *direction = to_zone;
                return true;
            }
        } else if distance < 0.0 {
            *direction = -to_zone;
            return true;
        }
        false
    }
    pub fn get_zone_direction(&self, direction: &mut Vector) -> bool {
        self.get_user_zone_direction(direction)
    }
    pub fn find_object_to_give_way_to(
        &self,
        away_direction: &mut Vector,
        give_way_object: &mut Option<Rc<dyn SpaceObject>>,
        ignored_id: ObjectId,
    ) -> bool {
        if !self.enabled.get() || !self.give_way.get() {
            return false;
        }

        let owner = self.owner();
        let state = owner.pilot.clone();
        *away_direction = Vector::new(0.0, 0.0, 0.0);
        let obstacle = state
            .surroundings
            .find_obstacle(ignored_id, self.obstacle_types.get());
        if let Some(obstacle) = obstacle {
            *away_direction = TurnHelper::get_away_direction(&state.own_ship, Some(&obstacle));
            *give_way_object = Some(obstacle);
            return true;
        }

        let mut blocker_id = ObjectId::none();
        if self.rays.get_direction(away_direction, &mut blocker_id) {
            *give_way_object = owner.required_database().find_object(blocker_id);
            return true;
        }
        false
    }
    pub fn is_clear(&self) -> bool {
        if self.rays.blockage.blocked.get() {
            return false;
        }
        !(self.way_round.state.get() != WayRoundState::None && self.way_round.sharp_turn.get())
    }
    pub fn turn_toward(from: Vector, target: Vector, fraction: f32) -> Vector {
        let cosine = Vector::dot(from, target).clamp(-1.0, 1.0);
        if cosine > 0.999 {
            return target;
        }
        let rotation = Quaternion::from_axis_angle(
            PathfindManager::turn_axis(from, target),
            cosine.acos() * fraction,
        );
        Matrix3::from_quaternion(rotation) * from
    }
    pub fn rotate_toward(vector: Vector, target: Vector, angle: f32) -> Vector {
        if Vector::dot(vector, target) > 0.999 {
            return target;
        }
        let rotation =
            Quaternion::from_axis_angle(PathfindManager::turn_axis(vector, target), angle);
        Matrix3::from_quaternion(rotation) * vector
    }
    fn turn_axis(from: Vector, target: Vector) -> Vector {
        let axis = Vector::cross(from, target);
        if axis.magnitude_squared() > 1e-12 {
            return axis;
        }
        let other = if from.x.abs() < 0.9 {
            Vector::new(1.0, 0.0, 0.0)
        } else {
            Vector::new(0.0, 1.0, 0.0)
        };
        Vector::cross(from, other)
    }
    pub fn without_pathfinding(behavior: BehaviorType) -> bool {
        behavior == BehaviorType::Idle
            || behavior == BehaviorType::Launch
            || behavior == BehaviorType::FreeFlight
            || behavior == BehaviorType::None
    }
}

#[derive(Default)]
pub struct PathfindManagerBox {
    pub this: Weak<Self>,
    pub transform: Cell<Transform>,
    pub half_extents: Cell<Vector>,
}

impl PathfindManagerBox {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            transform: Cell::new(Transform::identity()),
            half_extents: Cell::new(Vector::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_closest_point(&self, point: Vector, closest: &mut Vector) -> bool {
        let half_extents = self.half_extents.get();
        let mut outside = false;

        let excess_x = point.x.abs() - half_extents.x;
        if excess_x >= 0.0 {
            closest.x = (half_extents.x as f64).copysign(point.x as f64) as f32;
            outside = true;
        } else {
            closest.x = point.x;
        }

        let excess_y = point.y.abs() - half_extents.y;
        if excess_y >= 0.0 {
            closest.y = (half_extents.y as f64).copysign(point.y as f64) as f32;
            outside = true;
        } else {
            closest.y = point.y;
        }

        let excess_z = point.z.abs() - half_extents.z;
        if excess_z >= 0.0 {
            closest.z = (half_extents.z as f64).copysign(point.z as f64) as f32;
            outside = true;
        } else {
            closest.z = point.z;
        }

        if !outside {
            if excess_x >= excess_y {
                if excess_x >= excess_z {
                    closest.x = (half_extents.x as f64).copysign(point.x as f64) as f32;
                } else {
                    closest.z = (half_extents.z as f64).copysign(point.z as f64) as f32;
                }
            } else if excess_y >= excess_z {
                closest.y = (half_extents.y as f64).copysign(point.y as f64) as f32;
            } else {
                closest.z = (half_extents.z as f64).copysign(point.z as f64) as f32;
            }
        }
        outside
    }
    pub fn get_distance_squared(&self, point: Vector) -> f32 {
        let transform = self.transform.get();
        let local_point =
            Matrix3::transpose_multiply(transform.orientation, point - transform.translation);
        let mut closest = Vector::default();
        let outside = self.get_closest_point(local_point, &mut closest);
        let delta = local_point - closest;
        let mut distance = delta.magnitude_squared();
        if !outside {
            distance = -distance;
        }
        distance
    }
    pub fn contains(&self, point: Vector) -> bool {
        self.get_distance_squared(point) < 0.0
    }
}

#[derive(Default)]
pub struct PathfindManagerSphere {
    pub this: Weak<Self>,
    pub center: Cell<Vector>,
    pub radius: Cell<f32>,
}

impl PathfindManagerSphere {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            center: Cell::new(Default::default()),
            radius: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_distance(&self, point: Vector) -> f32 {
        let offset = point - self.center.get();
        offset.magnitude() - self.radius.get()
    }
}

pub struct PathfindManagerUserZone {
    pub this: Weak<Self>,
    pub r#type: Cell<UserZoneType>,
    pub exclude: Cell<i32>,
    pub sphere: Rc<PathfindManagerSphere>,
    pub r#box: Rc<PathfindManagerBox>,
    pub object: Cell<ObjectId>,
}

impl PathfindManagerUserZone {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            r#type: Cell::new(UserZoneType::default()),
            exclude: Cell::new(0),
            sphere: PathfindManagerSphere::new(),
            r#box: PathfindManagerBox::new(),
            object: Cell::new(ObjectId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<PathfindManagerUserZone>) {
        self.r#type.set(other.r#type.get());
        self.exclude.set(other.exclude.get());
        self.sphere.center.set(other.sphere.center.get());
        self.sphere.radius.set(other.sphere.radius.get());
        self.r#box.transform.set(other.r#box.transform.get());
        self.r#box.half_extents.set(other.r#box.half_extents.get());
        self.object.set(other.object.get());
    }
}

#[derive(Default)]
pub struct PathfindManagerSegment {
    pub this: Weak<Self>,
    pub start: Cell<Vector>,
    pub delta: Cell<Vector>,
}

impl PathfindManagerSegment {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            start: Cell::new(Default::default()),
            delta: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct PathfindManagerCapsule {
    pub this: Weak<Self>,
    pub radius: Cell<f32>,
    pub axis: Rc<PathfindManagerSegment>,
}

impl PathfindManagerCapsule {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            radius: Cell::new(0.0),
            axis: PathfindManagerSegment::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_center(&self) -> Vector {
        self.axis.start.get() + self.axis.delta.get() * 0.5
    }
    pub fn copy_from(&self, other: &Rc<PathfindManagerCapsule>) {
        self.radius.set(other.radius.get());
        self.axis.start.set(other.axis.start.get());
        self.axis.delta.set(other.axis.delta.get());
    }
}

#[derive(Default)]
pub struct PathfindManagerAvoidance {
    pub this: Weak<Self>,
    pub state: Cell<WayRoundState>,
    pub direction: Cell<Vector>,
    pub sharp_turn: Cell<bool>,
    pub in_atmosphere: Cell<bool>,
}

impl PathfindManagerAvoidance {
    pub fn new() -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            state: Cell::new(WayRoundState::None),
            direction: Cell::new(Vector::default()),
            sharp_turn: Cell::new(false),
            in_atmosphere: Cell::new(false),
        });
        this.reset();
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn reset(&self) {
        self.state.set(WayRoundState::None);
        self.direction.set(Vector::new(0.0, 0.0, 0.0));
        self.sharp_turn.set(false);
        self.in_atmosphere.set(false);
    }
}

#[derive(Clone, Copy, Default)]
pub struct PathfindManagerTimer {
    pub time: f32,
    pub period: f32,
}

impl PathfindManagerTimer {
    pub fn new() -> Self {
        Self {
            time: 0.0,
            period: 1.0,
        }
    }
    pub fn set(&mut self, period: f32) {
        self.period = period;
        self.time = GameRandom::next_single() * self.period;
    }
    pub fn update(&mut self, interval: f32) -> bool {
        self.time += interval;
        if self.time > self.period {
            self.time %= self.period;
            return true;
        }
        false
    }
}

pub struct PathfindManagerGoal {
    pub this: Weak<Self>,
    pub mode: Cell<SteeringMode>,
    pub object: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub nudge: Cell<Vector>,
    pub point: Cell<Vector>,
    pub throttle: Cell<f32>,
    pub kind: Cell<SteeringKind>,
}

impl PathfindManagerGoal {
    pub fn new() -> Rc<Self> {
        let object = Watcher::new(None);
        object.set_t(None);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            mode: Cell::new(SteeringMode::None),
            object,
            nudge: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            point: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            throttle: Cell::new(1.0),
            kind: Cell::new(SteeringKind::None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.object.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
}
