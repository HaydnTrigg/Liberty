use liberty_engine::mathematics::Vector;

use super::{FixedArray3, FloatMath, NumericLimits, ResultCode};

#[derive(Clone, Copy, Debug, Default)]
pub struct FloatPoint {
    pub coordinates: FixedArray3<f32>,
    pub hesse_value: f32,
}

impl FloatPoint {
    pub fn get_client_data(&self) -> u32 {
        self.hesse_value.to_bits()
    }

    pub fn dot_product4(&self, other: &FloatPoint) -> f32 {
        self.coordinates[0] * other.coordinates[0]
            + self.coordinates[1] * other.coordinates[1]
            + self.coordinates[2] * other.coordinates[2]
            + self.hesse_value * other.hesse_value
    }

    pub fn set_line_wise_multiply4(&mut self, first: &FloatPoint, second: &FloatPoint) {
        let x = first.coordinates[0] * second.coordinates[0];
        let y = first.coordinates[1] * second.coordinates[1];
        let z = first.coordinates[2] * second.coordinates[2];
        let w = first.hesse_value * second.hesse_value;
        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z;
        self.hesse_value = w;
    }

    pub fn new(x: f32, y: f32, z: f32) -> FloatPoint {
        FloatPoint {
            coordinates: [x, y, z],
            hesse_value: 0.0,
        }
    }

    pub fn set_to_zero(&mut self) {
        self.coordinates[0] = 0.0;
        self.coordinates[1] = 0.0;
        self.coordinates[2] = 0.0;
    }

    pub fn set(&mut self, source: &FloatPoint) {
        let x = source.coordinates[0];
        let y = source.coordinates[1];
        let z = source.coordinates[2];
        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z;
    }

    pub fn set_multiple(&mut self, vector: &FloatPoint, factor: f32) {
        let x = vector.coordinates[0] * factor;
        let y = vector.coordinates[1] * factor;
        let z = vector.coordinates[2] * factor;
        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z;
    }

    pub fn set_negative(&mut self, source: &FloatPoint) {
        let mut x = source.coordinates[0];
        let mut y = source.coordinates[1];
        x = -x;
        let mut z = source.coordinates[2];
        y = -y;
        z = -z;
        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z;
    }

    pub fn multiply(&mut self, factor: f32) {
        let x = self.coordinates[0] * factor;
        let y = self.coordinates[1] * factor;
        let z = self.coordinates[2] * factor;
        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z;
    }

    pub fn dot_product(&self, other: &FloatPoint) -> f32 {
        self.coordinates[0] * other.coordinates[0]
            + self.coordinates[1] * other.coordinates[1]
            + self.coordinates[2] * other.coordinates[2]
    }

    pub fn add_multiple(&mut self, vector: &FloatPoint, addend: &FloatPoint, factor: f32) {
        let mut x = addend.coordinates[0] * factor;
        let mut y = addend.coordinates[1] * factor;
        x += vector.coordinates[0];
        let mut z = addend.coordinates[2] * factor;
        y += vector.coordinates[1];
        z += vector.coordinates[2];
        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z;
    }

    pub fn set_pairwise_product(&mut self, first: &FloatPoint, second: &FloatPoint) {
        let x = first.coordinates[0] * second.coordinates[0];
        let y = first.coordinates[1] * second.coordinates[1];
        let z = first.coordinates[2] * second.coordinates[2];

        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z;
    }

    pub fn add(&mut self, first: &FloatPoint, second: &FloatPoint) {
        let x = first.coordinates[0] + second.coordinates[0];
        let y = first.coordinates[1] + second.coordinates[1];
        let z = first.coordinates[2] + second.coordinates[2];
        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z;
    }

    pub fn subtract(&mut self, first: &FloatPoint, second: &FloatPoint) {
        let x = first.coordinates[0] - second.coordinates[0];
        let y = first.coordinates[1] - second.coordinates[1];
        let z = first.coordinates[2] - second.coordinates[2];

        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z;
    }

    pub fn subtract_and_multiply(&mut self, first: &FloatPoint, second: &FloatPoint, factor: f32) {
        let mut x = first.coordinates[0] - second.coordinates[0];
        let mut y = first.coordinates[1] - second.coordinates[1];
        x *= factor;
        let mut z = first.coordinates[2] - second.coordinates[2];
        y *= factor;
        z *= factor;
        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z;
    }

    pub fn squared_length(&self) -> f32 {
        self.coordinates[0] * self.coordinates[0]
            + self.coordinates[1] * self.coordinates[1]
            + self.coordinates[2] * self.coordinates[2]
    }

    pub fn squared_distance_to(&self, other: &FloatPoint) -> f32 {
        let mut delta_x = self.coordinates[0] - other.coordinates[0];
        let mut delta_y = self.coordinates[1] - other.coordinates[1];
        let mut delta_z = self.coordinates[2] - other.coordinates[2];
        delta_x *= delta_x;
        delta_y *= delta_y;
        delta_z *= delta_z;
        delta_x + delta_y + delta_z
    }

    pub fn get_distance(&self, point: &FloatPoint) -> f32 {
        self.dot_product(point) + self.hesse_value
    }

    pub fn calculate_cross_product(&mut self, first: &FloatPoint, second: &FloatPoint) {
        let mut x = first.coordinates[1] * second.coordinates[2];
        let x_subtrahend = second.coordinates[1] * first.coordinates[2];
        let mut y = first.coordinates[2] * second.coordinates[0];
        let y_subtrahend = second.coordinates[2] * first.coordinates[0];
        x -= x_subtrahend;
        let mut z = first.coordinates[0] * second.coordinates[1];
        let z_subtrahend = second.coordinates[0] * first.coordinates[1];
        y -= y_subtrahend;
        self.coordinates[0] = x;
        self.coordinates[1] = y;
        z -= z_subtrahend;
        self.coordinates[2] = z;
    }

    pub fn calculate_cross_product_and_normalize(
        &mut self,
        first: &FloatPoint,
        second: &FloatPoint,
    ) {
        self.calculate_cross_product(first, second);
        self.normalize();
    }

    pub fn set_perpendicular_to_three_points(
        &mut self,
        first_point: &FloatPoint,
        second_point: &FloatPoint,
        third_point: &FloatPoint,
    ) {
        let first_point_x = first_point.coordinates[0];
        let first_point_y = first_point.coordinates[1];
        let first_point_z = first_point.coordinates[2];
        let first_edge_x = second_point.coordinates[0] - first_point_x;
        let first_edge_y = second_point.coordinates[1] - first_point_y;
        let first_edge_z = second_point.coordinates[2] - first_point_z;
        let second_edge_x = third_point.coordinates[0] - first_point_x;
        let second_edge_y = third_point.coordinates[1] - first_point_y;
        let second_edge_z = third_point.coordinates[2] - first_point_z;

        let normal_x = second_edge_y * first_edge_z - first_edge_y * second_edge_z;
        let normal_y = second_edge_z * first_edge_x - first_edge_z * second_edge_x;
        let normal_z = second_edge_x * first_edge_y - first_edge_x * second_edge_y;

        self.coordinates[0] = normal_x;
        self.coordinates[1] = normal_y;
        self.coordinates[2] = normal_z;
    }

    pub fn set_xyz(&mut self, x: f32, y: f32, z: f32) {
        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z;
    }

    pub fn set_slice(&mut self, coordinates: &[f32]) {
        self.coordinates[0] = coordinates[0];
        self.coordinates[1] = coordinates[1];
        self.coordinates[2] = coordinates[2];
    }

    pub fn subtract_in_place(&mut self, other: &FloatPoint) {
        let first = *self;
        self.subtract(&first, other);
    }

    pub fn add_in_place(&mut self, other: &FloatPoint) {
        let first = *self;
        self.add(&first, other);
    }

    pub fn add_multiple_in_place(&mut self, addend: &FloatPoint, factor: f32) {
        let vector = *self;
        self.add_multiple(&vector, addend, factor);
    }

    pub fn set_interpolate(&mut self, start: &FloatPoint, end: &FloatPoint, fraction: f32) {
        let remaining_fraction = 1.0 - fraction;
        let mut x = start.coordinates[0] * remaining_fraction;
        let to_x = end.coordinates[0] * fraction;
        let mut y = start.coordinates[1] * remaining_fraction;
        let to_y = end.coordinates[1] * fraction;
        x += to_x;
        let z = start.coordinates[2] * remaining_fraction;
        let to_z = end.coordinates[2] * fraction;
        y += to_y;

        self.coordinates[0] = x;
        self.coordinates[1] = y;
        self.coordinates[2] = z + to_z;
    }

    pub fn length(&self) -> f32 {
        self.squared_length().sqrt()
    }

    pub fn get_length_and_normalize(&mut self) -> f32 {
        let squared_length = self.squared_length();
        if squared_length < NumericLimits::DOUBLE_EPSILON {
            return 0.0;
        }
        let inverse_length = FloatMath::inverse_sqrt(squared_length);
        self.multiply(inverse_length);
        inverse_length * squared_length
    }

    pub fn normalize(&mut self) -> ResultCode {
        let squared_length = self.squared_length();
        if squared_length < NumericLimits::DOUBLE_EPSILON {
            return ResultCode::Fault;
        }
        let inverse_length = FloatMath::inverse_sqrt(squared_length);
        self.multiply(inverse_length);
        ResultCode::Success
    }

    pub fn solve_quadratic_equation_accurate(&mut self, coefficients: &FloatPoint) {
        if coefficients.coordinates[0].abs() < NumericLimits::DOUBLE_EPSILON {
            self.coordinates[0] = 0.0;
            if coefficients.coordinates[1].abs() < NumericLimits::DOUBLE_EPSILON {
                self.coordinates[0] = -1.0;
                return;
            }
            let root = -coefficients.coordinates[2] / coefficients.coordinates[1];
            self.coordinates[2] = root;
            self.coordinates[1] = root;
            return;
        }
        let b_squared = coefficients.coordinates[1] * coefficients.coordinates[1];
        let four_ac = coefficients.coordinates[0] * coefficients.coordinates[2] * 4.0;
        self.coordinates[0] = b_squared - four_ac;
        if self.coordinates[0] >= 0.0 {
            let inverse_two_a = 0.5 / coefficients.coordinates[0];
            let discriminant_root = self.coordinates[0].sqrt();
            let first_root = (-coefficients.coordinates[1] - discriminant_root) * inverse_two_a;
            let second_root = (-coefficients.coordinates[1] + discriminant_root) * inverse_two_a;
            self.coordinates[1] = first_root;
            self.coordinates[2] = second_root;
        }
    }

    pub fn fast_length(&self) -> f32 {
        let squared_length = self.squared_length();
        squared_length.sqrt()
    }

    pub fn calculate_hesse(
        &mut self,
        first_point: &FloatPoint,
        second_point: &FloatPoint,
        third_point: &FloatPoint,
    ) {
        let first_point_x = first_point.coordinates[0];
        let first_point_y = first_point.coordinates[1];
        let first_point_z = first_point.coordinates[2];
        let first_edge_x = second_point.coordinates[0] - first_point_x;
        let first_edge_y = second_point.coordinates[1] - first_point_y;
        let first_edge_z = second_point.coordinates[2] - first_point_z;
        let second_edge_x = third_point.coordinates[0] - first_point_x;
        let second_edge_y = third_point.coordinates[1] - first_point_y;
        let second_edge_z = third_point.coordinates[2] - first_point_z;

        let normal_x = second_edge_y * first_edge_z - first_edge_y * second_edge_z;
        let normal_y = second_edge_z * first_edge_x - first_edge_z * second_edge_x;
        let normal_z = second_edge_x * first_edge_y - first_edge_x * second_edge_y;

        self.coordinates[0] = normal_x;
        self.coordinates[1] = normal_y;
        self.coordinates[2] = normal_z;
        self.hesse_value = -(self.coordinates[0] * first_point_x
            + self.coordinates[1] * first_point_y
            + self.coordinates[2] * first_point_z);
    }

    pub fn normalize_hesse(&mut self) {
        let inverse_length = 1.0 / self.length();
        self.multiply(inverse_length);
        self.hesse_value *= inverse_length;
    }

    pub fn calculate_orthogonal(&mut self, vector: &FloatPoint) {
        self.set(vector);

        let mut largest_axis = 0usize;
        let mut largest_magnitude = 0.0f32;
        for axis in (0..3usize).rev() {
            let magnitude = self.coordinates[axis].abs();
            if magnitude > largest_magnitude {
                largest_magnitude = magnitude;
                largest_axis = axis;
            }
        }
        self.coordinates[largest_axis] *= -1.0;
        let other_axis = if largest_axis == 0 {
            2
        } else {
            largest_axis - 1
        };
        self.coordinates.swap(largest_axis, other_axis);

        let first = *self;
        self.calculate_cross_product(&first, vector);
    }
}

impl From<Vector> for FloatPoint {
    fn from(vector: Vector) -> FloatPoint {
        FloatPoint::new(vector.x, vector.y, vector.z)
    }
}

impl From<&Vector> for FloatPoint {
    fn from(vector: &Vector) -> FloatPoint {
        FloatPoint::new(vector.x, vector.y, vector.z)
    }
}

impl From<FloatPoint> for Vector {
    fn from(point: FloatPoint) -> Vector {
        Vector::new(
            point.coordinates[0],
            point.coordinates[1],
            point.coordinates[2],
        )
    }
}

impl From<&FloatPoint> for Vector {
    fn from(point: &FloatPoint) -> Vector {
        Vector::new(
            point.coordinates[0],
            point.coordinates[1],
            point.coordinates[2],
        )
    }
}

impl std::ops::Add for FloatPoint {
    type Output = FloatPoint;

    fn add(self, second: FloatPoint) -> FloatPoint {
        FloatPoint::new(
            self.coordinates[0] + second.coordinates[0],
            self.coordinates[1] + second.coordinates[1],
            self.coordinates[2] + second.coordinates[2],
        )
    }
}

impl std::ops::Sub for FloatPoint {
    type Output = FloatPoint;

    fn sub(self, second: FloatPoint) -> FloatPoint {
        FloatPoint::new(
            self.coordinates[0] - second.coordinates[0],
            self.coordinates[1] - second.coordinates[1],
            self.coordinates[2] - second.coordinates[2],
        )
    }
}

impl std::ops::Mul<f32> for FloatPoint {
    type Output = FloatPoint;

    fn mul(self, factor: f32) -> FloatPoint {
        FloatPoint::new(
            self.coordinates[0] * factor,
            self.coordinates[1] * factor,
            self.coordinates[2] * factor,
        )
    }
}
