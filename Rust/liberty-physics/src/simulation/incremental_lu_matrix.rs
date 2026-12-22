use crate::simulation::*;
use crate::utility::*;

#[derive(Default)]
pub struct IncrementalLuMatrix {
    pub matrix_epsilon: f32,
    pub l_matrix: Vec<f32>,
    pub u_matrix: Vec<f32>,
    pub input_vector: Vec<f32>,
    pub output_vector: Vec<f32>,
    pub temporary_vector: Vec<f32>,
    pub multiplicand_vector: Vec<f32>,
    pub aligned_row_length: i32,
    pub sub_size: i32,
}

impl IncrementalLuMatrix {
    pub fn new() -> IncrementalLuMatrix {
        IncrementalLuMatrix::default()
    }

    pub fn normalize_row_l(&mut self, row: i32) -> ResultCode {
        let row_start = row * self.aligned_row_length;
        let diagonal = self.l_matrix[(row_start + row) as usize];
        if diagonal.abs() < self.matrix_epsilon {
            return ResultCode::Fault;
        }
        let inverse_diagonal = 1.0f32 / diagonal;

        AlignedRowOperations::multiply_row(
            &mut self.l_matrix,
            row_start,
            inverse_diagonal,
            self.sub_size,
            false,
        );

        self.l_matrix[(row_start + row) as usize] = 1.0;
        ResultCode::Success
    }

    pub fn normalize_row(&mut self, row: i32) -> ResultCode {
        let row_start = row * self.aligned_row_length;
        let diagonal = self.u_matrix[(row_start + row) as usize];
        if diagonal.abs() < self.matrix_epsilon {
            return ResultCode::Fault;
        }
        let inverse_diagonal = 1.0f32 / diagonal;
        AlignedRowOperations::multiply_row(
            &mut self.l_matrix,
            row_start,
            inverse_diagonal,
            self.sub_size,
            false,
        );
        AlignedRowOperations::multiply_row(
            &mut self.u_matrix,
            row_start + row + 1,
            inverse_diagonal,
            self.sub_size - row - 1,
            false,
        );

        self.u_matrix[(row_start + row) as usize] = 1.0;
        ResultCode::Success
    }

    pub fn exchange_rows_lu(&mut self, pivot_column: i32, other_row: i32) {
        let pivot_row_start = pivot_column * self.aligned_row_length;
        let other_row_start = other_row * self.aligned_row_length;

        AlignedRowOperations::exchange_rows(
            &mut self.u_matrix,
            pivot_row_start + pivot_column,
            other_row_start + pivot_column,
            self.sub_size - pivot_column,
            false,
        );
        AlignedRowOperations::exchange_rows(
            &mut self.l_matrix,
            pivot_row_start,
            other_row_start,
            self.sub_size,
            false,
        );
    }

    pub fn pivot_search_lu(&mut self, column: i32) {
        let mut biggest = self.u_matrix[(column * self.aligned_row_length + column) as usize].abs();
        let mut pivot_row = column;

        let mut row = self.sub_size - 1;
        while row > column {
            let value = self.u_matrix[(row * self.aligned_row_length + column) as usize].abs();
            if value > biggest {
                pivot_row = row;
                biggest = value;
            }
            row -= 1;
        }

        if pivot_row != column {
            self.exchange_rows_lu(column, pivot_row);
        }
    }

    pub fn add_negative_row_to_row_lu(&mut self, pivot_row: i32, target_row: i32, factor: f32) {
        let pivot_row_start = pivot_row * self.aligned_row_length;
        let target_row_start = target_row * self.aligned_row_length;

        AlignedRowOperations::add_multiple_row(
            &mut self.u_matrix,
            target_row_start + pivot_row + 1,
            pivot_row_start + pivot_row + 1,
            -factor,
            self.sub_size - pivot_row - 1,
            false,
        );
        AlignedRowOperations::add_multiple_row(
            &mut self.l_matrix,
            target_row_start,
            pivot_row_start,
            -factor,
            self.sub_size,
            false,
        );
        self.u_matrix[(target_row_start + pivot_row) as usize] = 0.0;
    }

    pub fn subtract_row_l(&mut self, source_row: i32, target_row: i32, factor: f32) {
        let source_row_start = source_row * self.aligned_row_length;
        let target_row_start = target_row * self.aligned_row_length;
        AlignedRowOperations::add_multiple_row(
            &mut self.l_matrix,
            target_row_start,
            source_row_start,
            -factor,
            self.sub_size,
            false,
        );

        self.l_matrix[(target_row_start + source_row) as usize] = 0.0;
    }

    pub fn lu_decomposition_with_pivoting(&mut self) -> ResultCode {
        if self.sub_size == 0 {
            return ResultCode::Success;
        }

        let mut row = self.sub_size - 1;
        while row >= 0 {
            let row_start = row * self.aligned_row_length;
            AlignedRowOperations::set_row_to_zero(
                &mut self.l_matrix,
                row_start,
                self.sub_size,
                false,
            );
            self.l_matrix[(row_start + row) as usize] = 1.0;
            row -= 1;
        }

        let mut next_row = 1;
        while next_row < self.sub_size {
            let pivot_index = next_row - 1;
            self.pivot_search_lu(pivot_index);
            if self.normalize_row(pivot_index) == ResultCode::Fault {
                return ResultCode::Fault;
            }

            let mut eliminated_row = self.sub_size - 1;
            while eliminated_row >= next_row {
                let factor = self.u_matrix
                    [(eliminated_row * self.aligned_row_length + pivot_index) as usize];
                if factor != 0.0 {
                    self.add_negative_row_to_row_lu(pivot_index, eliminated_row, factor);
                }
                eliminated_row -= 1;
            }
            next_row += 1;
        }
        if self.normalize_row(self.sub_size - 1) == ResultCode::Fault {
            return ResultCode::Fault;
        }
        ResultCode::Success
    }

    pub fn increment_lu(&mut self) -> ResultCode {
        let mut row = self.sub_size - 1;
        while row >= 0 {
            let original_index = row;
            self.multiplicand_vector[row as usize] = self.input_vector[original_index as usize];
            row -= 1;
        }

        self.multiply_vector_with_l();

        row = self.sub_size - 1;
        while row >= 0 {
            self.u_matrix[(row * self.aligned_row_length + self.sub_size) as usize] =
                self.temporary_vector[row as usize];
            row -= 1;
        }

        row = self.sub_size - 1;
        while row >= 0 {
            self.l_matrix[(row * self.aligned_row_length + self.sub_size) as usize] = 0.0;
            row -= 1;
        }
        AlignedRowOperations::set_row_to_zero(
            &mut self.l_matrix,
            self.sub_size * self.aligned_row_length,
            self.sub_size,
            false,
        );

        self.l_matrix[(self.sub_size * self.aligned_row_length + self.sub_size) as usize] = 1.0;

        let last_row_start = self.sub_size * self.aligned_row_length;

        self.sub_size += 1;
        row = 0;
        while row < self.sub_size - 1 {
            let factor = self.u_matrix[(last_row_start + row) as usize];
            self.add_negative_row_to_row_lu(row, self.sub_size - 1, factor);
            row += 1;
        }

        self.normalize_row(self.sub_size - 1)
    }

    pub fn decrement_lu(&mut self, mut deleted_index: i32) -> ResultCode {
        self.exchange_columns_l(deleted_index, self.sub_size - 1);
        self.exchange_columns_u(deleted_index, self.sub_size - 1);

        let mut row = self.sub_size - 2;
        while row > deleted_index {
            let factor = self.u_matrix[(row * self.aligned_row_length + deleted_index) as usize];
            if factor != 0.0 {
                self.add_negative_row_l(self.sub_size - 1, row, factor);
            }
            self.u_matrix[(row * self.aligned_row_length + deleted_index) as usize] = 0.0;
            row -= 1;
        }
        if self.normalize_row(deleted_index) != ResultCode::Success {
            self.add_negative_row_l(self.sub_size - 1, deleted_index, -1.0);
            self.u_matrix[(deleted_index * self.aligned_row_length + deleted_index) as usize] = 1.0;
        }

        row = deleted_index;
        while row < self.sub_size - 1 {
            let factor =
                self.u_matrix[((self.sub_size - 1) * self.aligned_row_length + row) as usize];
            if factor != 0.0 {
                self.add_negative_row_to_row_lu(row, self.sub_size - 1, factor);
            }
            row += 1;
        }

        if self.normalize_row_l(self.sub_size - 1) != ResultCode::Success {
            self.sub_size -= 1;
            return ResultCode::Fault;
        }

        deleted_index = self.sub_size - 1;
        row = deleted_index - 1;
        while row >= 0 {
            let factor = self.l_matrix[(row * self.aligned_row_length + deleted_index) as usize];
            if factor != 0.0 {
                self.subtract_row_l(deleted_index, row, factor);
            }
            row -= 1;
        }

        self.sub_size -= 1;
        ResultCode::Success
    }

    pub fn exchange_columns_l(&mut self, first_column: i32, second_column: i32) {
        let mut row = 0;
        while row < self.sub_size {
            self.l_matrix.swap(
                (row * self.aligned_row_length + first_column) as usize,
                (row * self.aligned_row_length + second_column) as usize,
            );
            row += 1;
        }
    }

    pub fn exchange_columns_u(&mut self, first_column: i32, second_column: i32) {
        let mut row = 0;
        while row < self.sub_size {
            self.u_matrix.swap(
                (row * self.aligned_row_length + first_column) as usize,
                (row * self.aligned_row_length + second_column) as usize,
            );
            row += 1;
        }
    }

    pub fn multiply_vector_with_l(&mut self) {
        let mut row = self.sub_size - 1;
        while row >= 0 {
            let sum = AlignedRowOperations::large_dot_product(
                &self.l_matrix,
                row * self.aligned_row_length,
                &self.multiplicand_vector,
                0,
                self.sub_size,
                true,
            );
            self.temporary_vector[row as usize] = sum;
            row -= 1;
        }
    }

    pub fn solve_vector_with_u(&mut self) {
        let mut row = self.sub_size - 1;
        while row >= 0 {
            let mut left_sum = 0.0f32;
            let mut column = self.sub_size - 1;
            while column > row {
                left_sum += self.u_matrix[(row * self.aligned_row_length + column) as usize]
                    * self.temporary_vector[column as usize];
                column -= 1;
            }
            let result = self.temporary_vector[row as usize] - left_sum;
            self.temporary_vector[row as usize] = result;
            self.output_vector[row as usize] = result;
            row -= 1;
        }
    }

    pub fn solve_linear_equation(&mut self) {
        let mut row = self.sub_size - 1;
        while row >= 0 {
            self.multiplicand_vector[row as usize] = self.input_vector[row as usize];
            row -= 1;
        }
        self.multiply_vector_with_l();
        self.solve_vector_with_u();
    }

    pub fn add_negative_row_l(&mut self, source_row: i32, target_row: i32, factor: f32) {
        let source_row_start = source_row * self.aligned_row_length;
        let target_row_start = target_row * self.aligned_row_length;

        AlignedRowOperations::add_multiple_row(
            &mut self.l_matrix,
            target_row_start,
            source_row_start,
            -factor,
            self.sub_size,
            false,
        );
    }
}
