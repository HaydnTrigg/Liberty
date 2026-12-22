use crate::simulation::*;
use crate::utility::*;

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
enum SolverStep {
    #[default]
    PerformFullSetup,
    StabilityTested,
    MoveIgnoredToActive,
    MoveIgnoredToInactive,
    NextStep,
}

pub struct LinearConstraintSolver {
    pub solver_epsilon: f32,
    pub gauss_epsilon: f32,
    pub test_epsilon: f32,
    pub max_step_length: f32,
    pub full_matrix: Vec<f32>,
    pub full_desired_vector: Vec<f32>,
    pub full_result_vector: Vec<f32>,
    pub delta_result: Vec<f32>,
    pub acceleration: Vec<f32>,
    pub delta_acceleration: Vec<f32>,
    pub reset_result: Vec<f32>,
    pub reset_acceleration: Vec<f32>,
    pub actives_inactives_ignored: Vec<i32>,
    pub variable_count: i32,
    pub aligned_size: i32,
    pub active_count: i32,
    pub first_ignored_index: i32,
    pub first_permute_index: i32,
    pub second_permute_index: i32,
    pub first_permute_ignored: i32,
    pub second_permute_ignored: i32,
    pub sub_solver_status: SubSolverStatus,
    pub lu_sub_solver: IncrementalLuMatrix,
    pub sub_solver_matrix: GreatMatrixManyZero,
    pub full_solver_matrix: GreatMatrixManyZero,
    pub inverse_matrix: GreatMatrixManyZero,
}

impl LinearConstraintSolver {
    pub const MAX_STEPS: i32 = 250;
    pub const NUMERIC_TEST_INTERVAL: i32 = 7;

    pub fn new() -> LinearConstraintSolver {
        LinearConstraintSolver {
            solver_epsilon: 0.0,
            gauss_epsilon: 0.0,
            test_epsilon: 0.0,
            max_step_length: 0.0,
            full_matrix: Vec::new(),
            full_desired_vector: Vec::new(),
            full_result_vector: Vec::new(),
            delta_result: Vec::new(),
            acceleration: Vec::new(),
            delta_acceleration: Vec::new(),
            reset_result: Vec::new(),
            reset_acceleration: Vec::new(),
            actives_inactives_ignored: Vec::new(),
            variable_count: 0,
            aligned_size: 0,
            active_count: 0,
            first_ignored_index: 0,
            first_permute_index: 0,
            second_permute_index: 0,
            first_permute_ignored: 0,
            second_permute_ignored: 0,
            sub_solver_status: SubSolverStatus::Usable,
            lu_sub_solver: IncrementalLuMatrix::new(),
            sub_solver_matrix: GreatMatrixManyZero::new(),
            full_solver_matrix: GreatMatrixManyZero::new(),
            inverse_matrix: GreatMatrixManyZero::new(),
        }
    }

    fn calculate_non_active_delta_acceleration(&mut self) {
        let mut variable_index = self.active_count;
        while variable_index < self.variable_count {
            let mut sum = 0.0f32;
            let full_row = self.actives_inactives_ignored[variable_index as usize];
            let row_start = full_row * self.aligned_size;
            let mut full_index;
            let mut active_index = 0;
            while active_index < self.active_count {
                full_index = self.actives_inactives_ignored[active_index as usize];
                sum += self.delta_result[full_index as usize]
                    * self.full_matrix[(row_start + full_index) as usize];
                active_index += 1;
            }
            full_index = self.actives_inactives_ignored[self.first_ignored_index as usize];
            sum += self.full_matrix[(row_start + full_index) as usize] * 1.0f32;
            self.delta_acceleration[full_row as usize] = sum;
            variable_index += 1;
        }
    }

    fn calculate_residual(&mut self) {
        for row in 0..self.variable_count {
            let sum = AlignedRowOperations::large_dot_product(
                &self.full_matrix,
                row * self.aligned_size,
                &self.full_result_vector,
                0,
                self.variable_count,
                true,
            );
            self.lu_sub_solver.temporary_vector[row as usize] =
                sum - self.full_desired_vector[row as usize];
        }
    }

    fn numerical_stability_ok(&mut self) -> bool {
        self.calculate_residual();
        let mut sub_index;
        let mut error;
        sub_index = 0;
        while sub_index < self.active_count {
            error = self.lu_sub_solver.temporary_vector
                [self.actives_inactives_ignored[sub_index as usize] as usize]
                .abs();
            if error > self.test_epsilon {
                return false;
            }
            sub_index += 1;
        }
        sub_index = self.active_count;
        while sub_index < self.variable_count {
            let full_index = self.actives_inactives_ignored[sub_index as usize] as usize;
            error = (self.lu_sub_solver.temporary_vector[full_index]
                - self.acceleration[full_index])
                .abs();
            if error > self.test_epsilon {
                return false;
            }
            sub_index += 1;
        }
        true
    }

    fn allocate_memory(&mut self) {
        let aligned_size = self.aligned_size as usize;
        let matrix_size = (self.aligned_size * self.variable_count) as usize;
        self.actives_inactives_ignored = vec![0; aligned_size];

        self.acceleration = vec![0.0; aligned_size];
        self.delta_acceleration = vec![0.0; aligned_size];
        self.delta_result = vec![0.0; aligned_size];
        self.reset_result = vec![0.0; aligned_size];
        self.reset_acceleration = vec![0.0; aligned_size];

        self.lu_sub_solver.l_matrix = vec![0.0; matrix_size];
        self.lu_sub_solver.u_matrix = vec![0.0; matrix_size];
        self.lu_sub_solver.input_vector = vec![0.0; aligned_size];
        self.lu_sub_solver.output_vector = vec![0.0; aligned_size];
        self.lu_sub_solver.temporary_vector = vec![0.0; aligned_size];
        self.lu_sub_solver.multiplicand_vector = vec![0.0; aligned_size];

        self.sub_solver_matrix.matrix_values = vec![0.0; matrix_size];
        self.sub_solver_matrix.desired_vector = vec![0.0; aligned_size];
        self.sub_solver_matrix.result_vector = vec![0.0; aligned_size];

        self.inverse_matrix.matrix_values = vec![0.0; matrix_size];
        self.inverse_matrix.desired_vector = vec![0.0; aligned_size];
        self.inverse_matrix.result_vector = vec![0.0; aligned_size];
    }

    pub fn initialize_and_solve(
        &mut self,
        matrix: &[f32],
        desired_vector: &[f32],
        result_vector: &mut [f32],
        variable_count: i32,
        initial_active_count: i32,
    ) -> ResultCode {
        self.variable_count = variable_count;
        self.aligned_size = ((self.variable_count + AlignedRowOperations::BLOCK_SIZE - 1) as u32
            & AlignedRowOperations::BLOCK_MASK) as i32;

        self.allocate_memory();

        self.active_count = 0;
        self.first_ignored_index = 0;
        self.solver_epsilon = 1E-7;
        self.gauss_epsilon = self.solver_epsilon;
        self.test_epsilon = self.solver_epsilon * 1000.0f32;
        self.sub_solver_status = SubSolverStatus::Usable;
        self.max_step_length = 10000.0;

        self.lu_sub_solver.aligned_row_length = self.aligned_size;
        self.lu_sub_solver.sub_size = 0;
        self.lu_sub_solver.matrix_epsilon = self.solver_epsilon * 10.0f32;

        self.sub_solver_matrix.matrix_epsilon = self.gauss_epsilon;

        self.inverse_matrix.matrix_epsilon = self.solver_epsilon;

        self.full_solver_matrix.columns = variable_count;
        self.full_solver_matrix.aligned_row_length = self.aligned_size;
        self.full_solver_matrix.matrix_epsilon = self.solver_epsilon;

        for variable_index in 0..self.aligned_size {
            self.actives_inactives_ignored[variable_index as usize] = variable_index;
            result_vector[variable_index as usize] = 0.0;
            self.acceleration[variable_index as usize] = -desired_vector[variable_index as usize];
        }

        self.full_matrix = matrix.to_vec();
        self.full_desired_vector = desired_vector.to_vec();
        self.full_result_vector = result_vector.to_vec();

        self.first_permute_index = 0;
        self.second_permute_index = 0;
        self.first_permute_ignored = 0;
        self.second_permute_ignored = 0;

        self.startup_setup(initial_active_count);
        let result = self.solve();

        result_vector.copy_from_slice(&self.full_result_vector);
        result
    }

    fn decrement_sub_solver(&mut self, sub_index: i32) {
        if self.sub_solver_status == SubSolverStatus::Usable {
            if self.lu_sub_solver.decrement_lu(sub_index) != ResultCode::Success {
                self.sub_solver_status = SubSolverStatus::JustFailed;
            }
        } else {
            self.lu_sub_solver.sub_size -= 1;
        }
    }

    fn increment_sub_solver(&mut self) {
        let mut active_index;
        let new_variable_full_index =
            self.actives_inactives_ignored[(self.active_count - 1) as usize];
        if self.sub_solver_status == SubSolverStatus::Usable {
            active_index = 0;
            while active_index < self.active_count {
                self.lu_sub_solver.u_matrix[(self.lu_sub_solver.sub_size
                    * self.lu_sub_solver.aligned_row_length
                    + active_index) as usize] = self.full_matrix[(new_variable_full_index
                    * self.aligned_size
                    + self.actives_inactives_ignored[active_index as usize])
                    as usize];
                active_index += 1;
            }
            active_index = 0;
            while active_index < self.active_count - 1 {
                self.lu_sub_solver.input_vector[active_index as usize] =
                    self.full_matrix[(self.aligned_size
                        * self.actives_inactives_ignored[active_index as usize]
                        + new_variable_full_index) as usize];
                active_index += 1;
            }
            if self.lu_sub_solver.increment_lu() != ResultCode::Success {
                self.sub_solver_status = SubSolverStatus::JustFailed;
            }
        } else {
            self.lu_sub_solver.sub_size += 1;
        }
    }

    fn do_a_little_random_permutation(&mut self) {
        if self.active_count < 2 {
            return;
        }

        self.first_permute_index += 1;
        self.second_permute_index += 2;

        while self.first_permute_index >= self.active_count {
            self.first_permute_index -= self.active_count;
        }
        while self.second_permute_index >= self.active_count {
            self.second_permute_index -= self.active_count;
        }
        self.swap_variables(self.first_permute_index, self.second_permute_index);

        self.first_permute_ignored += 1;
        self.second_permute_ignored += 2;

        let free_space = self.variable_count - self.first_ignored_index - 1;
        if free_space < 2 {
            return;
        }
        while self.first_permute_ignored >= free_space {
            self.first_permute_ignored -= free_space;
        }
        while self.second_permute_ignored >= free_space {
            self.second_permute_ignored -= free_space;
        }
        self.swap_variables(
            self.first_permute_ignored + self.first_ignored_index + 1,
            self.second_permute_ignored + self.first_ignored_index + 1,
        );
    }

    fn move_not_necessary_actives_to_inactives(&mut self) {
        let mut active_index = 0;
        while active_index < self.active_count {
            if self.full_result_vector
                [self.actives_inactives_ignored[active_index as usize] as usize]
                < self.solver_epsilon
            {
                self.full_result_vector
                    [self.actives_inactives_ignored[active_index as usize] as usize] = 0.0;
                self.swap_variables(active_index, self.active_count - 1);
                self.active_count -= 1;
                self.decrement_sub_solver(active_index);
                active_index -= 1;
            }
            active_index += 1;
        }
    }

    fn increase_step_count(&self, step_count: &mut i32) {
        *step_count += 1;
    }

    fn solve(&mut self) -> ResultCode {
        let mut full_index;
        let mut step_count = 0;
        let mut zero_step_count = 0;
        let mut did_real_step = false;
        let mut steps_to_stability_test = Self::NUMERIC_TEST_INTERVAL;

        let solver_epsilon = self.solver_epsilon;

        loop {
            if did_real_step {
                self.increase_step_count(&mut step_count);
            }
            if step_count > Self::MAX_STEPS {
                return ResultCode::Fault;
            }
            let mut limiting_variable = 0;

            let mut step;
            if steps_to_stability_test == 0 {
                if !self.numerical_stability_ok() {
                    step = SolverStep::PerformFullSetup;
                } else {
                    steps_to_stability_test = Self::NUMERIC_TEST_INTERVAL;
                    step = SolverStep::StabilityTested;
                }
            } else {
                steps_to_stability_test -= 1;
                step = SolverStep::StabilityTested;
            }

            while step == SolverStep::PerformFullSetup || step == SolverStep::StabilityTested {
                if step == SolverStep::PerformFullSetup {
                    self.increase_step_count(&mut step_count);
                    if step_count > Self::MAX_STEPS {
                        return ResultCode::Fault;
                    }
                    zero_step_count = 0;
                    if self.full_setup() == ResultCode::Fault {
                        return ResultCode::Fault;
                    }
                    steps_to_stability_test = Self::NUMERIC_TEST_INTERVAL;
                }

                if self.first_ignored_index >= self.variable_count {
                    return ResultCode::Success;
                }

                let ignored_full_index =
                    self.actives_inactives_ignored[self.first_ignored_index as usize] as usize;

                if (self.sub_solver_status as i32) > (SubSolverStatus::Usable as i32) {
                    if (self.sub_solver_status == SubSolverStatus::Unusable) && did_real_step {
                        self.do_a_little_random_permutation();
                        if self.setup_lu_solver() == ResultCode::Success {
                            self.sub_solver_status = SubSolverStatus::Usable;
                        }
                    } else {
                        self.sub_solver_status = SubSolverStatus::Unusable;
                    }
                }

                if self.acceleration[ignored_full_index].abs() < solver_epsilon {
                    limiting_variable = self.first_ignored_index;
                    if self.full_result_vector[ignored_full_index].abs() < solver_epsilon {
                        step = SolverStep::MoveIgnoredToInactive;
                    } else {
                        step = SolverStep::MoveIgnoredToActive;
                    }
                    continue;
                }

                if self.acceleration[ignored_full_index] < 0.0 {
                    let mut smallest_step;

                    if self.calculate_step_direction() == ResultCode::Fault {
                        step = SolverStep::PerformFullSetup;
                        continue;
                    }
                    self.delta_result[ignored_full_index] = 1.0;

                    self.calculate_non_active_delta_acceleration();

                    let mut sub_index = 0;
                    while sub_index < self.active_count {
                        let active_full_index = self.actives_inactives_ignored[sub_index as usize];
                        self.delta_acceleration[active_full_index as usize] = 0.0;
                        sub_index += 1;
                    }

                    if -self.acceleration[ignored_full_index]
                        < self.delta_acceleration[ignored_full_index] * self.max_step_length
                    {
                        smallest_step = -self.acceleration[ignored_full_index]
                            / self.delta_acceleration[ignored_full_index];
                        limiting_variable = self.first_ignored_index;
                    } else {
                        limiting_variable = -1;
                        smallest_step = NumericLimits::DOUBLE_MAX;
                    }

                    let mut limiting_variable_found = false;
                    sub_index = 0;
                    while sub_index < self.active_count {
                        full_index = self.actives_inactives_ignored[sub_index as usize] as usize;
                        let delta_result = self.delta_result[full_index];
                        if delta_result < -solver_epsilon {
                            let local_step = -self.full_result_vector[full_index] / delta_result;
                            if (local_step.abs() < solver_epsilon)
                                && (self.full_result_vector[full_index] < solver_epsilon)
                            {
                                limiting_variable = sub_index;
                                smallest_step = local_step;
                                limiting_variable_found = true;
                                break;
                            }
                            if local_step < smallest_step + solver_epsilon {
                                smallest_step = local_step;
                                limiting_variable = sub_index;
                            }
                        }
                        sub_index += 1;
                    }

                    if !limiting_variable_found {
                        sub_index = self.active_count;
                        while sub_index < self.first_ignored_index {
                            full_index =
                                self.actives_inactives_ignored[sub_index as usize] as usize;
                            let delta_acceleration = self.delta_acceleration[full_index];
                            if delta_acceleration < -self.solver_epsilon {
                                let local_step =
                                    -self.acceleration[full_index] / delta_acceleration;
                                if local_step < smallest_step - solver_epsilon {
                                    smallest_step = local_step;
                                    limiting_variable = sub_index;
                                }
                            }
                            sub_index += 1;
                        }

                        if smallest_step < 0.0 {
                            smallest_step = 0.0;
                        }

                        if limiting_variable < 0 {
                            return ResultCode::Fault;
                        }
                    }

                    if smallest_step > self.max_step_length {
                        step = SolverStep::PerformFullSetup;
                        continue;
                    }
                    if smallest_step < self.solver_epsilon {
                        zero_step_count += 1;
                        if zero_step_count > (self.variable_count >> 1) + 2 {
                            step = SolverStep::PerformFullSetup;
                            continue;
                        }
                    } else {
                        zero_step_count = 0;
                    }
                    did_real_step = true;
                    self.update_step_values(smallest_step);

                    if limiting_variable < self.active_count {
                        let limiting_full_index =
                            self.actives_inactives_ignored[limiting_variable as usize];
                        self.full_result_vector[limiting_full_index as usize] = 0.0;
                        self.active_count -= 1;
                        self.swap_variables(self.active_count, limiting_variable);
                        self.decrement_sub_solver(limiting_variable);
                        step = SolverStep::NextStep;
                        continue;
                    }
                    if limiting_variable < self.first_ignored_index {
                        if smallest_step > self.solver_epsilon {
                            self.move_not_necessary_actives_to_inactives();
                        }

                        let limiting_full_index =
                            self.actives_inactives_ignored[limiting_variable as usize];
                        self.acceleration[limiting_full_index as usize] = 0.0;
                        self.swap_variables(self.active_count, limiting_variable);
                        self.active_count += 1;
                        self.increment_sub_solver();
                        step = SolverStep::NextStep;
                        continue;
                    }
                    step = SolverStep::MoveIgnoredToActive;
                    continue;
                }
                step = SolverStep::MoveIgnoredToInactive;
            }

            if step == SolverStep::MoveIgnoredToActive {
                self.move_not_necessary_actives_to_inactives();
                let limiting_full_index =
                    self.actives_inactives_ignored[limiting_variable as usize] as usize;
                self.acceleration[limiting_full_index] = 0.0;
                if self.full_result_vector[limiting_full_index] < 0.0 {
                    self.full_result_vector[limiting_full_index] = 0.0;
                }
                self.swap_variables(self.active_count, limiting_variable);
                self.first_ignored_index += 1;
                self.active_count += 1;
                if self.first_ignored_index < self.variable_count {
                    self.increment_sub_solver();
                } else {
                    steps_to_stability_test = 0;
                }
            } else if step == SolverStep::MoveIgnoredToInactive {
                did_real_step = false;
                let ignored_index =
                    self.actives_inactives_ignored[self.first_ignored_index as usize] as usize;

                self.full_result_vector[ignored_index] = 0.0;
                if self.acceleration[ignored_index] < 0.0 {
                    self.acceleration[ignored_index] = 0.0;
                }
                self.first_ignored_index += 1;
                if self.first_ignored_index >= self.variable_count {
                    steps_to_stability_test = 0;
                }
            }
        }
    }

    fn swap_variables(&mut self, first_sub_index: i32, second_sub_index: i32) {
        let second_full_index = self.actives_inactives_ignored[second_sub_index as usize];
        let first_full_index = self.actives_inactives_ignored[first_sub_index as usize];
        self.actives_inactives_ignored[first_sub_index as usize] = second_full_index;
        self.actives_inactives_ignored[second_sub_index as usize] = first_full_index;
    }

    fn update_step_values(&mut self, step_size: f32) {
        let mut variable_index = 0;
        while variable_index < self.variable_count {
            let index = variable_index as usize;
            self.acceleration[index] += step_size * self.delta_acceleration[index];
            self.full_result_vector[index] += step_size * self.delta_result[index];
            variable_index += 1;
        }

        variable_index = self.active_count;
        while variable_index < self.first_ignored_index {
            let full_index = self.actives_inactives_ignored[variable_index as usize] as usize;
            if self.acceleration[full_index] < 0.0 {
                self.acceleration[full_index] = 0.0;
            }
            variable_index += 1;
        }
        variable_index = 0;
        while variable_index < self.active_count {
            let full_index = self.actives_inactives_ignored[variable_index as usize] as usize;
            if self.full_result_vector[full_index] < 0.0 {
                self.full_result_vector[full_index] = 0.0;
            }
            variable_index += 1;
        }
    }

    fn calculate_step_direction(&mut self) -> ResultCode {
        let mut sub_index;
        let mut active_index;
        sub_index = 0;
        while sub_index < self.aligned_size {
            self.delta_result[sub_index as usize] = 0.0;
            sub_index += 1;
        }

        if self.active_count == 0 {
            return ResultCode::Success;
        }

        let result;

        if self.sub_solver_status == SubSolverStatus::Usable {
            let ignored_index = self.actives_inactives_ignored[self.first_ignored_index as usize];

            active_index = 0;
            while active_index < self.active_count {
                let full_index = self.actives_inactives_ignored[active_index as usize];
                self.lu_sub_solver.input_vector[active_index as usize] =
                    -self.full_matrix[(full_index * self.aligned_size + ignored_index) as usize];
                active_index += 1;
            }
            self.lu_sub_solver.solve_linear_equation();
            result = ResultCode::Success;
        } else {
            self.sub_solver_matrix.columns = self.active_count;
            self.sub_solver_matrix.calculate_aligned_row_length();
            let ignored_index = self.actives_inactives_ignored[self.first_ignored_index as usize];

            sub_index = 0;
            while sub_index < self.active_count {
                let full_index = self.actives_inactives_ignored[sub_index as usize];
                self.sub_solver_matrix.desired_vector[sub_index as usize] =
                    -self.full_matrix[(full_index * self.aligned_size + ignored_index) as usize];

                let mut column = 0;
                while column < self.active_count {
                    let column_full_index = self.actives_inactives_ignored[column as usize];
                    self.sub_solver_matrix.matrix_values[(sub_index
                        * self.sub_solver_matrix.aligned_row_length
                        + column)
                        as usize] = self.full_matrix
                        [(full_index * self.aligned_size + column_full_index) as usize];
                    column += 1;
                }
                sub_index += 1;
            }
            result = self.sub_solver_matrix.solve();
            sub_index = 0;
            while sub_index < self.active_count {
                self.lu_sub_solver.output_vector[sub_index as usize] =
                    self.sub_solver_matrix.result_vector[sub_index as usize];
                sub_index += 1;
            }
        }

        sub_index = 0;
        while sub_index < self.active_count {
            self.delta_result[self.actives_inactives_ignored[sub_index as usize] as usize] =
                self.lu_sub_solver.output_vector[sub_index as usize];
            sub_index += 1;
        }

        self.delta_result
            [self.actives_inactives_ignored[self.first_ignored_index as usize] as usize] = 1.0;

        result
    }

    fn setup_lu_solver(&mut self) -> ResultCode {
        let mut active_index = 0;
        while active_index < self.active_count {
            let full_index = self.actives_inactives_ignored[active_index as usize];
            self.lu_sub_solver.input_vector[active_index as usize] =
                self.full_desired_vector[full_index as usize];
            let source_start = full_index * self.aligned_size;
            let target_start = active_index * self.lu_sub_solver.aligned_row_length;
            for column in 0..self.active_count {
                let column_full_index = self.actives_inactives_ignored[column as usize];
                self.lu_sub_solver.u_matrix[(target_start + column) as usize] =
                    self.full_matrix[(source_start + column_full_index) as usize];
            }
            active_index += 1;
        }

        self.lu_sub_solver.lu_decomposition_with_pivoting()
    }

    fn sort_actives_by_result_descending(&mut self) {
        let mut current_index = 0;
        let mut next_index;
        loop {
            next_index = current_index + 1;
            if next_index >= self.active_count {
                break;
            }
            if self.full_result_vector
                [self.actives_inactives_ignored[current_index as usize] as usize]
                < self.full_result_vector
                    [self.actives_inactives_ignored[next_index as usize] as usize]
            {
                self.swap_variables(current_index, next_index);
                let mut back_index = current_index;
                while (back_index > 0)
                    && (self.full_result_vector
                        [self.actives_inactives_ignored[(back_index - 1) as usize] as usize]
                        < self.full_result_vector
                            [self.actives_inactives_ignored[back_index as usize] as usize])
                {
                    self.swap_variables(back_index, back_index - 1);
                    back_index -= 1;
                }
            }
            current_index = next_index;
        }
    }

    fn calculate_setup_values(&mut self) {
        std::mem::swap(
            &mut self.full_solver_matrix.matrix_values,
            &mut self.full_matrix,
        );
        std::mem::swap(
            &mut self.full_solver_matrix.result_vector,
            &mut self.reset_acceleration,
        );
        std::mem::swap(
            &mut self.full_solver_matrix.desired_vector,
            &mut self.reset_result,
        );
        self.full_solver_matrix.multiply_aligned();
        std::mem::swap(
            &mut self.full_solver_matrix.desired_vector,
            &mut self.reset_result,
        );
        std::mem::swap(
            &mut self.full_solver_matrix.result_vector,
            &mut self.reset_acceleration,
        );
        std::mem::swap(
            &mut self.full_solver_matrix.matrix_values,
            &mut self.full_matrix,
        );

        let mut variable_index = 0;
        while variable_index < self.variable_count {
            self.reset_acceleration[variable_index as usize] -=
                self.full_desired_vector[variable_index as usize];
            variable_index += 1;
        }

        variable_index = 0;
        while variable_index < self.active_count {
            self.reset_acceleration
                [self.actives_inactives_ignored[variable_index as usize] as usize] = 0.0;
            variable_index += 1;
        }

        variable_index = self.variable_count - 1;
        while variable_index >= 0 {
            self.acceleration[variable_index as usize] =
                self.reset_acceleration[variable_index as usize];
            self.full_result_vector[variable_index as usize] =
                self.reset_result[variable_index as usize];
            variable_index -= 1;
        }
    }

    fn startup_setup(&mut self, initial_active_count: i32) {
        self.active_count = initial_active_count;
        self.first_ignored_index = initial_active_count;
        self.lu_sub_solver.sub_size = self.active_count;

        let mut variable_index;
        variable_index = 0;
        while variable_index < self.aligned_size {
            self.reset_result[variable_index as usize] = 0.0;
            variable_index += 1;
        }
        if self.setup_lu_solver() == ResultCode::Success {
            self.sub_solver_status = SubSolverStatus::Usable;

            let mut fast_setup_failed = false;
            let mut repeat_solve = true;
            while repeat_solve {
                repeat_solve = false;
                self.lu_sub_solver.solve_linear_equation();
                variable_index = 0;
                while variable_index < self.active_count {
                    let full_index = self.actives_inactives_ignored[variable_index as usize];
                    self.reset_result[full_index as usize] =
                        self.lu_sub_solver.output_vector[variable_index as usize];
                    variable_index += 1;
                }
                self.calculate_setup_values();

                variable_index = self.active_count - 1;
                while variable_index >= 0 {
                    let mut full_index = self.actives_inactives_ignored[variable_index as usize];
                    if self.full_result_vector[full_index as usize] < 0.0 {
                        self.full_result_vector[full_index as usize] = 0.0;
                        self.reset_result[full_index as usize] = 0.0;
                        self.active_count -= 1;
                        self.first_ignored_index -= 1;
                        self.swap_variables(self.active_count, variable_index);
                        self.decrement_sub_solver(variable_index);
                        if (self.sub_solver_status as i32) > (SubSolverStatus::Usable as i32) {
                            variable_index = 0;
                            while variable_index < self.variable_count {
                                self.acceleration[variable_index as usize] = 0.0;
                                self.full_result_vector[variable_index as usize] = 0.0;
                                variable_index += 1;
                            }
                            fast_setup_failed = true;
                        } else {
                            variable_index = 0;
                            while variable_index < self.active_count {
                                full_index =
                                    self.actives_inactives_ignored[variable_index as usize];
                                self.lu_sub_solver.input_vector[variable_index as usize] =
                                    self.full_desired_vector[full_index as usize];
                                variable_index += 1;
                            }
                            repeat_solve = true;
                        }
                        break;
                    }
                    variable_index -= 1;
                }
            }
            if !fast_setup_failed {
                return;
            }
        }
        self.active_count = 0;
        self.first_ignored_index = 0;
        self.lu_sub_solver.sub_size = 0;
    }

    fn full_setup(&mut self) -> ResultCode {
        let mut variable_index;
        self.lu_sub_solver.sub_size = self.active_count;

        variable_index = 0;
        while variable_index < self.aligned_size {
            self.reset_result[variable_index as usize] = 0.0;
            variable_index += 1;
        }

        self.do_a_little_random_permutation();
        if self.setup_lu_solver() == ResultCode::Success {
            self.sub_solver_status = SubSolverStatus::Usable;
            self.lu_sub_solver.solve_linear_equation();
            variable_index = 0;
            while variable_index < self.active_count {
                let full_index = self.actives_inactives_ignored[variable_index as usize];
                self.reset_result[full_index as usize] =
                    self.lu_sub_solver.output_vector[variable_index as usize];
                variable_index += 1;
            }
        } else {
            self.sub_solver_status = SubSolverStatus::JustFailed;

            self.sort_actives_by_result_descending();
            self.do_a_little_random_permutation();

            self.sub_solver_matrix.columns = self.active_count;
            self.sub_solver_matrix.calculate_aligned_row_length();

            variable_index = 0;
            while variable_index < self.active_count {
                let full_index = self.actives_inactives_ignored[variable_index as usize];
                self.sub_solver_matrix.desired_vector[variable_index as usize] =
                    self.full_desired_vector[full_index as usize];

                let mut column = 0;
                while column < self.active_count {
                    let column_full_index = self.actives_inactives_ignored[column as usize];
                    self.sub_solver_matrix.matrix_values[(variable_index
                        * self.sub_solver_matrix.aligned_row_length
                        + column)
                        as usize] = self.full_matrix
                        [(full_index * self.aligned_size + column_full_index) as usize];
                    column += 1;
                }
                variable_index += 1;
            }
            let result = self.sub_solver_matrix.solve();

            if result != ResultCode::Success {
                return result;
            }

            variable_index = 0;
            while variable_index < self.active_count {
                let full_index = self.actives_inactives_ignored[variable_index as usize];
                self.reset_result[full_index as usize] =
                    self.sub_solver_matrix.result_vector[variable_index as usize];
                variable_index += 1;
            }
        }

        self.calculate_setup_values();

        if self.full_setup_test_ranges() > 0 {
            return self.full_setup();
        }

        ResultCode::Success
    }

    fn move_variable_to_end(&mut self, sub_index: i32) {
        let mut position = sub_index + 1;
        while position < self.variable_count {
            self.swap_variables(position - 1, position);
            position += 1;
        }
    }

    fn full_setup_test_ranges(&mut self) -> i32 {
        let mut illegal_variable_count = 0;
        let mut sub_index;
        sub_index = 0;
        while sub_index < self.active_count {
            let full_index = self.actives_inactives_ignored[sub_index as usize] as usize;
            if self.full_result_vector[full_index] < self.solver_epsilon {
                if self.full_result_vector[full_index] > -self.solver_epsilon {
                    self.full_result_vector[full_index] = 0.0;
                    self.swap_variables(sub_index, self.active_count - 1);
                } else {
                    self.move_variable_to_end(sub_index);
                    illegal_variable_count += 1;
                    self.first_ignored_index -= 1;
                }
                sub_index -= 1;
                self.active_count -= 1;
                self.lu_sub_solver.sub_size -= 1;
                self.sub_solver_status = SubSolverStatus::Unusable;
            }
            sub_index += 1;
        }
        sub_index = self.active_count;
        while sub_index < self.first_ignored_index {
            if self.acceleration[self.actives_inactives_ignored[sub_index as usize] as usize] < 0.0
            {
                self.move_variable_to_end(sub_index);
                sub_index -= 1;
                self.first_ignored_index -= 1;
            }
            sub_index += 1;
        }
        illegal_variable_count
    }
}

impl Default for LinearConstraintSolver {
    fn default() -> LinearConstraintSolver {
        LinearConstraintSolver::new()
    }
}
