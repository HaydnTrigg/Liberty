use super::{CoordinateIndex, FixedArray3, FloatPoint};

#[derive(Clone, Copy, Debug, Default)]
pub struct TransformMatrix {
    pub rows: FixedArray3<FloatPoint>,
    pub translation: FloatPoint,
}

impl TransformMatrix {
    pub fn get_element(&self, row: i32, column: i32) -> f32 {
        self.rows[row as usize].coordinates[column as usize]
    }

    pub fn set_element(&mut self, row: i32, column: i32, value: f32) {
        self.rows[row as usize].coordinates[column as usize] = value;
    }

    pub fn inverse_transform_point(&self, point: &FloatPoint, result: &mut FloatPoint) {
        let offset_x = point.coordinates[0] - self.translation.coordinates[0];
        let offset_y = point.coordinates[1] - self.translation.coordinates[1];
        let offset_z = point.coordinates[2] - self.translation.coordinates[2];

        result.coordinates[0] = self.get_element(0, 0) * offset_x
            + self.get_element(1, 0) * offset_y
            + self.get_element(2, 0) * offset_z;
        result.coordinates[1] = self.get_element(0, 1) * offset_x
            + self.get_element(1, 1) * offset_y
            + self.get_element(2, 1) * offset_z;
        result.coordinates[2] = self.get_element(0, 2) * offset_x
            + self.get_element(1, 2) * offset_y
            + self.get_element(2, 2) * offset_z;
    }

    pub fn transform_vector(&self, vector: &FloatPoint, result: &mut FloatPoint) {
        let x = self.get_element(0, 0) * vector.coordinates[0]
            + self.get_element(0, 1) * vector.coordinates[1]
            + self.get_element(0, 2) * vector.coordinates[2];
        let y = self.get_element(1, 0) * vector.coordinates[0]
            + self.get_element(1, 1) * vector.coordinates[1]
            + self.get_element(1, 2) * vector.coordinates[2];
        let z = self.get_element(2, 0) * vector.coordinates[0]
            + self.get_element(2, 1) * vector.coordinates[1]
            + self.get_element(2, 2) * vector.coordinates[2];
        result.coordinates[0] = x;
        result.coordinates[1] = y;
        result.coordinates[2] = z;
    }

    pub fn inverse_transform_vector(&self, vector: &FloatPoint, result: &mut FloatPoint) {
        let x = self.get_element(0, 0) * vector.coordinates[0]
            + self.get_element(1, 0) * vector.coordinates[1]
            + self.get_element(2, 0) * vector.coordinates[2];
        let y = self.get_element(0, 1) * vector.coordinates[0]
            + self.get_element(1, 1) * vector.coordinates[1]
            + self.get_element(2, 1) * vector.coordinates[2];
        let z = self.get_element(0, 2) * vector.coordinates[0]
            + self.get_element(1, 2) * vector.coordinates[1]
            + self.get_element(2, 2) * vector.coordinates[2];
        result.coordinates[0] = x;
        result.coordinates[1] = y;
        result.coordinates[2] = z;
    }

    pub fn transform_point(&self, point: &FloatPoint, result: &mut FloatPoint) {
        let mut component = point.coordinates[0];
        let mut result_x = component * self.get_element(0, 0);
        let mut result_y = component * self.get_element(1, 0);
        let mut result_z = component * self.get_element(2, 0);
        let mut product;
        let mut y_product;
        component = point.coordinates[1];
        product = component * self.get_element(0, 1);
        y_product = component * self.get_element(1, 1);
        result_x += product;
        product = component * self.get_element(2, 1);
        result_y += y_product;
        result_z += product;
        component = point.coordinates[2];
        product = component * self.get_element(0, 2);
        y_product = component * self.get_element(1, 2);
        result_x += product;
        product = component * self.get_element(2, 2);
        result_y += y_product;
        result_z += product;
        result_x += self.translation.coordinates[0];
        result_y += self.translation.coordinates[1];
        result_z += self.translation.coordinates[2];
        result.coordinates[0] = result_x;
        result.coordinates[1] = result_y;
        result.coordinates[2] = result_z;
    }

    pub fn inverse_multiply_rotation(&self, other: &TransformMatrix, result: &mut TransformMatrix) {
        let mut columns: FixedArray3<FloatPoint> = Default::default();
        self.get_column(CoordinateIndex::X, &mut columns[0]);
        self.get_column(CoordinateIndex::Y, &mut columns[1]);
        self.get_column(CoordinateIndex::Z, &mut columns[2]);
        for column in columns.iter_mut() {
            let vector = *column;
            other.inverse_transform_vector(&vector, column);
        }
        result.rows[0].set(&columns[0]);
        result.rows[1].set(&columns[1]);
        result.rows[2].set(&columns[2]);
    }

    pub fn multiply_rotation(&self, other: &TransformMatrix, result: &mut TransformMatrix) {
        let mut rows: FixedArray3<FloatPoint> = Default::default();
        for (row_index, row) in rows.iter_mut().enumerate() {
            other.inverse_transform_vector(&self.rows[row_index], row);
        }
        result.rows[0].set(&rows[0]);
        result.rows[1].set(&rows[1]);
        result.rows[2].set(&rows[2]);
    }

    pub fn multiply_transform(&self, other: &TransformMatrix, result: &mut TransformMatrix) {
        let mut rotated_translation = FloatPoint::default();
        self.transform_vector(&other.translation, &mut rotated_translation);
        self.multiply_rotation(other, result);
        result
            .translation
            .add(&self.translation, &rotated_translation);
    }

    pub fn inverse_multiply_transform(
        &self,
        other: &TransformMatrix,
        result: &mut TransformMatrix,
    ) {
        let translation_difference = other.translation - self.translation;
        self.inverse_transform_vector(&translation_difference, &mut result.translation);
        self.inverse_multiply_rotation(other, result);
    }

    pub fn get_column(&self, axis: CoordinateIndex, column: &mut FloatPoint) {
        column.coordinates[0] = self.get_element(0, axis as i32);
        column.coordinates[1] = self.get_element(1, axis as i32);
        column.coordinates[2] = self.get_element(2, axis as i32);
    }

    pub fn set_identity(&mut self) {
        *self = TransformMatrix::default();
        self.set_element(0, 0, 1.0);
        self.set_element(1, 1, 1.0);
        self.set_element(2, 2, 1.0);
    }

    pub fn set_orthonormal_inverse(&mut self, source: &TransformMatrix) {
        self.set_element(0, 0, source.get_element(0, 0));
        self.set_element(1, 1, source.get_element(1, 1));
        self.set_element(2, 2, source.get_element(2, 2));
        for row in 1..3 {
            for column in 0..row {
                let lower_element = source.get_element(row, column);
                self.set_element(row, column, source.get_element(column, row));
                self.set_element(column, row, lower_element);
            }
        }

        let mut rotated_translation = FloatPoint::default();
        self.transform_vector(&source.translation, &mut rotated_translation);
        self.translation.set_negative(&rotated_translation);
    }
}
