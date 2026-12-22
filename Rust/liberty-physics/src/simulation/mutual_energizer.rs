use std::rc::Rc;

use crate::simulation::*;
use crate::utility::*;

#[derive(Default)]
pub struct MutualEnergizer {
    translation_direction_world_space: FloatPoint,
    rotation_directions_object_space: [FloatPoint; 2],
    translation_speed_potential: f32,
    translation_inertia: [f32; 2],
    inverse_translation_inertia: [f32; 2],
    rotation_speed_potential: f32,
    rotation_inertia: [f32; 2],
    inverse_rotation_inertia: [f32; 2],
    rotation_energy_potential: f32,
    translation_energy_potential: f32,
    pub cores: [Option<Rc<Core>>; 2],
    pub whole_mutual_energy: f32,
}

impl MutualEnergizer {
    pub fn new() -> MutualEnergizer {
        MutualEnergizer::default()
    }

    fn calculate_impulse_to_reduce_energy(
        &self,
        speed_potential: f32,
        first_inverse_mass: f32,
        second_inverse_mass: f32,
        mut energy_reduction: f32,
    ) -> f32 {
        energy_reduction *= 2.0;
        let divisor = 1.0 / (first_inverse_mass + second_inverse_mass);
        let mut root = speed_potential * speed_potential
            - (first_inverse_mass + second_inverse_mass) * energy_reduction;
        root = root.abs();
        root = root.sqrt();
        (speed_potential - root) * divisor
    }

    pub fn calculate_energy_potential(
        speed_potential: f32,
        first_mass: f32,
        second_mass: f32,
        first_inverse_mass: f32,
        second_inverse_mass: f32,
    ) -> f32 {
        let current_energy = second_mass * speed_potential * speed_potential;

        let impulse: f32 = speed_potential / (first_inverse_mass + second_inverse_mass);

        let mut speed: f32;
        speed = speed_potential - impulse * second_inverse_mass;
        let second_energy: f32 = second_mass * speed * speed;

        speed = impulse * first_inverse_mass;
        let first_energy: f32 = first_mass * speed * speed;

        0.5 * (current_energy - first_energy - second_energy)
    }

    fn get_rotation_inertia(
        core: &Core,
        rotation_direction_object_space: &mut FloatPoint,
        rotation_inertia: &mut f32,
        inverse_rotation_inertia: &mut f32,
    ) {
        let mut weighted_direction = FloatPoint::default();
        weighted_direction.set_pairwise_product(
            rotation_direction_object_space,
            &core.rotation_inertia.get(),
        );
        *rotation_inertia = weighted_direction.length();
        if *rotation_inertia < NumericLimits::DOUBLE_EPSILON {
            *rotation_inertia = 1.0;
            *inverse_rotation_inertia = 1.0;
        } else {
            *inverse_rotation_inertia = 1.0 / *rotation_inertia;
        }
    }

    pub fn initialize_mutual_energizer(&mut self, first_core: &Rc<Core>, second_core: &Rc<Core>) {
        if second_core.physically_unmovable.get() {
            self.cores[0] = Some(second_core.clone());
            self.cores[1] = Some(first_core.clone());
        } else {
            self.cores[1] = Some(second_core.clone());
            self.cores[0] = Some(first_core.clone());
        }
        let first = self.cores[0].clone().unwrap();
        let second = self.cores[1].clone().unwrap();

        self.translation_direction_world_space
            .subtract(&second.speed.get(), &first.speed.get());
        self.translation_speed_potential = self
            .translation_direction_world_space
            .get_length_and_normalize();
        let mut first_rotation_world_space = FloatPoint::default();
        first
            .world_from_core_last_psi
            .get()
            .transform_vector(&first.rotation_speed.get(), &mut first_rotation_world_space);
        let mut second_rotation_world_space = FloatPoint::default();
        second.world_from_core_last_psi.get().transform_vector(
            &second.rotation_speed.get(),
            &mut second_rotation_world_space,
        );
        let mut rotation_difference_world_space =
            second_rotation_world_space - first_rotation_world_space;

        self.rotation_speed_potential = rotation_difference_world_space.get_length_and_normalize();
        first
            .world_from_core_last_psi
            .get()
            .inverse_transform_vector(
                &rotation_difference_world_space,
                &mut self.rotation_directions_object_space[0],
            );
        rotation_difference_world_space.multiply(-1.0);
        second
            .world_from_core_last_psi
            .get()
            .inverse_transform_vector(
                &rotation_difference_world_space,
                &mut self.rotation_directions_object_space[1],
            );

        Self::get_rotation_inertia(
            &first,
            &mut self.rotation_directions_object_space[0],
            &mut self.rotation_inertia[0],
            &mut self.inverse_rotation_inertia[0],
        );
        Self::get_rotation_inertia(
            &second,
            &mut self.rotation_directions_object_space[1],
            &mut self.rotation_inertia[1],
            &mut self.inverse_rotation_inertia[1],
        );
        self.translation_inertia[1] = second.mass();
        self.inverse_translation_inertia[1] = second.inverse_mass();
        if first.physically_unmovable.get() {
            self.translation_inertia[0] = 10000.0 * self.translation_inertia[1];
            self.inverse_translation_inertia[0] =
                self.inverse_translation_inertia[1] * (1.0 / 10000.0);
            self.rotation_inertia[0] = 10000.0 * self.rotation_inertia[1];
            self.inverse_rotation_inertia[0] = self.inverse_rotation_inertia[1] * (1.0 / 10000.0);
        } else {
            self.translation_inertia[0] = first.mass();
            self.inverse_translation_inertia[0] = first.inverse_mass();
        }
    }

    pub fn calculate_energy_potential_whole(&mut self) {
        self.rotation_energy_potential = Self::calculate_energy_potential(
            self.rotation_speed_potential,
            self.rotation_inertia[0],
            self.rotation_inertia[1],
            self.inverse_rotation_inertia[0],
            self.inverse_rotation_inertia[1],
        );
        self.translation_energy_potential = Self::calculate_energy_potential(
            self.translation_speed_potential,
            self.translation_inertia[0],
            self.translation_inertia[1],
            self.inverse_translation_inertia[0],
            self.inverse_translation_inertia[1],
        );
        self.whole_mutual_energy =
            self.translation_energy_potential + self.rotation_energy_potential;
    }

    pub fn destroy_energy_fraction(&mut self, fraction_to_destroy: f32) {
        let rotation_impulse = self.calculate_impulse_to_reduce_energy(
            self.rotation_speed_potential,
            self.inverse_rotation_inertia[0],
            self.inverse_rotation_inertia[1],
            fraction_to_destroy * self.rotation_energy_potential,
        );
        let translation_impulse = self.calculate_impulse_to_reduce_energy(
            self.translation_speed_potential,
            self.inverse_translation_inertia[0],
            self.inverse_translation_inertia[1],
            fraction_to_destroy * self.translation_energy_potential,
        );
        let first = self.cores[0].clone().unwrap();
        let second = self.cores[1].clone().unwrap();
        if !first.physically_unmovable.get() {
            let mut speed_change = first.speed_change.get();
            speed_change.add_multiple_in_place(
                &self.translation_direction_world_space,
                self.inverse_translation_inertia[0] * translation_impulse,
            );
            first.speed_change.set(speed_change);
            let mut rotation_speed_change = first.rotation_speed_change.get();
            rotation_speed_change.add_multiple_in_place(
                &self.rotation_directions_object_space[0],
                self.inverse_rotation_inertia[0] * rotation_impulse,
            );
            first.rotation_speed_change.set(rotation_speed_change);
        }
        self.translation_direction_world_space.multiply(-1.0);
        let mut speed_change = second.speed_change.get();
        speed_change.add_multiple_in_place(
            &self.translation_direction_world_space,
            self.inverse_translation_inertia[1] * translation_impulse,
        );
        second.speed_change.set(speed_change);
        let mut rotation_speed_change = second.rotation_speed_change.get();
        rotation_speed_change.add_multiple_in_place(
            &self.rotation_directions_object_space[1],
            self.inverse_rotation_inertia[1] * rotation_impulse,
        );
        second.rotation_speed_change.set(rotation_speed_change);
    }
}
