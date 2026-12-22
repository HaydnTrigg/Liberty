use std::rc::Rc;

use crate::simulation::*;
use crate::utility::*;

#[derive(Default)]
pub struct CoreReactionSolver {
    pub direction_world_space: [FloatPoint; 2],
    pub first_cross_direction_position_core_space: [FloatPoint; 3],
    pub second_cross_direction_position_core_space: [FloatPoint; 3],
    pub first_cross_times_inverse_inertia: [FloatPoint; 3],
    pub second_cross_times_inverse_inertia: [FloatPoint; 3],
    pub velocity_from_impulse_direction_space: TransformMatrix,
    pub delta_velocity_direction_space: FloatPoint,
}

impl CoreReactionSolver {
    pub fn new() -> CoreReactionSolver {
        CoreReactionSolver::default()
    }

    fn initialize_core_translation(
        &mut self,
        position_world: &FloatPoint,
        core: &Core,
        side_index: i32,
        sign: f32,
    ) {
        let (mut cross_direction_position_core, mut cross_times_inverse_mass) = if side_index == 0 {
            (
                self.first_cross_direction_position_core_space,
                self.first_cross_times_inverse_inertia,
            )
        } else {
            (
                self.second_cross_direction_position_core_space,
                self.second_cross_times_inverse_inertia,
            )
        };

        let world_from_core = core.world_from_core_last_psi.get();

        let position_relative_to_core = *position_world - world_from_core.translation;

        let inverse_masses = core.inverse_rotation_inertia.get();

        let mut cross_product_world = FloatPoint::default();
        cross_product_world
            .calculate_cross_product(&position_relative_to_core, &self.direction_world_space[0]);

        world_from_core
            .inverse_transform_vector(&cross_product_world, &mut cross_direction_position_core[0]);
        cross_direction_position_core[0].hesse_value = 1.0;

        cross_times_inverse_mass[0]
            .set_line_wise_multiply4(&cross_direction_position_core[0], &inverse_masses);

        let mut matrix_entry = self.velocity_from_impulse_direction_space.get_element(0, 0)
            + cross_times_inverse_mass[0].dot_product4(&cross_direction_position_core[0]);
        self.velocity_from_impulse_direction_space
            .set_element(0, 0, matrix_entry);

        let mut direction_velocity = core
            .rotation_speed
            .get()
            .dot_product(&cross_direction_position_core[0])
            + core.speed.get().dot_product(&self.direction_world_space[0]);
        self.delta_velocity_direction_space.coordinates[0] += direction_velocity * sign;

        cross_product_world = FloatPoint::default();
        cross_product_world
            .calculate_cross_product(&position_relative_to_core, &self.direction_world_space[1]);

        world_from_core
            .inverse_transform_vector(&cross_product_world, &mut cross_direction_position_core[1]);
        cross_direction_position_core[1].hesse_value = 1.0;

        cross_times_inverse_mass[1]
            .set_line_wise_multiply4(&cross_direction_position_core[1], &inverse_masses);

        matrix_entry = self.velocity_from_impulse_direction_space.get_element(1, 1)
            + cross_times_inverse_mass[1].dot_product4(&cross_direction_position_core[1]);
        self.velocity_from_impulse_direction_space
            .set_element(1, 1, matrix_entry);

        matrix_entry = self.velocity_from_impulse_direction_space.get_element(0, 1)
            + cross_times_inverse_mass[1].dot_product(&cross_direction_position_core[0]);
        self.velocity_from_impulse_direction_space
            .set_element(0, 1, matrix_entry);

        direction_velocity = core
            .rotation_speed
            .get()
            .dot_product(&cross_direction_position_core[1])
            + core.speed.get().dot_product(&self.direction_world_space[1]);
        self.delta_velocity_direction_space.coordinates[1] += direction_velocity * sign;

        if side_index == 0 {
            self.first_cross_direction_position_core_space = cross_direction_position_core;
            self.first_cross_times_inverse_inertia = cross_times_inverse_mass;
        } else {
            self.second_cross_direction_position_core_space = cross_direction_position_core;
            self.second_cross_times_inverse_inertia = cross_times_inverse_mass;
        }
    }

    pub fn initialize_translation_world_space(
        &mut self,
        first_core: Option<&Rc<Core>>,
        second_core: Option<&Rc<Core>>,
        position_world: &FloatPoint,
        first_direction_world: &FloatPoint,
        second_direction_world: &FloatPoint,
    ) {
        self.direction_world_space[0] = *first_direction_world;
        self.direction_world_space[1] = *second_direction_world;

        self.velocity_from_impulse_direction_space = TransformMatrix::default();
        self.delta_velocity_direction_space.set_to_zero();

        if let Some(first_core) = first_core {
            self.initialize_core_translation(position_world, first_core, 0, 1.0);
        }

        if let Some(second_core) = second_core {
            self.initialize_core_translation(position_world, second_core, 1, -1.0);
        }
    }

    pub fn exert_two_dimensional_impulse(
        &self,
        first_core: Option<&Rc<Core>>,
        second_core: Option<&Rc<Core>>,
        direction_space_impulse: &mut FloatPoint,
    ) {
        if let Some(first_core) = first_core {
            let inverse_mass = first_core.inverse_mass();
            let mut speed = first_core.speed.get();
            speed.add_multiple_in_place(
                &self.direction_world_space[0],
                direction_space_impulse.coordinates[0] * inverse_mass,
            );
            speed.add_multiple_in_place(
                &self.direction_world_space[1],
                direction_space_impulse.coordinates[1] * inverse_mass,
            );
            first_core.speed.set(speed);
            let mut rotation_speed = first_core.rotation_speed.get();
            rotation_speed.add_multiple_in_place(
                &self.first_cross_times_inverse_inertia[0],
                direction_space_impulse.coordinates[0],
            );
            rotation_speed.add_multiple_in_place(
                &self.first_cross_times_inverse_inertia[1],
                direction_space_impulse.coordinates[1],
            );
            first_core.rotation_speed.set(rotation_speed);
        }

        if let Some(second_core) = second_core {
            let inverse_mass = second_core.inverse_mass();
            let mut speed = second_core.speed.get();
            speed.add_multiple_in_place(
                &self.direction_world_space[0],
                -direction_space_impulse.coordinates[0] * inverse_mass,
            );
            speed.add_multiple_in_place(
                &self.direction_world_space[1],
                -direction_space_impulse.coordinates[1] * inverse_mass,
            );
            second_core.speed.set(speed);
            let mut rotation_speed = second_core.rotation_speed.get();
            rotation_speed.add_multiple_in_place(
                &self.second_cross_times_inverse_inertia[0],
                -direction_space_impulse.coordinates[0],
            );
            rotation_speed.add_multiple_in_place(
                &self.second_cross_times_inverse_inertia[1],
                -direction_space_impulse.coordinates[1],
            );
            second_core.rotation_speed.set(rotation_speed);
        }
    }
}
