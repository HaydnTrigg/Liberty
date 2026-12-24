use std::rc::Rc;

use crate::simulation::*;
use glam::{Affine3, Mat3, Vec3, Vec4};

#[derive(Default)]
pub struct CoreReactionSolver {
    pub direction_world_space: [Vec3; 2],
    pub first_cross_direction_position_core_space: [Vec4; 3],
    pub second_cross_direction_position_core_space: [Vec4; 3],
    pub first_cross_times_inverse_inertia: [Vec4; 3],
    pub second_cross_times_inverse_inertia: [Vec4; 3],
    pub velocity_from_impulse_direction_space: Affine3,
    pub delta_velocity_direction_space: Vec3,
}

impl CoreReactionSolver {
    pub fn new() -> CoreReactionSolver {
        CoreReactionSolver::default()
    }

    fn initialize_core_translation(
        &mut self,
        position_world: &Vec3,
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

        let rotation_speed = core.rotation_speed.get();
        let speed = core.speed.get();
        let response = &mut self.velocity_from_impulse_direction_space.matrix3;

        for axis in 0..2 {
            let cross_product_world =
                position_relative_to_core.cross(self.direction_world_space[axis]);
            cross_direction_position_core[axis] =
                (world_from_core.matrix3.transpose() * cross_product_world).extend(1.0);
            cross_times_inverse_mass[axis] = cross_direction_position_core[axis] * inverse_masses;
        }

        response.col_mut(0)[0] += cross_times_inverse_mass[0].dot(cross_direction_position_core[0]);
        response.col_mut(1)[1] += cross_times_inverse_mass[1].dot(cross_direction_position_core[1]);
        response.col_mut(1)[0] += cross_times_inverse_mass[1]
            .truncate()
            .dot(cross_direction_position_core[0].truncate());

        for axis in 0..2 {
            let direction_velocity = rotation_speed
                .dot(cross_direction_position_core[axis].truncate())
                + speed.dot(self.direction_world_space[axis]);
            self.delta_velocity_direction_space[axis] += direction_velocity * sign;
        }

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
        position_world: &Vec3,
        first_direction_world: &Vec3,
        second_direction_world: &Vec3,
    ) {
        self.direction_world_space[0] = *first_direction_world;
        self.direction_world_space[1] = *second_direction_world;

        self.velocity_from_impulse_direction_space = Affine3::from_mat3(Mat3::ZERO);
        self.delta_velocity_direction_space = Vec3::ZERO;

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
        direction_space_impulse: &mut Vec3,
    ) {
        if let Some(first_core) = first_core {
            let inverse_mass = first_core.inverse_mass();
            let mut speed = first_core.speed.get();
            speed += self.direction_world_space[0] * (direction_space_impulse[0] * inverse_mass);
            speed += self.direction_world_space[1] * (direction_space_impulse[1] * inverse_mass);
            first_core.speed.set(speed);
            let mut rotation_speed = first_core.rotation_speed.get();
            rotation_speed +=
                self.first_cross_times_inverse_inertia[0].truncate() * (direction_space_impulse[0]);
            rotation_speed +=
                self.first_cross_times_inverse_inertia[1].truncate() * (direction_space_impulse[1]);
            first_core.rotation_speed.set(rotation_speed);
        }

        if let Some(second_core) = second_core {
            let inverse_mass = second_core.inverse_mass();
            let mut speed = second_core.speed.get();
            speed += self.direction_world_space[0] * (-direction_space_impulse[0] * inverse_mass);
            speed += self.direction_world_space[1] * (-direction_space_impulse[1] * inverse_mass);
            second_core.speed.set(speed);
            let mut rotation_speed = second_core.rotation_speed.get();
            rotation_speed += self.second_cross_times_inverse_inertia[0].truncate()
                * (-direction_space_impulse[0]);
            rotation_speed += self.second_cross_times_inverse_inertia[1].truncate()
                * (-direction_space_impulse[1]);
            second_core.rotation_speed.set(rotation_speed);
        }
    }
}
