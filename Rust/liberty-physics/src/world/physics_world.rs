use std::cell::RefCell;
use std::rc::{Rc, Weak};
use std::sync::atomic::{AtomicI32, Ordering};

use liberty_engine::mathematics::{Quaternion, Vector};

use crate::collisions::{MinDistanceSettings, RayHit, RaySolverMinHash, SphereSolver};
use crate::simulation::{
    ContactSituation, Material, PhysicsEnvironment, RealObject, RealObjectTemplate, SurfaceManager,
};
use crate::utility::{FloatPoint, FloatQuaternion, MinHash, OptLink, PhysicsRandom, WeakLink};
use crate::world::{
    CollisionGroup, IPhysicsObjectUser, IPhysicsWorldUser, PhysicsBeamHit, PhysicsCollision,
    PhysicsObjectEvent, PhysicsRayHit, PhysicsWorldParameters,
};

thread_local! {
    static MATERIAL: RefCell<Option<Rc<Material>>> = const { RefCell::new(None) };
    static RAY_SOLVER: RefCell<Option<Rc<RaySolverMinHash>>> = const { RefCell::new(None) };
}

static WORLD_COUNT: AtomicI32 = AtomicI32::new(0);

pub struct PhysicsWorld {
    this: Weak<PhysicsWorld>,
    pub environment: OptLink<PhysicsEnvironment>,
    user: WeakLink<dyn IPhysicsWorldUser>,
    min_time_between_collisions: f64,
}

impl PhysicsWorld {
    fn new(user: &Rc<dyn IPhysicsWorldUser>, min_time_between_collisions: f64) -> Rc<PhysicsWorld> {
        Rc::new_cyclic(|this| PhysicsWorld {
            this: this.clone(),
            environment: OptLink::none(),
            user: WeakLink::new(user),
            min_time_between_collisions,
        })
    }

    pub fn rc(&self) -> Rc<PhysicsWorld> {
        self.this.upgrade().unwrap()
    }

    pub fn material() -> Option<Rc<Material>> {
        MATERIAL.with(|material| material.borrow().clone())
    }

    pub fn set_material(value: Option<Rc<Material>>) {
        MATERIAL.with(|material| *material.borrow_mut() = value);
    }

    fn ray_solver() -> Rc<RaySolverMinHash> {
        RAY_SOLVER.with(|solver| {
            solver
                .borrow_mut()
                .get_or_insert_with(|| {
                    RaySolverMinHash::new(vec![None; RaySolverMinHash::MAX_RAY_HITS as usize])
                })
                .clone()
        })
    }

    fn environment(&self) -> Rc<PhysicsEnvironment> {
        self.environment.require("The world was destroyed.")
    }

    pub fn random_seed() -> i32 {
        PhysicsRandom::get_seed()
    }

    pub fn set_random_seed(value: i32) {
        PhysicsRandom::set_seed(value);
    }

    pub fn object_changed(&self, real_object: &Rc<RealObject>, object_event: PhysicsObjectEvent) {
        self.user
            .get()
            .object_changed(real_object.client_data.get().as_ref(), object_event);
    }

    pub fn collided(&self, situation: &ContactSituation, time_since_last_collision: f32) {
        if time_since_last_collision as f64 <= self.min_time_between_collisions {
            return;
        }

        let mut collision = PhysicsCollision {
            first_user: situation.objects[0].get().unwrap().client_data.get(),
            second_user: situation.objects[1].get().unwrap().client_data.get(),
            ..Default::default()
        };
        if collision.first_user.is_some() && collision.second_user.is_some() {
            let mut edge = situation.compact_edges[0].get().unwrap();
            collision.first_part = edge
                .get_start_point(&edge.compact_ledge())
                .get_client_data();
            edge = situation.compact_edges[1].get().unwrap();
            collision.second_part = edge
                .get_start_point(&edge.compact_ledge())
                .get_client_data();
            collision.position = situation.contact_point_world_space.get().into();
            collision.normal = situation.surface_normal.get().into();
            collision.speed = situation.speed.get().into();
        }
        self.user.get().collided(&collision);
    }

    pub fn check_objects_for_collision_detection(
        &self,
        first_object: &Rc<RealObject>,
        second_object: &Rc<RealObject>,
    ) -> bool {
        if first_object.group.get() != CollisionGroup::NONE
            && first_object.group.get() == second_object.group.get()
        {
            return false;
        }
        self.user.get().can_collide(
            first_object.client_data.get().as_ref(),
            second_object.client_data.get().as_ref(),
        )
    }

    pub fn environment_will_be_deleted(&self) {
        self.environment.set(None);
    }

    pub fn create(
        parameters: &PhysicsWorldParameters,
        user: &Rc<dyn IPhysicsWorldUser>,
    ) -> Rc<PhysicsWorld> {
        if PhysicsWorld::material().is_none() {
            PhysicsWorld::set_material(Some(Material::new(
                parameters.friction as f32,
                parameters.elasticity as f32,
            )));
        }

        let world = PhysicsWorld::new(user, parameters.min_time_between_collisions);
        let environment = PhysicsEnvironment::new(&world);
        world.environment.set(Some(environment.clone()));
        MinDistanceSettings::instance()
            .max_spawned_min_distance_count
            .set(parameters.max_spawned_min_distances);
        environment.set_delta_psi_time(1.0f32 / parameters.simulation_rate);

        let range_manager = environment.range_manager.get();
        range_manager
            .look_ahead_time_world
            .set(parameters.look_ahead_world[0]);
        range_manager
            .look_ahead_radius_factor_world
            .set(parameters.look_ahead_world[1]);
        range_manager
            .look_ahead_min_distance_world
            .set(parameters.look_ahead_world[2]);
        range_manager
            .look_ahead_max_distance_world
            .set(parameters.look_ahead_world[3]);
        range_manager
            .look_ahead_min_seconds_world
            .set(parameters.look_ahead_world[4]);
        range_manager
            .look_ahead_time_intra
            .set(parameters.look_ahead_intra[0]);
        range_manager
            .look_ahead_radius_factor_intra
            .set(parameters.look_ahead_intra[1]);
        range_manager
            .look_ahead_min_distance_intra
            .set(parameters.look_ahead_intra[2]);
        range_manager
            .look_ahead_max_distance_intra
            .set(parameters.look_ahead_intra[3]);
        range_manager
            .look_ahead_min_seconds_intra
            .set(parameters.look_ahead_intra[4]);

        let mut gravity = FloatPoint::new(0.0f32, 0.0f32, 0.0f32);
        environment.set_gravity(&mut gravity);

        environment
            .anomaly_manager
            .max_velocity
            .set(parameters.max_velocity);
        environment
            .anomaly_manager
            .max_angular_velocity_per_psi
            .set(parameters.max_angular_velocity_per_psi);

        WORLD_COUNT.fetch_add(1, Ordering::Relaxed);
        world
    }

    pub fn dispose(&self) {
        self.environment().delete();
        if WORLD_COUNT.fetch_sub(1, Ordering::Relaxed) - 1 == 0 {
            PhysicsWorld::set_material(None);
        }
    }

    pub fn simulate(&self, delta_time: f32) {
        let environment = self.environment();
        environment
            .time_manager
            .simulate_variable_time_step(&environment, delta_time);
    }

    pub fn time(&self) -> f64 {
        self.environment().current_time.get().time() as f64
    }

    pub fn ray_hits(
        &self,
        start: &Vector,
        direction: &Vector,
        length: f32,
        hits: &mut [PhysicsRayHit],
    ) -> i32 {
        let solver = PhysicsWorld::start_ray(start, direction, length);
        solver.check_ray_against_all_objects_in_simulation(&self.environment());
        let mut result_hash = solver.result_min_hash.borrow_mut();
        PhysicsWorld::collect_ray_hits(&mut result_hash, hits)
    }

    pub fn beam_hit(
        &self,
        start: &Vector,
        direction: &Vector,
        length: f32,
        group: CollisionGroup,
    ) -> Option<PhysicsBeamHit> {
        let solver = PhysicsWorld::start_ray(start, direction, length);
        solver.check_ray_against_all_objects_in_simulation(&self.environment());
        if solver.result_min_hash.borrow().element_count <= 0 {
            return None;
        }

        loop {
            let ray_hit = solver.result_min_hash.borrow().find_min_element();
            let Some(ray_hit) = ray_hit else {
                break;
            };
            let hit_object = ray_hit.hit_real_object.get();
            if (group == CollisionGroup::NONE || hit_object.group.get() != group)
                && hit_object.client_data.is_some()
            {
                let distance = solver.result_min_hash.borrow().find_min_value();
                let mut hit = PhysicsBeamHit {
                    user: hit_object.client_data.get(),
                    part: match ray_hit.hit_compact_ledge.get() {
                        Some(ledge) => ledge.client_data() as u32,
                        None => 0,
                    },
                    distance,
                    ..Default::default()
                };

                let mut normal = FloatPoint::default();
                let cache = hit_object.get_cache_object();
                cache.transform_vector_to_world_coords(
                    &ray_hit.hit_surface_direction_object_space.get(),
                    &mut normal,
                );
                cache.remove_reference();
                hit.normal_world_space = normal.into();

                let mut point = FloatPoint::default();
                point.set_xyz(
                    start.x + direction.x * distance,
                    start.y + direction.y * distance,
                    start.z + direction.z * distance,
                );
                let mut speed = FloatPoint::default();
                hit_object
                    .physical_core
                    .get()
                    .get_surface_speed_world(&point, &mut speed);
                hit.surface_speed_world_space = speed.into();
                return Some(hit);
            }
            solver.result_min_hash.borrow_mut().remove_min();
        }
        None
    }

    pub fn get_objects_in_sphere(
        &self,
        center: &Vector,
        radius: f32,
        users: &mut [Option<Rc<dyn IPhysicsObjectUser>>],
    ) -> i32 {
        let mut solver = SphereSolver::new();
        solver.check_sphere_against_environment(
            &FloatPoint::from(center),
            radius,
            4,
            &self.environment(),
        );
        let mut count = 0;
        let mut object_index = 0;
        while object_index < solver.intruding_objects.len() && count < users.len() {
            let user = solver.intruding_objects[object_index].client_data.get();
            if user.is_some() {
                users[count] = user;
                count += 1;
            }
            object_index += 1;
        }
        count as i32
    }

    pub fn create_ball(
        &self,
        radius: f32,
        object_template: &RealObjectTemplate,
        position: &Vector,
        orientation: &Quaternion,
    ) -> Rc<RealObject> {
        let physics_position = FloatPoint::from(position);
        let rotation = FloatQuaternion::from(orientation);
        self.environment()
            .create_ball(radius, object_template, &rotation, &physics_position)
    }

    pub fn create_polygon(
        &self,
        surface_manager: &Rc<dyn SurfaceManager>,
        object_template: &RealObjectTemplate,
        position: &Vector,
        orientation: &Quaternion,
    ) -> Rc<RealObject> {
        let physics_position = FloatPoint::from(position);
        let rotation = FloatQuaternion::from(orientation);
        self.environment().create_polygon(
            surface_manager.clone(),
            object_template,
            &rotation,
            &physics_position,
        )
    }

    pub fn start_ray(start: &Vector, direction: &Vector, length: f32) -> Rc<RaySolverMinHash> {
        let ray_solver = PhysicsWorld::ray_solver();
        ray_solver.reset(
            &FloatPoint::from(start),
            &FloatPoint::from(direction),
            length,
        );
        ray_solver
    }

    pub fn collect_ray_hits(
        result_hash: &mut MinHash<Rc<RayHit>>,
        hits: &mut [PhysicsRayHit],
    ) -> i32 {
        let mut count = 0;
        loop {
            let Some(hit) = result_hash.find_min_element() else {
                break;
            };
            if count >= hits.len() {
                break;
            }
            let user = hit.hit_real_object.get().client_data.get();
            if user.is_some() {
                let output = &mut hits[count];
                count += 1;
                *output = PhysicsRayHit::default();
                output.user = user;
                output.distance = hit.hit_distance.get();
                output.normal_object_space = hit.hit_surface_direction_object_space.get().into();
                output.part = match hit.hit_compact_ledge.get() {
                    Some(ledge) => ledge.client_data() as u32,
                    None => 0,
                };
            }
            result_hash.remove(&hit);
        }
        count as i32
    }
}
