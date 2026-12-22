use std::cell::Cell;
use std::rc::{Rc, Weak};

use liberty_engine::mathematics::MathConstants;

use crate::collisions::*;
use crate::simulation::*;
use crate::utility::*;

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

    pub fn max_velocity_exceeded(&self, velocity_in_out: &mut FloatPoint) {
        let square_speed = velocity_in_out.squared_length();
        velocity_in_out.multiply(0.99 * self.max_velocity.get() / square_speed.sqrt());
    }

    pub fn max_angular_velocity_exceeded(
        &self,
        core: &Core,
        angular_velocity_in_out: &mut FloatPoint,
    ) {
        let square_rotation_speed = angular_velocity_in_out.squared_length();
        let max_rotation_speed = self.max_angular_velocity_per_psi.get()
            * core.environment.get().inverse_delta_psi_time();
        angular_velocity_in_out.multiply(0.9 * max_rotation_speed / square_rotation_speed.sqrt());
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
        if first_to_second_direction.get_length_and_normalize() < 0.01 {
            first_to_second_direction.set_xyz(1.0, 0.0, 0.0);
        }

        let speed_change = Self::get_push_speed_penetration(first_object);

        if first_core.movement_state.get().is_simulated() {
            let first_impulse = first_to_second_direction * (-speed_change * first_core.mass());
            first_object.async_push_object_world(
                &first_core.world_from_core_last_psi.get().translation,
                &first_impulse,
            );
            let rotation_speed = FloatPoint::new(delta_time, 0.0, 0.0);
            first_object.async_add_rotation_speed_object_core(&rotation_speed);
        }

        if second_core.movement_state.get().is_simulated() {
            let second_impulse = first_to_second_direction * (speed_change * second_core.mass());
            second_object.async_push_object_world(
                &first_core.world_from_core_last_psi.get().translation,
                &second_impulse,
            );
            let rotation_speed = FloatPoint::new(delta_time, 0.0, 0.0);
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
        let mut moving_position_world_space = FloatPoint::default();
        let moving_world_from_core = moving_object
            .physical_core
            .get()
            .world_from_core_last_psi
            .get();
        moving_position_world_space.set(&moving_world_from_core.translation);

        let unmovable_cache = objects[unmovable_index].get_cache_object_no_lock();
        let mut moving_position_object_space = FloatPoint::default();
        unmovable_cache
            .world_from_object
            .get()
            .inverse_transform_point(
                &moving_position_world_space,
                &mut moving_position_object_space,
            );

        let unmovable_ledge = min_distance.synapses[unmovable_index].ledge();
        let mut push_direction = FloatPoint::default();
        push_direction.set_xyz(1.0, 0.0, 0.0);
        let mut biggest_distance = -NumericLimits::DOUBLE_MAX;

        let mut triangle_index = 0;
        while triangle_index < unmovable_ledge.triangle_count() {
            let ledge_triangle = unmovable_ledge.get_triangle(triangle_index);
            let mut triangle_points: [FloatPoint; 3] = Default::default();
            triangle_points[0].set(&ledge_triangle.get_edge(0).get_start_point(&unmovable_ledge));
            triangle_points[1].set(&ledge_triangle.get_edge(1).get_start_point(&unmovable_ledge));
            triangle_points[2].set(&ledge_triangle.get_edge(2).get_start_point(&unmovable_ledge));

            let mut hesse_plane = FloatPoint::default();
            hesse_plane.calculate_hesse(
                &triangle_points[0],
                &triangle_points[2],
                &triangle_points[1],
            );
            hesse_plane.normalize_hesse();

            let distance = hesse_plane.get_distance(&moving_position_object_space);
            if distance > biggest_distance {
                biggest_distance = distance;
                push_direction.set(&hesse_plane);
            }
            triangle_index += 1;
        }

        let mut world_push_direction = FloatPoint::default();
        unmovable_cache
            .world_from_object
            .get()
            .transform_vector(&push_direction, &mut world_push_direction);

        let mut world_push_velocity = FloatPoint::default();
        world_push_velocity.set(&world_push_direction);

        let speed_change = Self::get_push_speed_penetration(first_object);

        let moving_core = moving_object.physical_core.get();
        if moving_core.movement_state.get().is_simulated() {
            world_push_velocity.multiply(speed_change);
            moving_object.async_add_speed_object_world(&world_push_velocity);
        }
    }

    fn get_push_speed_penetration(real_object: &RealObject) -> f32 {
        let delta_time = real_object.environment.get().delta_psi_time();
        let gravity = real_object.environment.get().gravity.get().length();
        (gravity * 2.0) * delta_time
    }
}
