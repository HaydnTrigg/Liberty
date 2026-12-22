use std::rc::Rc;

use crate::collisions::*;
use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct FrictionSolver<'a> {
    pub distance_change_matrix: GreatMatrixManyZero,
    pub correct_x_factor: f32,
    pub environment: Rc<PhysicsEnvironment>,
    pub current_simulation_event: &'a SimulationEvent,
    pub contact_infos: Vec<Rc<LongTermImpactSolver>>,
}

impl<'a> FrictionSolver<'a> {
    pub const MAX_ADHESION_GAUSS: f32 = 0.01;
    pub const DESCENDING_SPEEDUP: f32 = 20.0;
    const DIAGONAL_REGULARIZATION: f32 = 1e-5;
    const MAX_CONSECUTIVE_NEGATIVE_PUSHES: i32 = 9;

    pub fn new(
        friction_system: &FrictionSystem,
        simulation_event: &'a SimulationEvent,
    ) -> FrictionSolver<'a> {
        let mut solver = FrictionSolver {
            distance_change_matrix: GreatMatrixManyZero::new(),
            correct_x_factor: 0.0,
            environment: friction_system.environment.get(),
            current_simulation_event: simulation_event,
            contact_infos: Vec::with_capacity(512),
        };

        solver.distance_change_matrix.columns = friction_system.contact_point_count.get() as i32
            - friction_system.complex_not_necessary_count.get() as i32;
        solver.distance_change_matrix.calculate_aligned_row_length();

        solver.distance_change_matrix.matrix_values = vec![
            0.0;
            (solver.distance_change_matrix.aligned_row_length
                * solver.distance_change_matrix.columns)
                as usize
        ];
        solver.distance_change_matrix.desired_vector =
            vec![0.0; solver.distance_change_matrix.aligned_row_length as usize];
        solver.distance_change_matrix.result_vector =
            vec![0.0; solver.distance_change_matrix.aligned_row_length as usize];
        solver
    }

    pub fn get_closing_speed_of_core(
        info: &LongTermImpactSolver,
        core_index: i32,
        rotation_speed_core_space: &FloatPoint,
        speed_world_space: &mut FloatPoint,
    ) -> f32 {
        speed_world_space.dot_product(&info.situation.surface_normal.get())
            + rotation_speed_core_space
                .dot_product(&info.contact_cross_normal_core_space.get()[core_index as usize])
    }

    pub fn get_inverse_virtual_mass(info: &LongTermImpactSolver) -> f32 {
        info.inverse_virtual_mass.get()
    }

    pub fn apply_impulse(info: &LongTermImpactSolver, impulse: f32) {
        if let Some(first_core) = info.contact_cores[0].get() {
            let mut rotation_response = FloatPoint::default();
            rotation_response.set_pairwise_product(
                &info.contact_cross_normal_core_space.get()[0],
                &first_core.inverse_rotation_inertia.get(),
            );
            let mut rotation_speed = first_core.rotation_speed.get();
            rotation_speed.add_multiple_in_place(&rotation_response, -impulse);
            first_core.rotation_speed.set(rotation_speed);
            let mut speed = first_core.speed.get();
            speed.add_multiple_in_place(
                &info.situation.surface_normal.get(),
                -impulse * first_core.inverse_mass(),
            );
            first_core.speed.set(speed);
        }

        if let Some(second_core) = info.contact_cores[1].get() {
            let mut rotation_response = FloatPoint::default();
            rotation_response.set_pairwise_product(
                &info.contact_cross_normal_core_space.get()[1],
                &second_core.inverse_rotation_inertia.get(),
            );
            let mut rotation_speed = second_core.rotation_speed.get();
            rotation_speed.add_multiple_in_place(&rotation_response, impulse);
            second_core.rotation_speed.set(rotation_speed);
            let mut speed = second_core.speed.get();
            speed.add_multiple_in_place(
                &info.situation.surface_normal.get(),
                impulse * second_core.inverse_mass(),
            );
            second_core.speed.set(speed);
        }
    }

    pub fn async_apply_impulse(info: &LongTermImpactSolver, impulse: f32) {
        if let Some(first_core) = info.contact_cores[0].get() {
            let mut rotation_response = FloatPoint::default();
            rotation_response.set_pairwise_product(
                &info.contact_cross_normal_core_space.get()[0],
                &first_core.inverse_rotation_inertia.get(),
            );
            let mut rotation_speed_change = first_core.rotation_speed_change.get();
            rotation_speed_change.add_multiple_in_place(&rotation_response, -impulse);
            first_core.rotation_speed_change.set(rotation_speed_change);
            let mut speed_change = first_core.speed_change.get();
            speed_change.add_multiple_in_place(
                &info.situation.surface_normal.get(),
                -impulse * first_core.inverse_mass(),
            );
            first_core.speed_change.set(speed_change);
        }

        if let Some(second_core) = info.contact_cores[1].get() {
            let mut rotation_response = FloatPoint::default();
            rotation_response.set_pairwise_product(
                &info.contact_cross_normal_core_space.get()[1],
                &second_core.inverse_rotation_inertia.get(),
            );
            let mut rotation_speed_change = second_core.rotation_speed_change.get();
            rotation_speed_change.add_multiple_in_place(&rotation_response, impulse);
            second_core.rotation_speed_change.set(rotation_speed_change);
            let mut speed_change = second_core.speed_change.get();
            speed_change.add_multiple_in_place(
                &info.situation.surface_normal.get(),
                impulse * second_core.inverse_mass(),
            );
            second_core.speed_change.set(speed_change);
        }
    }

    pub fn test_push_core(
        info: &LongTermImpactSolver,
        core_index: i32,
        rotation_change: &mut FloatPoint,
        speed_change: &mut FloatPoint,
        factor: f32,
    ) {
        let core = info.contact_cores[core_index as usize].get();
        debug_assert!(core.is_some());
        let core = core.unwrap();
        rotation_change.set_pairwise_product(
            &info.contact_cross_normal_core_space.get()[core_index as usize],
            &core.inverse_rotation_inertia.get(),
        );
        if factor < 0.0 {
            let source = *rotation_change;
            rotation_change.set_negative(&source);
        }
        speed_change.set_multiple(
            &info.situation.surface_normal.get(),
            core.inverse_mass() * factor,
        );
    }

    pub fn calculate_desired_gap_speed(
        closing_speed: f32,
        gap_difference: f32,
        speedup_factor: f32,
    ) -> f32 {
        let mut speed_factor = speedup_factor;
        if gap_difference < 0.0 {
            speed_factor *= Self::DESCENDING_SPEEDUP;
        }
        gap_difference * speed_factor + closing_speed
    }

    pub fn test_gauss_solution_suggestion(
        &mut self,
        push_results: &[f32],
        active_contact_indices: &[i32],
        active_count: i32,
    ) -> ResultCode {
        let mut was_already_tested = vec![false; self.distance_change_matrix.columns as usize];

        let mut gauss_failed = false;
        for active_index in 0..active_count {
            let original_index = active_contact_indices[active_index as usize];
            let info = self.contact_infos[original_index as usize].clone();

            let push_value = push_results[active_index as usize];

            let allowed_negative = Self::MAX_ADHESION_GAUSS * self.environment.gravity_length.get();

            if allowed_negative
                > push_value * self.correct_x_factor * Self::get_inverse_virtual_mass(&info)
            {
                gauss_failed = true;
            }
            was_already_tested[original_index as usize] = true;
            self.distance_change_matrix.result_vector[original_index as usize] = push_value;
        }
        for contact_index in 0..self.distance_change_matrix.columns {
            if !was_already_tested[contact_index as usize]
                && self
                    .distance_change_matrix
                    .check_inequality_row(contact_index)
                    == ResultCode::Fault
            {
                return ResultCode::Fault;
            }
        }
        if gauss_failed {
            return ResultCode::Fault;
        }
        ResultCode::Success
    }

    pub fn scale_result_vector(&mut self) {
        let mut contact_index = self.distance_change_matrix.columns - 1;
        while contact_index >= 0 {
            self.distance_change_matrix.result_vector[contact_index as usize] *=
                self.correct_x_factor;
            contact_index -= 1;
        }
    }

    pub fn normalize_constraint_equation(&mut self) {
        let mut max_value = 0.0f32;
        let mut row;
        row = self.distance_change_matrix.columns - 1;
        while row >= 0 {
            let test_value = self.distance_change_matrix.matrix_values
                [(row * self.distance_change_matrix.aligned_row_length + row) as usize];
            if test_value > max_value {
                max_value = test_value;
            }
            row -= 1;
        }

        let matrix_scale = if max_value > NumericLimits::DOUBLE_EPSILON {
            1.0f32 / max_value
        } else {
            1.0f32
        };

        self.correct_x_factor = matrix_scale;

        max_value = 0.0;
        row = self.distance_change_matrix.columns - 1;
        while row >= 0 {
            let test_value = self.distance_change_matrix.desired_vector[row as usize].abs();
            if test_value > max_value {
                max_value = test_value;
            }
            row -= 1;
        }

        let desired_scale;
        if max_value > NumericLimits::DOUBLE_EPSILON {
            desired_scale = 1.0f32 / max_value;
        } else {
            desired_scale = 1.0f32;
            max_value = 1.0;
        }

        self.correct_x_factor *= max_value;

        row = 0;
        while row < self.distance_change_matrix.columns {
            let row_start = row * self.distance_change_matrix.aligned_row_length;
            for column in 0..self.distance_change_matrix.aligned_row_length {
                self.distance_change_matrix.matrix_values[(row_start + column) as usize] *=
                    matrix_scale;
            }
            row += 1;
        }

        row = self.distance_change_matrix.columns - 1;
        while row >= 0 {
            self.distance_change_matrix.desired_vector[row as usize] *= desired_scale;
            row -= 1;
        }
    }

    pub fn solve_linear_equation_and_push(
        &mut self,
        friction_system: &Rc<FrictionSystem>,
        active_contact_indices: &[i32],
        active_count: i32,
    ) {
        let mut actives_matrix = GreatMatrixManyZero::new();
        actives_matrix.columns = active_count;
        actives_matrix.calculate_aligned_row_length();

        self.normalize_constraint_equation();
        actives_matrix.desired_vector = vec![0.0; actives_matrix.aligned_row_length as usize];
        actives_matrix.result_vector = vec![0.0; actives_matrix.aligned_row_length as usize];
        actives_matrix.matrix_values =
            vec![0.0; (active_count * actives_matrix.aligned_row_length) as usize];

        let aligned_row_length = self.distance_change_matrix.aligned_row_length as usize;
        self.distance_change_matrix.result_vector[..aligned_row_length].fill(0.0);

        actives_matrix.fill_from_bigger_matrix(
            &self.distance_change_matrix,
            active_contact_indices,
            active_count,
        );

        let mut constraint_solver = LinearConstraintSolver::new();

        for diagonal_index in 0..self.distance_change_matrix.columns {
            self.distance_change_matrix.matrix_values[(diagonal_index
                * self.distance_change_matrix.aligned_row_length
                + diagonal_index)
                as usize] += Self::DIAGONAL_REGULARIZATION;
        }

        let mut solved = false;
        if actives_matrix.solve() == ResultCode::Success
            && self.test_gauss_solution_suggestion(
                &actives_matrix.result_vector,
                active_contact_indices,
                active_count,
            ) == ResultCode::Success
        {
            solved = true;
        }

        if !solved {
            let supposed_active_count = friction_system.get_supposed_active_contact_count();
            let matrix = &mut self.distance_change_matrix;
            if constraint_solver.initialize_and_solve(
                &matrix.matrix_values,
                &matrix.desired_vector,
                &mut matrix.result_vector,
                matrix.columns,
                supposed_active_count,
            ) == ResultCode::Success
            {
                solved = true;
            }
        }
        if solved {
            self.scale_result_vector();
            let energy_before = friction_system.get_kinetic_energy_of_system();
            self.do_resulting_pushes(friction_system);
            let energy_after = friction_system.get_kinetic_energy_of_system();
            let max_energy_gain = friction_system.get_max_energy_gain();
            if energy_after <= energy_before + max_energy_gain {
                friction_system.confirm_complex_pushes();
            } else {
                friction_system.undo_complex_pushes();
            }
        }
    }

    pub fn do_resulting_pushes(&mut self, friction_system: &Rc<FrictionSystem>) {
        let mut contact_index = 0;
        let mut next_contact_point = friction_system.first_contact_point.get();
        while let Some(contact_point) = next_contact_point {
            let mut impulse_now;

            if (contact_index < friction_system.complex_not_necessary_count.get() as i32) || false {
                impulse_now = 0.0f32;
            } else {
                impulse_now = self.distance_change_matrix.result_vector[contact_index as usize];

                let mut inactive = false;
                if impulse_now > 0.0 {
                    if contact_point.has_negative_pull_since.get() >= 0 {
                        contact_point.has_negative_pull_since.set(-1);
                    } else {
                        contact_point
                            .has_negative_pull_since
                            .set(contact_point.has_negative_pull_since.get() - 1);
                    }
                } else {
                    if impulse_now == 0.0 {
                        contact_point.has_negative_pull_since.set(0);
                        impulse_now = contact_point.now_friction_pressure.get()
                            * 0.0f32
                            * self.current_simulation_event.delta_time;
                        inactive = true;
                    } else {
                        if contact_point.has_negative_pull_since.get() < 0 {
                            contact_point.has_negative_pull_since.set(0);
                        }
                        contact_point
                            .has_negative_pull_since
                            .set(contact_point.has_negative_pull_since.get() + 1);
                        if contact_point.has_negative_pull_since.get()
                            > Self::MAX_CONSECUTIVE_NEGATIVE_PUSHES
                        {
                            contact_point.has_negative_pull_since.set(0);
                        }
                    }
                }
                if !inactive {
                    let info = contact_point.contact_info();
                    Self::async_apply_impulse(&info, impulse_now);
                }

                if impulse_now < 0.0 {
                    impulse_now = 0.0;
                }
            }

            contact_point
                .now_friction_pressure
                .set(impulse_now * self.current_simulation_event.inverse_delta_time);

            contact_index += 1;
            next_contact_point = friction_system.get_next_contact_point(&contact_point);
        }
    }

    pub fn setup_contact_infos(&mut self, friction_system: &Rc<FrictionSystem>) {
        let mut next_matrix_index = 0;
        let mut skipped_counter = 0;
        let mut next_contact_point = friction_system.first_contact_point.get();
        while let Some(contact_point) = next_contact_point {
            let info = contact_point.contact_info();

            if skipped_counter < friction_system.complex_not_necessary_count.get() as i32 {
                info.index_in_friction_system.set(-1);
                next_contact_point = friction_system.get_next_contact_point(&contact_point);
                continue;
            }
            skipped_counter += 1;

            let first_friction_info = contact_point
                .get_synapse(0)
                .owner_object
                .physical_core
                .get()
                .require_friction_info(friction_system);
            info.friction.friction_infos[0].set(Some(first_friction_info));
            let second_friction_info = contact_point
                .get_synapse(1)
                .owner_object
                .physical_core
                .get()
                .require_friction_info(friction_system);
            info.friction.friction_infos[1].set(Some(second_friction_info));
            info.friction
                .gap_length
                .set(contact_point.last_gap_length.get());
            info.friction
                .has_negative_pull_since
                .set(contact_point.has_negative_pull_since.get());

            self.contact_infos.push(info.clone());
            info.index_in_friction_system.set(next_matrix_index as i16);
            next_matrix_index += 1;

            next_contact_point = friction_system.get_next_contact_point(&contact_point);
        }
    }

    pub fn calculate_distance_matrix_column(
        &mut self,
        current_contact_point_index: i32,
        core: &Rc<Core>,
        friction_info: &FrictionInfoForCore,
        rotation_change: &mut FloatPoint,
        translation_change: &mut FloatPoint,
    ) {
        let mut spring_index = 0;
        while spring_index < friction_info.friction_springs.borrow().len() as i32 {
            let contact_point =
                friction_info.friction_springs.borrow()[spring_index as usize].clone();
            let row = contact_point.contact_info().index_in_friction_system.get() as i32;
            if row < 0 {
                spring_index += 1;
                continue;
            }

            let side_index;
            let factor;

            let info = self.contact_infos[row as usize].clone();

            if info.contact_cores[0].is(core) {
                side_index = 0;
                factor = -1.0f32;
            } else {
                factor = 1.0f32;
                side_index = 1;
            }
            if info.contact_cores[side_index as usize].is_some() {
                let speed_change = factor
                    * Self::get_closing_speed_of_core(
                        &info,
                        side_index,
                        rotation_change,
                        translation_change,
                    );
                self.distance_change_matrix.matrix_values[(row
                    * self.distance_change_matrix.aligned_row_length
                    + current_contact_point_index)
                    as usize] += speed_change;
            }
            spring_index += 1;
        }
    }

    pub fn calculate_solver_psi(
        &mut self,
        friction_system: &Rc<FrictionSystem>,
        active_contact_indices: &mut [i32],
    ) -> i32 {
        let matrix_size =
            self.distance_change_matrix.aligned_row_length * self.distance_change_matrix.columns;
        let mut value_index = matrix_size - 1;
        while value_index >= 0 {
            self.distance_change_matrix.matrix_values[value_index as usize] = 0.0;
            value_index -= 1;
        }

        let mut active_count = 0;
        let mut contact_index = 0;
        while contact_index < self.contact_infos.len() as i32 {
            let info = self.contact_infos[contact_index as usize].clone();
            let closing_speed = info.get_closing_speed();

            let gap_difference = MinDistanceSettings::instance().friction_distance.get()
                - info.friction.gap_length.get();
            self.distance_change_matrix.desired_vector[contact_index as usize] =
                Self::calculate_desired_gap_speed(closing_speed, gap_difference, 1.0);

            if info.friction.has_negative_pull_since.get() != 0 {
                active_contact_indices[active_count as usize] = contact_index;
                active_count += 1;
            }

            if let Some(first_core) = info.contact_cores[0].get() {
                let mut rotation_change = FloatPoint::default();
                let mut translation_change = FloatPoint::default();
                Self::test_push_core(
                    &info,
                    0,
                    &mut rotation_change,
                    &mut translation_change,
                    -1.0,
                );
                let friction_info = info.friction.friction_infos[0].get().unwrap();
                self.calculate_distance_matrix_column(
                    contact_index,
                    &first_core,
                    &friction_info,
                    &mut rotation_change,
                    &mut translation_change,
                );
            }

            if let Some(second_core) = info.contact_cores[1].get() {
                let mut rotation_change = FloatPoint::default();
                let mut translation_change = FloatPoint::default();
                Self::test_push_core(&info, 1, &mut rotation_change, &mut translation_change, 1.0);
                let friction_info = info.friction.friction_infos[1].get().unwrap();
                self.calculate_distance_matrix_column(
                    contact_index,
                    &second_core,
                    &friction_info,
                    &mut rotation_change,
                    &mut translation_change,
                );
            }
            contact_index += 1;
        }
        let mut list_index = 0;
        let mut next_contact_point = friction_system.first_contact_point.get();
        while let Some(contact_point) = next_contact_point {
            if contact_point.contact_info().index_in_friction_system.get() < 0 {
                list_index += 1;
                next_contact_point = friction_system.get_next_contact_point(&contact_point);
                continue;
            }
            if contact_point.contact_info().index_in_friction_system.get() as i32 != list_index {
                unreachable!();
            }
            list_index += 1;
            next_contact_point = friction_system.get_next_contact_point(&contact_point);
        }

        active_count
    }

    pub fn ease_two_contact_points(
        first_contact: &ContactPoint,
        second_contact: &ContactPoint,
        first_ease_difference: &mut FloatPoint,
        second_ease_difference: &mut FloatPoint,
        ease_factor: f32,
    ) {
        let reference_core = first_contact
            .get_synapse(0)
            .owner_object
            .physical_core
            .get();

        let reverse_factor = if !Rc::ptr_eq(
            &reference_core,
            &second_contact
                .get_synapse(0)
                .owner_object
                .physical_core
                .get(),
        ) {
            -1.0f32
        } else {
            1.0f32
        };

        let first_info = first_contact.contact_info();
        let second_info = second_contact.contact_info();

        let mut first_spring_world_space = FloatPoint::default();
        let mut second_spring_world_space = FloatPoint::default();
        let first_span_vectors = first_info.friction_span_vectors.get();
        let first_span_coordinates = first_contact.friction_span_coordinates.get();
        first_spring_world_space.set_multiple(&first_span_vectors[0], first_span_coordinates[0]);
        first_spring_world_space
            .add_multiple_in_place(&first_span_vectors[1], first_span_coordinates[1]);

        let second_span_vectors = second_info.friction_span_vectors.get();
        let second_span_coordinates = second_contact.friction_span_coordinates.get();
        second_spring_world_space.set_multiple(&second_span_vectors[0], second_span_coordinates[0]);
        second_spring_world_space
            .add_multiple_in_place(&second_span_vectors[1], second_span_coordinates[1]);

        let first_contact_point_world_space = first_info.situation.contact_point_world_space.get();
        let second_contact_point_world_space =
            second_info.situation.contact_point_world_space.get();

        let mut connection_direction =
            first_contact_point_world_space - second_contact_point_world_space;

        connection_direction.normalize();

        let mut first_ease_part = FloatPoint::default();
        let mut second_ease_part = FloatPoint::default();
        let first_part_length = connection_direction.dot_product(&first_spring_world_space);
        let second_part_length = connection_direction.dot_product(&second_spring_world_space);

        first_ease_part.set_multiple(&connection_direction, first_part_length);
        second_ease_part.set_multiple(&connection_direction, second_part_length * reverse_factor);

        let mut optimal_part = first_ease_part + second_ease_part;
        optimal_part.multiply(0.5);

        let mut first_difference = FloatPoint::default();
        let mut second_difference = FloatPoint::default();
        first_difference.subtract_and_multiply(&optimal_part, &first_ease_part, ease_factor);
        second_difference.subtract_and_multiply(
            &optimal_part,
            &second_ease_part,
            ease_factor * reverse_factor,
        );

        first_ease_difference.add_in_place(&first_difference);
        second_ease_difference.add_in_place(&second_difference);
    }

    pub fn ease_friction_pair(pair: &FrictionCorePair) {
        let contact_count = pair.contact_point_count();
        let mut contact_points: Vec<Option<Rc<ContactPoint>>> = vec![None; contact_count as usize];

        let easing_factor = 1.0f32 / (contact_count as f32 + NumericLimits::DOUBLE_EPSILON);

        let mut ease_differences = vec![FloatPoint::default(); contact_count as usize];

        let mut first_index;
        first_index = pair.contact_points.borrow().len() as i32 - 1;
        while first_index >= 0 {
            let contact_point = pair.contact_points.borrow()[first_index as usize].clone();
            contact_points[first_index as usize] = Some(contact_point);
            ease_differences[first_index as usize].set_to_zero();
            first_index -= 1;
        }

        first_index = 0;
        while first_index < contact_count - 1 {
            let first_contact = contact_points[first_index as usize].clone().unwrap();
            if (first_contact.now_friction_pressure.get() > NumericLimits::DOUBLE_EPSILON) || true {
                let mut second_index = first_index + 1;
                while second_index < contact_count {
                    let second_contact = contact_points[second_index as usize].clone().unwrap();
                    if (second_contact.now_friction_pressure.get() > NumericLimits::DOUBLE_EPSILON)
                        || true
                    {
                        let mut normal_deviation = first_contact
                            .contact_info()
                            .situation
                            .surface_normal
                            .get()
                            .dot_product(
                                &second_contact.contact_info().situation.surface_normal.get(),
                            );

                        normal_deviation = normal_deviation.abs() - 1.0;
                        normal_deviation = normal_deviation.abs();
                        if (normal_deviation < 1E-3) || false {
                            let (lower, upper) =
                                ease_differences.split_at_mut(second_index as usize);
                            Self::ease_two_contact_points(
                                &second_contact,
                                &first_contact,
                                &mut upper[0],
                                &mut lower[first_index as usize],
                                easing_factor,
                            );
                        }
                    }
                    second_index += 1;
                }
            }
            first_index += 1;
        }

        if true {
            first_index = 0;
            while first_index < contact_count {
                let contact_point = contact_points[first_index as usize].clone().unwrap();
                if (contact_point.now_friction_pressure.get() > NumericLimits::DOUBLE_EPSILON)
                    || true
                {
                    contact_point
                        .ease_the_friction_force(&mut ease_differences[first_index as usize]);
                }
                first_index += 1;
            }
        }
    }
}
