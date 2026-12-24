use std::cell::Cell;
use std::rc::{Rc, Weak};

use liberty_engine::mathematics::MathConstants;

use crate::collisions::*;
use crate::simulation::*;
use crate::utility::*;
use glam::Vec3;

pub struct AnomalyManager {
    this: Weak<AnomalyManager>,
    pub max_velocity: Cell<f32>,
    pub max_angular_velocity_per_psi: Cell<f32>,
}

impl AnomalyManager {
    pub fn new() -> Rc<AnomalyManager> {
        Rc::new_cyclic(|this| AnomalyManager {
            this: this.clone(),
            max_velocity: Cell::new(2000.0),
            max_angular_velocity_per_psi: Cell::new(MathConstants::PI * 0.5),
        })
    }

    pub fn rc(&self) -> Rc<AnomalyManager> {
        self.this.upgrade().unwrap()
    }

    pub fn max_velocity_exceeded(&self, velocity_in_out: &mut Vec3) {
        let square_speed = velocity_in_out.length_squared();
        *velocity_in_out *= 0.99 * self.max_velocity.get() / square_speed.sqrt();
    }

    pub fn max_angular_velocity_exceeded(&self, core: &Core, angular_velocity_in_out: &mut Vec3) {
        let square_rotation_speed = angular_velocity_in_out.length_squared();
        let max_rotation_speed = self.max_angular_velocity_per_psi.get()
            * core.environment.get().inverse_delta_psi_time();
        *angular_velocity_in_out *= 0.9 * max_rotation_speed / square_rotation_speed.sqrt();
    }

    fn solve_inter_penetration_simple(
        first_object: &Rc<RealObject>,
        second_object: &Rc<RealObject>,
    ) {
        let environment = first_object.environment.get();
        let delta_time = environment.delta_psi_time();
        let first_core = first_object.physical_core.get();
        let second_core = second_object.physical_core.get();

        let first_world_from_core = first_core.world_from_core_last_psi.get();
        let second_world_from_core = second_core.world_from_core_last_psi.get();

        let mut first_to_second_direction =
            second_world_from_core.translation - first_world_from_core.translation;
        let first_to_second_length = first_to_second_direction.length();
        if first_to_second_length < 0.01 {
            first_to_second_direction = Vec3::X;
        } else {
            first_to_second_direction /= first_to_second_length;
        }

        let speed_change = Self::get_push_speed_penetration(first_object);

        if first_core.movement_state.get().is_simulated() {
            let first_impulse = first_to_second_direction * (-speed_change * first_core.mass());
            first_object.async_push_object_world(
                &first_core.world_from_core_last_psi.get().translation,
                &first_impulse,
            );
            let rotation_speed = Vec3::new(delta_time, 0.0, 0.0);
            first_object.async_add_rotation_speed_object_core(&rotation_speed);
        }

        if second_core.movement_state.get().is_simulated() {
            let second_impulse = first_to_second_direction * (speed_change * second_core.mass());
            second_object.async_push_object_world(
                &first_core.world_from_core_last_psi.get().translation,
                &second_impulse,
            );
            let rotation_speed = Vec3::new(delta_time, 0.0, 0.0);
            second_object.async_add_rotation_speed_object_core(&rotation_speed);
        }
    }

    pub fn inter_penetration(
        &self,
        min_distance: &MinDistance,
        first_object: &Rc<RealObject>,
        second_object: &Rc<RealObject>,
    ) {
        let objects: [Rc<RealObject>; 2] = [first_object.clone(), second_object.clone()];
        let mut unmovable_index = 0;

        if second_object.physical_core.get().physically_unmovable.get() {
            unmovable_index = 1;
        }

        if !objects[unmovable_index]
            .physical_core
            .get()
            .physically_unmovable
            .get()
        {
            Self::solve_inter_penetration_simple(first_object, second_object);
            return;
        }

        if min_distance.synapses[unmovable_index].status.get() > SynapsePolygonStatus::Triangle {
            Self::solve_inter_penetration_simple(first_object, second_object);
            return;
        }

        let moving_object = objects[1 - unmovable_index].clone();
        let moving_world_from_core = moving_object
            .physical_core
            .get()
            .world_from_core_last_psi
            .get();
        let moving_position_world_space = moving_world_from_core.translation;

        let unmovable_cache = objects[unmovable_index].get_cache_object_no_lock();
        let moving_position_object_space = unmovable_cache
            .world_from_object
            .get()
            .inverse()
            .transform_point3(moving_position_world_space);

        let unmovable_ledge = min_distance.synapses[unmovable_index].ledge();
        let mut push_direction = Vec3::X;
        let mut biggest_distance = -NumericLimits::DOUBLE_MAX;

        let mut triangle_index = 0;
        while triangle_index < unmovable_ledge.triangle_count() {
            let ledge_triangle = unmovable_ledge.get_triangle(triangle_index);
            let triangle_points: [Vec3; 3] = std::array::from_fn(|edge| {
                ledge_triangle
                    .get_edge(edge as i32)
                    .get_start_point(&unmovable_ledge)
            });

            let normal = (triangle_points[1] - triangle_points[0])
                .cross(triangle_points[2] - triangle_points[0])
                .normalize();
            let distance = normal.dot(moving_position_object_space - triangle_points[0]);
            if distance > biggest_distance {
                biggest_distance = distance;
                push_direction = normal;
            }
            triangle_index += 1;
        }

        let mut world_push_velocity = unmovable_cache
            .world_from_object
            .get()
            .transform_vector3(push_direction);

        let speed_change = Self::get_push_speed_penetration(first_object);

        let moving_core = moving_object.physical_core.get();
        if moving_core.movement_state.get().is_simulated() {
            world_push_velocity *= speed_change;
            moving_object.async_add_speed_object_world(&world_push_velocity);
        }
    }

    fn get_push_speed_penetration(real_object: &RealObject) -> f32 {
        let delta_time = real_object.environment.get().delta_psi_time();
        let gravity = real_object.environment.get().gravity.get().length();
        (gravity * 2.0) * delta_time
    }
}
