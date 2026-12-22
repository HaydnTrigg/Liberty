use crate::common::Beam;
use crate::common::GameMode;
use crate::common::GameObject;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCollisionEvent;
use crate::common::PhysicsSystemRayHit;
use crate::common::SystemId;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::IPhysicsObjectUser;
use liberty_physics::world::IPhysicsWorldUser;
use liberty_physics::world::PhysicsBody;
use liberty_physics::world::PhysicsBodyParameters;
use liberty_physics::world::PhysicsCollision;
use liberty_physics::world::PhysicsObjectEvent;
use liberty_physics::world::PhysicsRayHit;
use liberty_physics::world::PhysicsWorld;
use liberty_physics::world::PhysicsWorldParameters;
use std::cell::Cell;
use std::cell::OnceCell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub struct StarSystemPhysics {
    pub this: Weak<Self>,
    pub system_id: SystemId,
    pub world: OnceCell<Rc<PhysicsWorld>>,
    pub collisions: RefCell<Vec<Rc<PhysicsSystemCollisionEvent>>>,
    pub moving_objects: RefCell<BTreeMap<i64, Rc<dyn GameObject>>>,
    pub startup_count: Cell<i32>,
    pub unstepped_time: Cell<f64>,
    ray_hits: RefCell<Vec<PhysicsRayHit>>,
}

impl StarSystemPhysics {
    pub const MAX_TIME_STEP: f64 = 0.0999;
    pub const MIN_TIME_STEP: f64 = 0.0051;
    pub fn new(system_id: SystemId) -> Rc<Self> {
        let system = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system_id,
            world: OnceCell::new(),
            collisions: RefCell::new(Vec::new()),
            moving_objects: RefCell::new(BTreeMap::new()),
            startup_count: Cell::new(0),
            unstepped_time: Cell::new(0.0),
            ray_hits: RefCell::new(Vec::new()),
        });

        let mut world_parameters = PhysicsWorldParameters {
            simulation_rate: PhysicsSystem::physical_simulation_rate(),
            max_spawned_min_distances: PhysicsSystem::max_spawned_min_distance_count(),
            max_velocity: PhysicsSystem::anomaly_limits_max_velocity(),
            max_angular_velocity_per_psi:
                PhysicsSystem::anomaly_limits_max_angular_velocity_per_psi(),
            friction: PhysicsSystem::material_friction(),
            elasticity: PhysicsSystem::material_elasticity(),
            min_time_between_collisions: PhysicsSystem::min_time_between_collisions(),
            ..Default::default()
        };
        world_parameters.look_ahead_world[0] = PhysicsSystem::range_manager_look_ahead_time_world();
        world_parameters.look_ahead_world[1] =
            PhysicsSystem::range_manager_look_ahead_max_radius_world();
        world_parameters.look_ahead_world[2] =
            PhysicsSystem::range_manager_look_ahead_min_distance_world();
        world_parameters.look_ahead_world[3] =
            PhysicsSystem::range_manager_look_ahead_max_distance_world();
        world_parameters.look_ahead_world[4] =
            PhysicsSystem::range_manager_look_ahead_min_seconds_world();
        world_parameters.look_ahead_intra[0] = PhysicsSystem::range_manager_look_ahead_time_intra();
        world_parameters.look_ahead_intra[1] =
            PhysicsSystem::range_manager_look_ahead_max_radius_intra();
        world_parameters.look_ahead_intra[2] =
            PhysicsSystem::range_manager_look_ahead_min_distance_intra();
        world_parameters.look_ahead_intra[3] =
            PhysicsSystem::range_manager_look_ahead_max_distance_intra();
        world_parameters.look_ahead_intra[4] =
            PhysicsSystem::range_manager_look_ahead_min_seconds_intra();
        let user: Rc<dyn IPhysicsWorldUser> = system.clone();
        let _ = system
            .world
            .set(PhysicsWorld::create(&world_parameters, &user));
        system
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn world(&self) -> Rc<PhysicsWorld> {
        self.world
            .get()
            .expect("The star system has no physics world.")
            .clone()
    }
    pub fn update_object(object: &Rc<dyn GameObject>) {
        let (position, rotation) = object.required_physical().get_transform();
        object.set_position(position);
        object.set_orientation(Matrix3::from_quaternion(rotation));
        let instance = object.engine_object_base().instance.borrow().clone();
        if let Some(instance) = instance {
            let (radius, center) = instance.get_bounding_sphere(false);
            instance.set_bounding_sphere(radius, center, false);
            PhysicsSystem::update_joints(Some(&instance), Some(object));
        }
        if let Some(simple) = object.as_simple_object() {
            simple.cache_physical_properties();
        }
    }
    pub fn create_polygon(
        &self,
        object: &Rc<dyn GameObject>,
        body_parameters: PhysicsBodyParameters,
    ) {
        let position = object.get_position();
        let rotation = Quaternion::from_matrix(object.get_orientation());
        let multipart = object
            .game_object_base()
            .multipart
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The object has no physics shape."));
        let user: Rc<dyn IPhysicsObjectUser> = object.clone();
        let physical = PhysicsBody::create_polygon(
            &self.world(),
            &multipart,
            &body_parameters,
            &position,
            &rotation,
            Some(&user),
        );
        *object.game_object_base().physical.borrow_mut() = Some(physical);
        object.game_object_base().system.set(self.system_id);
    }
    pub fn create_ball(
        &self,
        position: Vector,
        orientation: Matrix3,
        radius: f32,
        body_parameters: PhysicsBodyParameters,
        object: Option<&Rc<dyn GameObject>>,
    ) -> Rc<PhysicsBody> {
        let ball_position = position;
        let rotation = Quaternion::from_matrix(orientation);
        let user: Option<Rc<dyn IPhysicsObjectUser>> = object.map(|object| {
            let user: Rc<dyn IPhysicsObjectUser> = object.clone();
            user
        });
        PhysicsBody::create_ball(
            &self.world(),
            radius,
            &body_parameters,
            &ball_position,
            &rotation,
            user.as_ref(),
        )
    }
    fn update_moving_objects(&self) {
        let objects: Vec<Rc<dyn GameObject>> =
            self.moving_objects.borrow().values().cloned().collect();
        for object in objects.iter() {
            Self::update_object(object);
        }
    }
    pub fn update(&self, delta: f32) {
        self.collisions.borrow_mut().clear();
        let world = self.world();
        if !GameMode::is_single_player() {
            self.unstepped_time
                .set(self.unstepped_time.get() + delta as f64);
            if self.unstepped_time.get() > Self::MIN_TIME_STEP {
                while self.unstepped_time.get() > Self::MAX_TIME_STEP {
                    world.simulate(Self::MAX_TIME_STEP as f32);
                    self.unstepped_time
                        .set(self.unstepped_time.get() - Self::MAX_TIME_STEP);
                    self.update_moving_objects();
                }
                if self.unstepped_time.get() > 1e-5f32 as f64 {
                    world.simulate(self.unstepped_time.get() as f32);
                }
                self.unstepped_time.set(0.0);
            }
        } else {
            let mut delta = delta;
            if delta as f64 > Self::MAX_TIME_STEP {
                delta = Self::MAX_TIME_STEP as f32;
            }
            world.simulate(delta);
        }

        self.update_moving_objects();
    }
    pub fn generate_collisions(&self, beam: Rc<Beam>, direction: Vector, length: f32) {
        let mut length = length;
        let group = beam.collision_group.get();
        let mut start = beam.get_last_position();
        if PhysicsSystem::bullet_length_fudge() * 0.5 < length {
            length += PhysicsSystem::bullet_length_fudge();
            start -= direction * PhysicsSystem::bullet_length_fudge() * 0.5;
        }

        let ray_start = start;
        let ray_direction = direction;
        let Some(hit) = self
            .world()
            .beam_hit(&ray_start, &ray_direction, length, group)
        else {
            return;
        };

        let collision = PhysicsSystemCollisionEvent::new();
        *collision.object_a.borrow_mut() = hit
            .user
            .as_ref()
            .map(|user| PhysicsSystem::require_game_object(Some(user)));
        collision.part_a.set(hit.part);
        let beam_object: Rc<dyn GameObject> = beam.clone();
        *collision.object_b.borrow_mut() = Some(beam_object);
        collision.part_b.set(0);
        beam.set_position(start + direction * hit.distance);
        collision.position.set(beam.get_position());
        collision.normal.set(hit.normal_world_space);
        collision
            .impulse
            .set(beam.get_velocity() - hit.surface_speed_world_space);
        self.collisions.borrow_mut().push(collision);
    }
    pub fn find_ray_collisions(
        &self,
        ray_start: Vector,
        ray_end: Vector,
        hits: &[Rc<PhysicsSystemRayHit>],
    ) -> i32 {
        let max_hits = hits.len();
        let mut unit_direction = ray_end - ray_start;
        let length = unit_direction.magnitude();
        unit_direction /= length;

        let mut ray_hits = std::mem::take(&mut *self.ray_hits.borrow_mut());
        if ray_hits.len() < max_hits {
            ray_hits = vec![PhysicsRayHit::default(); max_hits];
        }
        let start = ray_start;
        let direction = unit_direction;
        let count = self
            .world()
            .ray_hits(&start, &direction, length, &mut ray_hits[..max_hits]);
        for hit_index in 0..count as usize {
            let object = PhysicsSystem::require_game_object(ray_hits[hit_index].user.as_ref());
            *hits[hit_index].object.borrow_mut() = Some(object.clone());
            hits[hit_index]
                .position
                .set(ray_start + unit_direction * ray_hits[hit_index].distance);
            hits[hit_index]
                .normal
                .set(object.get_orientation() * ray_hits[hit_index].normal_object_space);
            hits[hit_index].part.set(ray_hits[hit_index].part);
        }
        for hit in ray_hits[..max_hits].iter_mut() {
            *hit = PhysicsRayHit::default();
        }
        *self.ray_hits.borrow_mut() = ray_hits;
        count
    }
    pub fn find_sphere_collisions(
        &self,
        center: Vector,
        radius: f32,
        objects: &mut [Option<Rc<dyn GameObject>>],
    ) -> i32 {
        let max_objects = objects.len();
        let mut users: Vec<Option<Rc<dyn IPhysicsObjectUser>>> = vec![None; max_objects];
        let sphere_center = center;
        let count = self
            .world()
            .get_objects_in_sphere(&sphere_center, radius, &mut users);
        for object_index in 0..count as usize {
            objects[object_index] = users[object_index]
                .as_ref()
                .map(|user| PhysicsSystem::require_game_object(Some(user)));
        }
        count
    }
}

impl IPhysicsWorldUser for StarSystemPhysics {
    fn can_collide(
        &self,
        first: Option<&Rc<dyn IPhysicsObjectUser>>,
        second: Option<&Rc<dyn IPhysicsObjectUser>>,
    ) -> bool {
        let filter = PhysicsSystem::with_collision_filter(|cell| cell.borrow().clone());
        match filter {
            None => true,
            Some(filter) => {
                let first = first.map(|user| PhysicsSystem::require_game_object(Some(user)));
                let second = second.map(|user| PhysicsSystem::require_game_object(Some(user)));
                filter(first.as_ref(), second.as_ref())
            }
        }
    }
    fn object_changed(
        &self,
        user: Option<&Rc<dyn IPhysicsObjectUser>>,
        object_event: PhysicsObjectEvent,
    ) {
        let object = user.map(|user| PhysicsSystem::require_game_object(Some(user)));
        match object_event {
            PhysicsObjectEvent::Revived => {
                if let Some(object) = object {
                    let key = object.game_object_base().creation_order;
                    self.moving_objects
                        .borrow_mut()
                        .entry(key)
                        .or_insert(object);
                }
            }
            PhysicsObjectEvent::Frozen | PhysicsObjectEvent::Deleted => {
                if let Some(object) = object {
                    let key = object.game_object_base().creation_order;
                    self.moving_objects.borrow_mut().remove(&key);
                }
            }
        }
    }
    fn collided(&self, physics_collision: &PhysicsCollision) {
        let collision = PhysicsSystemCollisionEvent::new();
        *collision.object_a.borrow_mut() = physics_collision
            .first_user
            .as_ref()
            .map(|user| PhysicsSystem::require_game_object(Some(user)));
        *collision.object_b.borrow_mut() = physics_collision
            .second_user
            .as_ref()
            .map(|user| PhysicsSystem::require_game_object(Some(user)));
        let object_a = collision.object_a.borrow().clone();
        let object_b = collision.object_b.borrow().clone();
        if object_a.is_some() && object_b.is_some() {
            collision.part_a.set(physics_collision.first_part);
            collision.part_b.set(physics_collision.second_part);
            collision.position.set(physics_collision.position);
            collision.normal.set(physics_collision.normal);
            collision.impulse.set(physics_collision.speed);
            self.collisions.borrow_mut().push(collision);
        }
        if let Some(first) = object_a.as_ref().and_then(|object| object.as_projectile()) {
            first.required_physical().disable_simulation();
            first.enable_collisions(false);
        }
        if let Some(second) = object_b.as_ref().and_then(|object| object.as_projectile()) {
            second.required_physical().disable_simulation();
            second.enable_collisions(false);
        }
    }
}
