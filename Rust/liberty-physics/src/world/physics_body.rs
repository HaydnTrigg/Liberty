use std::rc::{Rc, Weak};

use crate::simulation::{
    MovementTypeExtensions, ObjectAttacher, ObjectType, RealObject, RealObjectTemplate,
    SurfaceManager,
};
use crate::world::{
    CollisionGroup, IPhysicsGolemUser, IPhysicsObjectUser, PhysicsBodyParameters, PhysicsBodyState,
    PhysicsGolem, PhysicsGolemParameters, PhysicsRayHit, PhysicsShape, PhysicsWorld,
};
use glam::{Affine3, Quat, Vec3};

pub struct PhysicsBody {
    this: Weak<PhysicsBody>,
    pub real_object: Rc<RealObject>,
}

impl PhysicsBody {
    fn new(real_object: Rc<RealObject>) -> Rc<PhysicsBody> {
        Rc::new_cyclic(|this| PhysicsBody {
            this: this.clone(),
            real_object,
        })
    }

    pub fn rc(&self) -> Rc<PhysicsBody> {
        self.this.upgrade().unwrap()
    }

    pub fn create_polygon(
        world: &Rc<PhysicsWorld>,
        shape: &Rc<PhysicsShape>,
        parameters: &PhysicsBodyParameters,
        position: &Vec3,
        orientation: &Quat,
        user: Option<&Rc<dyn IPhysicsObjectUser>>,
    ) -> Rc<PhysicsBody> {
        let object_template = RealObjectTemplate::new_parameters(parameters);
        let surface_manager: Rc<dyn SurfaceManager> = shape.surface_manager.clone();
        let polygon =
            world.create_polygon(&surface_manager, &object_template, position, orientation);
        polygon.client_data.set(user.cloned());
        PhysicsBody::new(polygon)
    }

    pub fn create_ball(
        world: &Rc<PhysicsWorld>,
        radius: f32,
        parameters: &PhysicsBodyParameters,
        position: &Vec3,
        orientation: &Quat,
        user: Option<&Rc<dyn IPhysicsObjectUser>>,
    ) -> Rc<PhysicsBody> {
        let ball = world.create_ball(
            radius,
            &RealObjectTemplate::new_parameters(parameters),
            position,
            orientation,
        );
        ball.client_data.set(user.cloned());
        PhysicsBody::new(ball)
    }

    pub fn dispose(&self) {
        self.real_object.delete_silently();
    }

    pub fn add_golem(
        &self,
        parameters: &PhysicsGolemParameters,
        user: Option<&Rc<dyn IPhysicsGolemUser>>,
    ) -> Rc<PhysicsGolem> {
        PhysicsGolem::new(self, parameters, user)
    }

    pub fn get_transform(&self) -> (Vec3, Quat) {
        let mut rotation = Quat::default();
        let mut point = Vec3::default();
        self.real_object
            .get_world_from_object_rotation_at(&mut rotation, &mut point);
        (point, rotation)
    }

    pub fn beam(&self, position: &Vec3, orientation: &Quat, optimize: bool) {
        self.real_object
            .beam_object_to_new_position(orientation, position, optimize);
    }

    pub fn mass(&self) -> f32 {
        self.real_object.physical_core.get().mass()
    }

    pub fn set_mass(&self, value: f32) {
        let mut inertia = self.real_object.physical_core.get().rotation_inertia.get();
        inertia.w = value;
        self.real_object.change_mass(value);
        self.real_object
            .physical_core
            .get()
            .set_rotation_inertia(inertia);
    }

    pub fn inertia(&self) -> Vec3 {
        self.real_object
            .physical_core
            .get()
            .rotation_inertia
            .get()
            .truncate()
    }

    pub fn set_inertia(&self, value: Vec3) {
        let inertia_with_mass = value.extend(self.real_object.physical_core.get().mass());
        self.real_object
            .physical_core
            .get()
            .set_rotation_inertia(inertia_with_mass);
    }

    pub fn get_damping(&self) -> (f32, Vec3) {
        let core = self.real_object.physical_core.get();
        let linear = core.speed_damp_factor.get();
        let angular = core.rotation_speed_damp_factor.get();
        (linear, angular)
    }

    pub fn set_damping(&self, linear: f32, angular: &Vec3) {
        let core = self.real_object.physical_core.get();
        core.speed_damp_factor.set(linear);
        core.rotation_speed_damp_factor.set(*angular);
    }

    pub fn group(&self) -> CollisionGroup {
        self.real_object.group.get()
    }

    pub fn set_group(&self, value: CollisionGroup) {
        self.real_object.group.set(value);
        self.real_object.recheck_collision_filter();
    }

    pub fn geometry_radius(&self) -> f32 {
        self.real_object.get_geometric_radius()
    }

    pub fn own_radius(&self, shape: Option<&Rc<PhysicsShape>>) -> Option<f32> {
        let real_object = &self.real_object;
        if real_object.controller_phantom.is_some() {
            return None;
        }

        let mut geometry_radius = 0.0f32;
        let mut radius_deviation = 0.0f32;
        match real_object.object_type.get() {
            ObjectType::Polygon => {
                let mut center = Vec3::default();
                debug_assert!(shape.is_some());
                let shape = shape.unwrap();
                shape.surface_manager.get_mass_center(&mut center);
                shape
                    .surface_manager
                    .get_radius_and_radius_deviation_to_given_center(
                        &center,
                        &mut geometry_radius,
                        &mut radius_deviation,
                    );
            }
            ObjectType::Ball => {
                geometry_radius = real_object.shift_core_from_object.get().length();
            }
            _ => unreachable!(),
        }

        Some(geometry_radius + real_object.extra_radius.get())
    }

    pub fn ray_hits(
        &self,
        start: &Vec3,
        direction: &Vec3,
        length: f32,
        hits: &mut [PhysicsRayHit],
    ) -> i32 {
        let solver = PhysicsWorld::start_ray(start, direction, length);
        solver.check_ray_against_object(&self.real_object);
        let mut result_hash = solver.result_min_hash.borrow_mut();
        PhysicsWorld::collect_ray_hits(&mut result_hash, hits)
    }

    pub fn center_of_mass(&self, shape: Option<&Rc<PhysicsShape>>) -> Vec3 {
        let mut world_from_object = Affine3::default();
        self.real_object
            .get_world_from_object_at(&mut world_from_object);

        if let Some(shape) = shape {
            let mut center_object_space = Vec3::default();
            shape
                .surface_manager
                .get_mass_center(&mut center_object_space);
            world_from_object.transform_point3(center_object_space)
        } else {
            world_from_object.translation
        }
    }

    pub fn core_position(&self) -> Vec3 {
        let mut world_from_object = Affine3::default();
        self.real_object
            .get_world_from_object_at(&mut world_from_object);
        world_from_object.transform_point3(-self.real_object.shift_core_from_object.get())
    }

    pub fn velocity(&self) -> Vec3 {
        self.real_object.physical_core.get().speed.get()
    }

    pub fn rotation_speed_core_space(&self) -> Vec3 {
        self.real_object.physical_core.get().rotation_speed.get()
    }

    pub fn add_core_velocity(&self, velocity: &Vec3) {
        let core = self.real_object.physical_core.get();
        core.speed.set(core.speed.get() + *velocity);
    }

    pub fn add_velocity(&self, velocity: &Vec3) {
        self.real_object.async_add_speed_object_world(velocity);
    }

    pub fn add_rotation_speed_core_space(&self, speed: &Vec3) {
        self.real_object.async_add_rotation_speed_object_core(speed);
    }

    pub fn push_at_point(&self, impulse: &Vec3, point: &Vec3) {
        self.real_object.async_push_object_world(point, impulse);
    }

    pub fn center_push(&self, impulse: &Vec3, factor: f32) {
        self.real_object
            .physical_core
            .get()
            .async_center_push_core_multiple_world(impulse, factor);
    }

    pub fn rotation_push(&self, impulse: &Vec3, factor: f32, core_space: bool) {
        if core_space {
            self.real_object
                .physical_core
                .get()
                .async_rotation_push_core_multiple_core(impulse, factor);
        } else {
            self.real_object
                .physical_core
                .get()
                .async_rotation_push_core_multiple_world(impulse, factor);
        }
    }

    pub fn ensure_in_simulation(&self) {
        self.real_object.ensure_in_simulation();
    }

    pub fn disable_simulation(&self) {
        self.real_object.disable_simulation();
    }

    pub fn attach(&self, child: &PhysicsBody, distance: f32, copy_group: bool) {
        if copy_group {
            child.real_object.group.set(self.real_object.group.get());
        }
        ObjectAttacher::attach_object(&self.real_object, &child.real_object, distance);
    }

    pub fn detach(&self, parameters: &PhysicsBodyParameters) {
        let real_object = &self.real_object;
        let mut object_template = RealObjectTemplate::new_parameters(parameters);
        if real_object.object_type.get() == ObjectType::Ball {
            object_template.extra_radius = real_object.extra_radius.get();
        }
        ObjectAttacher::detach_object(real_object, &object_template);
    }

    pub fn reposition_attached(&self, position: &Vec3, orientation: &Quat) {
        ObjectAttacher::reposition_object_in_parent_space(
            None,
            &self.real_object,
            orientation,
            position,
        );
    }

    pub fn debug_state(&self) -> PhysicsBodyState {
        let core = self.real_object.physical_core.get();
        PhysicsBodyState {
            position: core.position_world_from_core_last_psi.get(),
            speed: core.speed.get(),
            rotation_speed_core_space: core.rotation_speed.get(),
            orientation: core.rotation_world_from_core_last_psi.get(),
            moving: core.movement_state.get().is_simulated(),
        }
    }
}
