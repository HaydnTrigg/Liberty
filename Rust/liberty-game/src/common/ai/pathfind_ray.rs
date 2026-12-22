use crate::arrays::Arrays;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemRayHit;
use crate::common::SimpleObjectBase;
use crate::common::SpaceObject;
use crate::common::SystemId;
use crate::common::ai::BehaviorManager;
use crate::game_random::GameRandom;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PathfindRay {
    pub this: Weak<Self>,
    hits: Vec<Rc<PhysicsSystemRayHit>>,
    first_hit: Vec<Rc<PhysicsSystemRayHit>>,
    pub manager: Option<Weak<BehaviorManager>>,
    pub system: Cell<SystemId>,
    pub nose_distance: f32,
    pub width: f32,
    pub spin_time: Cell<f32>,
    pub hit_memory: Rc<PathfindRayMemory>,
    pub blockage: Rc<PathfindRayBlocker>,
}

impl PathfindRay {
    pub const RAY_LENGTH: f32 = 900.0;
    pub const RANGE_PER_LENGTH: f32 = 50.0;
    pub const MAX_RANGE: f32 = 750.0;
    pub const SPIN_RATE: f32 = 6.89;
    pub const AVOIDANCE_HOLD_TIME: f32 = 1.0;
    pub const TURN_PER_COSINE: f32 = 0.2;
    pub const DESTINATION_TURN_PER_COSINE: f32 = 2.0;
    pub fn new(manager: Weak<BehaviorManager>, ship: &Rc<dyn SpaceObject>) -> Rc<Self> {
        let hits = Arrays::new_make(8, &mut PhysicsSystemRayHit::new);
        let first_hit = Arrays::new_make(1, &mut PhysicsSystemRayHit::new);
        let mut low_corner = Vector::default();
        let mut high_corner = Vector::default();
        ship.get_archetype_extents(&mut low_corner, &mut high_corner);
        let nose_distance = -low_corner.z;
        let width_x = (high_corner.x - low_corner.x).abs();
        let width_y = (high_corner.y - low_corner.y).abs();
        let width = if width_x < width_y { width_y } else { width_x };
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            hits,
            first_hit,
            manager: Some(manager),
            system: Cell::new(SystemId::default()),
            nose_distance,
            width,
            spin_time: Cell::new(0.0),
            hit_memory: PathfindRayMemory::new(),
            blockage: PathfindRayBlocker::new(),
        })
    }
    fn manager(&self) -> Rc<BehaviorManager> {
        self.manager
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The behavior manager is gone.")
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_blocked(&self) -> bool {
        self.blockage.avoiding.get() || self.blockage.blocked.get()
    }
    pub fn update(&self, delta_time: f32) {
        let manager = self.manager();
        let ship = manager.required_owner();
        let blockage = &self.blockage;

        self.hit_memory.update(delta_time);
        self.spin_time.set(self.spin_time.get() + delta_time);
        blockage
            .hold_time
            .set(blockage.hold_time.get() - delta_time);
        if blockage.hold_time.get() < 0.0 {
            blockage.hold_time.set(0.0);
        }

        let system = self.system.get();
        if system == SystemId::none() {
            blockage.reset();
            return;
        }

        let speed = FastMath::length(ship.get_velocity());
        if speed < 1.0 {
            blockage.reset();
            return;
        }

        let angle = (PathfindRay::SPIN_RATE * self.spin_time.get()) % (2.0 * MathConstants::PI);
        let transform = ship.get_transform();
        let heading = -transform.orientation.get_k();
        let origin = transform.translation + heading * self.nose_distance;
        let orientation = transform.orientation;

        let mut range = PathfindRay::RANGE_PER_LENGTH * self.nose_distance;
        if range == 0.0 {
            blockage.reset();
            return;
        }
        if range > PathfindRay::MAX_RANGE {
            range = PathfindRay::MAX_RANGE;
        }

        let spread = PathfindRay::RAY_LENGTH / range * self.width;
        let ray_end = origin
            + orientation
                * Vector::new(
                    angle.cos() * spread,
                    spread * angle.sin(),
                    -PathfindRay::RAY_LENGTH,
                );
        let hits = &self.hits;
        let hit_count = PhysicsSystem::find_ray_collisions(system, origin, ray_end, hits);
        let mut own_type = ObjectType::None;
        ship.query_object_type(&mut own_type);

        let destination = manager.pathfind_manager.goal_position.get();
        let has_destination = destination.magnitude_squared() > 1.0;
        let mut in_range = false;
        blockage.blocked.set(false);
        for hit in &hits[..hit_count as usize] {
            let hit_object = hit.object.borrow().clone();
            let simple = SimpleObjectBase::cast(hit_object.as_ref());
            let Some(simple) = simple else {
                continue;
            };
            let simple_type = simple.simple_object_base().r#type.get();
            if (simple_type == ObjectType::Satellite
                || simple_type == ObjectType::JumpGate
                || simple_type == ObjectType::Station
                || simple_type == ObjectType::NonTargetable
                || simple_type == ObjectType::MissionSatellite
                || simple_type == ObjectType::Capital)
                && simple_type != own_type
            {
                let distance = FastMath::length(hit.position.get() - origin);

                if has_destination && FastMath::length(destination - origin) < distance {
                    blockage.reset();
                    return;
                }
                blockage.blocked.set(true);
                blockage.obstacle.set(simple.get_id());
                if distance < range {
                    in_range = true;
                    blockage.hit_position.set(hit.position.get());
                }
            }
        }

        if !in_range {
            if blockage.hold_time.get() <= 0.0
                && has_destination
                && PhysicsSystem::find_ray_collisions(system, origin, destination, &self.first_hit)
                    > 0
            {
                let forward = -orientation.get_k();
                let mut to_destination = destination - origin;
                to_destination.normalize();
                let cosine = Vector::dot(to_destination, forward);
                let mut direction = to_destination;
                if cosine.abs() <= 0.98 {
                    direction = Matrix3::from_quaternion(PathfindRay::get_rotation(
                        Vector::cross(forward, to_destination),
                        (1.0 - cosine) * PathfindRay::DESTINATION_TURN_PER_COSINE,
                    )) * forward;
                }
                blockage.direction.set(direction);
                blockage.point.set(direction * 1000.0 + origin);
                return;
            }
            blockage.avoiding.set(false);
            return;
        }

        blockage.avoiding.set(true);
        let probe_spread = range * 0.5;
        for _probe in 0..3 {
            let probe_radius = probe_spread * GameRandom::next_single();
            let probe_angle = GameRandom::next_single() * (2.0 * MathConstants::PI);
            let point = orientation
                * Vector::new(
                    probe_angle.cos() * probe_radius,
                    probe_angle.sin() * probe_radius,
                    -range,
                )
                + origin;
            let probe_hits = &self.first_hit;
            if PhysicsSystem::find_ray_collisions(system, origin, point, probe_hits) > 0 {
                let slot = self.hit_memory.claim_hit();
                slot.position.set(probe_hits[0].position.get());
                slot.normal.set(probe_hits[0].normal.get());
                slot.seconds_left.set(1.0);
            }
        }

        let mut away = Vector::default();
        if !self.hit_memory.get_direction(transform, &mut away) {
            blockage.reset();
            return;
        }

        blockage.direction.set(away);
        blockage.hold_time.set(PathfindRay::AVOIDANCE_HOLD_TIME);
        if speed > 1.0 {
            blockage
                .speed_ratio
                .set(FastMath::length(blockage.hit_position.get() - origin) / speed);
        } else {
            blockage.speed_ratio.set(0.0);
        }

        let away_cosine = Vector::dot(heading, blockage.direction.get());
        let mut steering = heading;
        if away_cosine.abs() <= 0.999 {
            let mut turn = (1.0 - away_cosine) * PathfindRay::TURN_PER_COSINE;
            if away_cosine > 0.0 {
                turn = 0.0;
            }
            steering = Matrix3::from_quaternion(PathfindRay::get_rotation(
                Vector::cross(heading, blockage.direction.get()),
                turn,
            )) * heading;
        }
        blockage.direction.set(steering);
        blockage.point.set(steering * range * 10.0 + origin);
    }
    pub fn get_throttle(&self) -> f32 {
        let blockage = &self.blockage;
        if blockage.avoiding.get() && self.manager().owner.get().is_some() {
            if blockage.speed_ratio.get() > 5.0 {
                return 0.8;
            }
            if blockage.speed_ratio.get() < 1.0 {
                return 0.4;
            }
            let ramp = (blockage.speed_ratio.get() - 1.0) * 0.25;
            return ramp * ramp * 0.4 + 0.4;
        }
        1.0
    }
    pub fn get_direction(&self, direction: &mut Vector, obstacle: &mut ObjectId) -> bool {
        if self.blockage.avoiding.get() {
            *direction = self.blockage.direction.get();
            *obstacle = self.blockage.obstacle.get();
            return true;
        }
        false
    }
    pub fn get_point(&self, point: &mut Vector, obstacle: &mut ObjectId) -> bool {
        if self.blockage.avoiding.get() {
            *point = self.blockage.point.get();
            *obstacle = self.blockage.obstacle.get();
            return true;
        }
        false
    }
    pub fn get_rotation(axis: Vector, angle: f32) -> Quaternion {
        let mut rotation = Quaternion::default();
        let half_angle = angle * 0.5;
        rotation.w = half_angle.cos();
        let vector_part = axis * (half_angle.sin() / axis.magnitude());
        rotation.x = vector_part.x;
        rotation.y = vector_part.y;
        rotation.z = vector_part.z;
        rotation
    }
}

#[derive(Default)]
pub struct PathfindRayHit {
    pub this: Weak<Self>,
    pub seconds_left: Cell<f32>,
    pub position: Cell<Vector>,
    pub normal: Cell<Vector>,
}

impl PathfindRayHit {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            seconds_left: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            normal: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct PathfindRayMemory {
    pub this: Weak<Self>,
    pub hits: Vec<Rc<PathfindRayHit>>,
    pub search_start: Cell<i32>,
}

impl PathfindRayMemory {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            hits: Arrays::new_make(25, &mut PathfindRayHit::new),
            search_start: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_direction(&self, transform: Transform, direction: &mut Vector) -> bool {
        let mut sum = Vector::new(0.0, 0.0, 0.0);
        let mut count = 0i32;
        for hit in self.hits.iter().take(25) {
            if hit.seconds_left.get() > 0.0 {
                let mut away = transform.translation - hit.position.get();
                away.normalize();
                sum += away + away + hit.normal.get();
                count += 1;
            }
        }
        if count > 0 {
            *direction = sum / count as f32;
            if direction.magnitude_squared() > 0.00001 {
                *direction /= direction.magnitude();
            }
            return true;
        }
        false
    }
    pub fn update(&self, delta_time: f32) {
        for hit in self.hits.iter().take(25) {
            if hit.seconds_left.get() > 0.0 {
                hit.seconds_left.set(hit.seconds_left.get() - delta_time);
                if hit.seconds_left.get() < 0.0 {
                    hit.seconds_left.set(0.0);
                }
            }
        }
    }
    pub fn claim_hit(&self) -> Rc<PathfindRayHit> {
        let mut shortest_life = 1e+08f32;
        let mut soonest_index = -1i32;
        for step in 0..25 {
            let index = (self.search_start.get() + step) % 25;
            let hit = &self.hits[index as usize];
            if hit.seconds_left.get() <= 0.0 {
                self.search_start.set(index);
                return hit.clone();
            }
            if shortest_life > hit.seconds_left.get() {
                soonest_index = index;
                shortest_life = hit.seconds_left.get();
            }
        }
        self.hits[soonest_index as usize].clone()
    }
}

#[derive(Default)]
pub struct PathfindRayBlocker {
    pub this: Weak<Self>,
    pub avoiding: Cell<bool>,
    pub hit_position: Cell<Vector>,
    pub obstacle: Cell<ObjectId>,
    pub direction: Cell<Vector>,
    pub point: Cell<Vector>,
    pub blocked: Cell<bool>,
    pub hold_time: Cell<f32>,
    pub speed_ratio: Cell<f32>,
}

impl PathfindRayBlocker {
    pub fn new() -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            avoiding: Cell::new(false),
            hit_position: Cell::new(Vector::default()),
            obstacle: Cell::new(ObjectId::default()),
            direction: Cell::new(Vector::default()),
            point: Cell::new(Vector::default()),
            blocked: Cell::new(false),
            hold_time: Cell::new(0.0),
            speed_ratio: Cell::new(0.0),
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
        self.avoiding.set(false);
        self.blocked.set(false);
        self.obstacle.set(ObjectId::none());
        self.speed_ratio.set(0.0);
        self.hold_time.set(0.0);
    }
}
