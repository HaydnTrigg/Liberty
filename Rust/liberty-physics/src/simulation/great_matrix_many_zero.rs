use crate::simulation::*;
use crate::utility::*;

pub struct GreatMatrixManyZero {
    pub matrix_epsilon: f32,
    pub columns: i32,
    pub aligned_row_length: i32,
    pub matrix_values: Vec<f32>,
    pub desired_vector: Vec<f32>,
    pub result_vector: Vec<f32>,
}

impl GreatMatrixManyZero {
    pub const STATIC_FRICTION_TEST_EPSILON: f32 = 0.00001;

    pub fn new() -> GreatMatrixManyZero {
        GreatMatrixManyZero {
            matrix_epsilon: 1.0 / 10E8,
            columns: 0,
            aligned_row_length: 0,
            matrix_values: Vec::new(),
            desired_vector: Vec::new(),
            result_vector: Vec::new(),
        }
    }

    pub fn calculate_aligned_row_length(&mut self) {
        self.aligned_row_length = ((self.columns + AlignedRowOperations::BLOCK_SIZE - 1) as u32
            & AlignedRowOperations::BLOCK_MASK) as i32;
    }

    pub fn check_inequality_row(&self, row: i32) -> ResultCode {
        let row_start = self.aligned_row_length * row;
        let mut left_side = 0.0f32;
        for column in 0..self.columns {
            left_side += self.result_vector[column as usize]
                * self.matrix_values[(row_start + column) as usize];
        }
        let tolerance =
            (self.desired_vector[row as usize] * Self::STATIC_FRICTION_TEST_EPSILON).abs();
        if left_side + tolerance >= self.desired_vector[row as usize] {
            ResultCode::Success
        } else {
            ResultCode::Fault
        }
    }

    pub fn add_multiple_of_row(&mut self, source_row: i32, target_row: i32, factor: f32) {
        let source_index = source_row * self.aligned_row_length + source_row;
        let target_index = target_row * self.aligned_row_length + source_row;

        AlignedRowOperations::add_multiple_row(
            &mut self.matrix_values,
            target_index,
            source_index,
            factor,
            self.columns - source_row,
            false,
        );
        self.desired_vector[target_row as usize] +=
            self.desired_vector[source_row as usize] * factor;
    }

    pub fn solve(&mut self) -> ResultCode {
        self.transform_to_upper_triangle();
        self.solve_upper_triangle()
    }

    pub fn find_pivot_in_column(&mut self, column: i32) {
        let mut best_value =
            self.matrix_values[(column * self.aligned_row_length + column) as usize].abs();
        let mut pivot_row = -1;
        let mut row = self.columns - 1;
        while row > column {
            let value = self.matrix_values[(row * self.aligned_row_length + column) as usize];
            if value.abs() > best_value {
                best_value = value.abs();
                pivot_row = row;
            }
            row -= 1;
        }
        if pivot_row >= 0 {
            self.exchange_rows(column, pivot_row);
        }
    }

    pub fn exchange_rows(&mut self, first_row: i32, second_row: i32) {
        AlignedRowOperations::exchange_rows(
            &mut self.matrix_values,
            second_row * self.aligned_row_length,
            first_row * self.aligned_row_length,
            self.columns,
            true,
        );

        self.desired_vector
            .swap(first_row as usize, second_row as usize);
    }

    pub fn transform_to_upper_triangle(&mut self) {
        let mut column = 0;
        while column < self.columns {
            self.find_pivot_in_column(column);
            let diagonal = self.matrix_values[(column * self.aligned_row_length + column) as usize];
            if diagonal.abs() < self.matrix_epsilon {
                column += 1;
                continue;
            }

            let negative_inverse_diagonal = -1.0f32 / diagonal;
            let mut row = column + 1;
            while row < self.columns {
                let below_diagonal =
                    self.matrix_values[(row * self.aligned_row_length + column) as usize];
                if below_diagonal.abs() > self.matrix_epsilon {
                    self.add_multiple_of_row(
                        column,
                        row,
                        below_diagonal * negative_inverse_diagonal,
                    );
                }
                row += 1;
            }
            column += 1;
        }
    }

    pub fn solve_upper_triangle(&mut self) -> ResultCode {
        let mut row = self.columns - 1;
        while row >= 0 {
            let mut value_index = row * self.aligned_row_length + self.columns - 1;

            let mut right_side = self.desired_vector[row as usize];
            let mut column = self.columns - 1;
            while column > row {
                right_side -=
                    self.desired_vector[column as usize] * self.matrix_values[value_index as usize];
                value_index -= 1;
                column -= 1;
            }
            let left_side = self.matrix_values[value_index as usize];
            if left_side.abs() < self.matrix_epsilon {
                if right_side.abs() < self.matrix_epsilon * 1000.0f32 {
                    self.desired_vector[row as usize] = 0.0;
                } else {
                    row = self.columns - 1;
                    while row >= 0 {
                        self.result_vector[row as usize] = 0.0;
                        row -= 1;
                    }
                    return ResultCode::Fault;
                }
            } else {
                self.desired_vector[row as usize] = right_side / left_side;
            }
            row -= 1;
        }

        row = 0;
        while row < self.columns {
            self.result_vector[row as usize] = self.desired_vector[row as usize];
            row += 1;
        }

        ResultCode::Success
    }

    pub fn fill_from_bigger_matrix(
        &mut self,
        big_matrix: &GreatMatrixManyZero,
        original_indices: &[i32],
        column_count: i32,
    ) {
        if column_count == 0 {
            return;
        }
        if original_indices[(column_count - 1) as usize] == column_count - 1 {
            for row in 0..column_count {
                let source_start = original_indices[row as usize] * big_matrix.aligned_row_length;
                let target_start = row * self.aligned_row_length;
                AlignedRowOperations::copy_row(
                    &mut self.matrix_values,
                    target_start,
                    &big_matrix.matrix_values,
                    source_start,
                    self.aligned_row_length,
                    true,
                );
                self.desired_vector[row as usize] =
                    big_matrix.desired_vector[original_indices[row as usize] as usize];
            }
        } else {
            for row in 0..column_count {
                let target_start = row * self.aligned_row_length;

                let source_start = original_indices[row as usize] * big_matrix.aligned_row_length;
                for column in 0..column_count {
                    self.matrix_values[(target_start + column) as usize] = big_matrix.matrix_values
                        [(source_start + original_indices[column as usize]) as usize];
                }
                self.desired_vector[row as usize] =
                    big_matrix.desired_vector[original_indices[row as usize] as usize];
            }
        }
    }

    pub fn multiply_aligned(&mut self) {
        for row in 0..self.columns {
            let mut left_side = 0.0f32;
            let row_start = row * self.aligned_row_length;
            for column in 0..self.columns {
                left_side += self.matrix_values[(row_start + column) as usize]
                    * self.desired_vector[column as usize];
            }
            self.result_vector[row as usize] = left_side;
        }
    }
}

impl Default for GreatMatrixManyZero {
    fn default() -> GreatMatrixManyZero {
        GreatMatrixManyZero::new()
    }
}
