use std::ops::Mul;

use bytemuck::{Pod, Zeroable};

use super::{MathConstants, Quaternion, Vector};

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub struct Matrix3 {
    pub m00: f32,
    pub m01: f32,
    pub m02: f32,
    pub m10: f32,
    pub m11: f32,
    pub m12: f32,
    pub m20: f32,
    pub m21: f32,
    pub m22: f32,
}

impl Matrix3 {
    pub const FLOAT_COUNT: i32 = 9;

    pub const fn new(
        [m00, m01, m02]: [f32; 3],
        [m10, m11, m12]: [f32; 3],
        [m20, m21, m22]: [f32; 3],
    ) -> Matrix3 {
        Matrix3 {
            m00,
            m01,
            m02,
            m10,
            m11,
            m12,
            m20,
            m21,
            m22,
        }
    }

    pub fn from_quaternion(rotation: Quaternion) -> Matrix3 {
        let scale = 2.0
            / (rotation.w * rotation.w
                + rotation.x * rotation.x
                + rotation.y * rotation.y
                + rotation.z * rotation.z);

        let x_scaled = rotation.x * scale;
        let y_scaled = rotation.y * scale;
        let z_scaled = rotation.z * scale;

        let wx = rotation.w * x_scaled;
        let wy = rotation.w * y_scaled;
        let wz = rotation.w * z_scaled;

        let xx = rotation.x * x_scaled;
        let xy = rotation.x * y_scaled;
        let xz = rotation.x * z_scaled;
        let yy = rotation.y * y_scaled;
        let yz = rotation.y * z_scaled;
        let zz = rotation.z * z_scaled;

        Matrix3::new(
            [1.0 - (yy + zz), xy - wz, xz + wy],
            [xy + wz, 1.0 - (xx + zz), yz - wx],
            [xz - wy, yz + wx, 1.0 - (xx + yy)],
        )
    }

    pub const fn identity() -> Matrix3 {
        Matrix3::new([1.0, 0.0, 0.0], [0.0, 1.0, 0.0], [0.0, 0.0, 1.0])
    }

    pub fn from(floats: &[f32]) -> Matrix3 {
        Matrix3::new(
            [floats[0], floats[1], floats[2]],
            [floats[3], floats[4], floats[5]],
            [floats[6], floats[7], floats[8]],
        )
    }

    pub fn copy_to(&self, floats: &mut [f32]) {
        floats[0] = self.m00;
        floats[1] = self.m01;
        floats[2] = self.m02;
        floats[3] = self.m10;
        floats[4] = self.m11;
        floats[5] = self.m12;
        floats[6] = self.m20;
        floats[7] = self.m21;
        floats[8] = self.m22;
    }

    pub fn get(&self, row: i32, column: i32) -> f32 {
        match row.wrapping_mul(3).wrapping_add(column) {
            0 => self.m00,
            1 => self.m01,
            2 => self.m02,
            3 => self.m10,
            4 => self.m11,
            5 => self.m12,
            6 => self.m20,
            7 => self.m21,
            8 => self.m22,
            _ => {
                panic!("Specified argument was out of the range of valid values. (Parameter 'row')")
            }
        }
    }

    pub fn set(&mut self, row: i32, column: i32, value: f32) {
        match row.wrapping_mul(3).wrapping_add(column) {
            0 => self.m00 = value,
            1 => self.m01 = value,
            2 => self.m02 = value,
            3 => self.m10 = value,
            4 => self.m11 = value,
            5 => self.m12 = value,
            6 => self.m20 = value,
            7 => self.m21 = value,
            8 => self.m22 = value,
            _ => {
                panic!("Specified argument was out of the range of valid values. (Parameter 'row')")
            }
        }
    }

    pub fn get_i(&self) -> Vector {
        Vector::new(self.m00, self.m10, self.m20)
    }

    pub fn get_j(&self) -> Vector {
        Vector::new(self.m01, self.m11, self.m21)
    }

    pub fn get_k(&self) -> Vector {
        Vector::new(self.m02, self.m12, self.m22)
    }

    pub fn set_i(&mut self, axis: Vector) {
        self.m00 = axis.x;
        self.m10 = axis.y;
        self.m20 = axis.z;
    }

    pub fn set_j(&mut self, axis: Vector) {
        self.m01 = axis.x;
        self.m11 = axis.y;
        self.m21 = axis.z;
    }

    pub fn set_k(&mut self, axis: Vector) {
        self.m02 = axis.x;
        self.m12 = axis.y;
        self.m22 = axis.z;
    }

    pub fn transpose(&self) -> Matrix3 {
        Matrix3::new(
            [self.m00, self.m10, self.m20],
            [self.m01, self.m11, self.m21],
            [self.m02, self.m12, self.m22],
        )
    }

    pub fn set_x_rotation(&mut self, angle: f32) {
        let (cosine, sine) = cosine_sine(angle);
        *self = Matrix3::new([1.0, 0.0, 0.0], [0.0, cosine, -sine], [0.0, sine, cosine]);
    }

    pub fn set_y_rotation(&mut self, angle: f32) {
        let (cosine, sine) = cosine_sine(angle);
        *self = Matrix3::new([cosine, 0.0, sine], [0.0, 1.0, 0.0], [-sine, 0.0, cosine]);
    }

    pub fn set_z_rotation(&mut self, angle: f32) {
        let (cosine, sine) = cosine_sine(angle);
        *self = Matrix3::new([cosine, -sine, 0.0], [sine, cosine, 0.0], [0.0, 0.0, 1.0]);
    }

    pub fn compose_rotation(&mut self, axis: u32, angle_degrees: f32) {
        match axis {
            0 => self.set_x_rotation(angle_degrees * MathConstants::DEGREES_TO_RADIANS),
            1 => self.set_y_rotation(angle_degrees * MathConstants::DEGREES_TO_RADIANS),
            2 => self.set_z_rotation(angle_degrees * MathConstants::DEGREES_TO_RADIANS),
            _ => {}
        }
    }

    pub fn set_orientation(&mut self, pitch_degrees: f32, roll_degrees: f32, yaw_degrees: f32) {
        self.set_y_rotation(yaw_degrees * MathConstants::DEGREES_TO_RADIANS);
        self.x_rotate_left(pitch_degrees * MathConstants::DEGREES_TO_RADIANS);
        self.z_rotate_left(roll_degrees * MathConstants::DEGREES_TO_RADIANS);
    }

    pub fn x_rotate_left(&mut self, angle: f32) {
        let (cosine, sine) = cosine_sine(angle);
        for column in 0..3 {
            let row1 = self.get(1, column);
            self.set(1, column, row1 * cosine - self.get(2, column) * sine);
            self.set(2, column, row1 * sine + self.get(2, column) * cosine);
        }
    }

    pub fn y_rotate_left(&mut self, angle: f32) {
        let (cosine, sine) = cosine_sine(angle);
        for column in 0..3 {
            let row0 = self.get(0, column);
            self.set(0, column, row0 * cosine + self.get(2, column) * sine);
            self.set(2, column, self.get(2, column) * cosine - row0 * sine);
        }
    }

    pub fn z_rotate_left(&mut self, angle: f32) {
        let (cosine, sine) = cosine_sine(angle);
        for column in 0..3 {
            let row0 = self.get(0, column);
            self.set(0, column, row0 * cosine - self.get(1, column) * sine);
            self.set(1, column, row0 * sine + self.get(1, column) * cosine);
        }
    }

    pub fn x_rotate_right(&mut self, angle: f32) {
        let (cosine, sine) = cosine_sine(angle);
        for row in 0..3 {
            let column1 = self.get(row, 1);
            self.set(row, 1, self.get(row, 2) * sine + column1 * cosine);
            self.set(row, 2, self.get(row, 2) * cosine - column1 * sine);
        }
    }

    pub fn y_rotate_right(&mut self, angle: f32) {
        let (cosine, sine) = cosine_sine(angle);
        for row in 0..3 {
            let column0 = self.get(row, 0);
            self.set(row, 0, column0 * cosine - self.get(row, 2) * sine);
            self.set(row, 2, column0 * sine + self.get(row, 2) * cosine);
        }
    }

    pub fn scale(&mut self, factor: f32) {
        self.m00 *= factor;
        self.m01 *= factor;
        self.m02 *= factor;
        self.m10 *= factor;
        self.m11 *= factor;
        self.m12 *= factor;
        self.m20 *= factor;
        self.m21 *= factor;
        self.m22 *= factor;
    }

    pub fn transpose_multiply(matrix: Matrix3, vector: Vector) -> Vector {
        Vector::new(
            matrix.m00 * vector.x + matrix.m10 * vector.y + matrix.m20 * vector.z,
            matrix.m01 * vector.x + matrix.m11 * vector.y + matrix.m21 * vector.z,
            matrix.m02 * vector.x + matrix.m12 * vector.y + matrix.m22 * vector.z,
        )
    }
}

fn cosine_sine(angle: f32) -> (f32, f32) {
    ((angle as f64).cos() as f32, (angle as f64).sin() as f32)
}

impl Mul for Matrix3 {
    type Output = Matrix3;

    fn mul(self, right: Matrix3) -> Matrix3 {
        let left = self;
        Matrix3::new(
            [
                left.m00 * right.m00 + left.m01 * right.m10 + left.m02 * right.m20,
                left.m00 * right.m01 + left.m01 * right.m11 + left.m02 * right.m21,
                left.m00 * right.m02 + left.m01 * right.m12 + left.m02 * right.m22,
            ],
            [
                left.m10 * right.m00 + left.m11 * right.m10 + left.m12 * right.m20,
                left.m10 * right.m01 + left.m11 * right.m11 + left.m12 * right.m21,
                left.m10 * right.m02 + left.m11 * right.m12 + left.m12 * right.m22,
            ],
            [
                left.m20 * right.m00 + left.m21 * right.m10 + left.m22 * right.m20,
                left.m20 * right.m01 + left.m21 * right.m11 + left.m22 * right.m21,
                left.m20 * right.m02 + left.m21 * right.m12 + left.m22 * right.m22,
            ],
        )
    }
}

impl Mul<Vector> for Matrix3 {
    type Output = Vector;

    fn mul(self, vector: Vector) -> Vector {
        Vector::new(
            self.m00 * vector.x + self.m01 * vector.y + self.m02 * vector.z,
            self.m10 * vector.x + self.m11 * vector.y + self.m12 * vector.z,
            self.m20 * vector.x + self.m21 * vector.y + self.m22 * vector.z,
        )
    }
}
