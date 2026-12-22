use std::ops::{Add, Mul, Sub};

use bytemuck::{Pod, Zeroable};

use super::{MathConstants, Matrix3, Vector};

const LOG_EPSILON: f32 = 1e-03;
const SLERP_EPSILON: f32 = 0.00001;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub struct Quaternion {
    pub w: f32,
    pub x: f32,
    pub y: f32,
    pub z: f32,
}

impl Quaternion {
    pub const FLOAT_COUNT: i32 = 4;

    pub const fn new(w: f32, x: f32, y: f32, z: f32) -> Quaternion {
        Quaternion { w, x, y, z }
    }

    pub fn from_axis_angle(axis: Vector, angle: f32) -> Quaternion {
        let half_angle = angle / 2.0;
        let w = (half_angle as f64).cos() as f32;
        let mut vector_part = axis;
        vector_part.normalize();
        vector_part *= (half_angle as f64).sin() as f32;
        Quaternion::new(w, vector_part.x, vector_part.y, vector_part.z)
    }

    pub fn from_matrix(rotation: Matrix3) -> Quaternion {
        let mut result = Quaternion::default();
        let trace = rotation.m00 + rotation.m11 + rotation.m22;
        if trace > 0.0 {
            let mut scale = ((trace + 1.0) as f64).sqrt() as f32;
            result.w = scale * 0.5;
            scale = 0.5 / scale;
            result.x = (rotation.m21 - rotation.m12) * scale;
            result.y = (rotation.m02 - rotation.m20) * scale;
            result.z = (rotation.m10 - rotation.m01) * scale;
        } else {
            let mut major_axis = 0;
            if rotation.m11 > rotation.m00 {
                major_axis = 1;
            }
            if rotation.m22 > rotation.get(major_axis, major_axis) {
                major_axis = 2;
            }
            let next_axis = (major_axis + 1) % 3;
            let last_axis = (next_axis + 1) % 3;

            let mut scale = ((rotation.get(major_axis, major_axis)
                - (rotation.get(next_axis, next_axis) + rotation.get(last_axis, last_axis))
                + 1.0) as f64)
                .sqrt() as f32;
            result.set(major_axis + 1, scale * 0.5);
            scale = 0.5 / scale;
            result.w =
                (rotation.get(last_axis, next_axis) - rotation.get(next_axis, last_axis)) * scale;
            result.set(
                next_axis + 1,
                (rotation.get(next_axis, major_axis) + rotation.get(major_axis, next_axis)) * scale,
            );
            result.set(
                last_axis + 1,
                (rotation.get(last_axis, major_axis) + rotation.get(major_axis, last_axis)) * scale,
            );
        }
        result
    }

    pub const fn identity() -> Quaternion {
        Quaternion::new(1.0, 0.0, 0.0, 0.0)
    }

    pub fn from(floats: &[f32]) -> Quaternion {
        Quaternion::new(floats[0], floats[1], floats[2], floats[3])
    }

    pub fn copy_to(&self, floats: &mut [f32]) {
        floats[0] = self.w;
        floats[1] = self.x;
        floats[2] = self.y;
        floats[3] = self.z;
    }

    pub fn get(&self, index: i32) -> f32 {
        match index {
            0 => self.w,
            1 => self.x,
            2 => self.y,
            3 => self.z,
            _ => panic!(
                "Specified argument was out of the range of valid values. (Parameter 'index')"
            ),
        }
    }

    pub fn set(&mut self, index: i32, value: f32) {
        match index {
            0 => self.w = value,
            1 => self.x = value,
            2 => self.y = value,
            3 => self.z = value,
            _ => panic!(
                "Specified argument was out of the range of valid values. (Parameter 'index')"
            ),
        }
    }

    pub fn magnitude_squared(&self) -> f32 {
        self.w * self.w + (self.x * self.x + self.y * self.y + self.z * self.z)
    }

    pub fn normalize(&mut self) {
        let inverse_magnitude = 1.0 / (self.magnitude_squared() as f64).sqrt() as f32;
        self.w *= inverse_magnitude;
        self.x *= inverse_magnitude;
        self.y *= inverse_magnitude;
        self.z *= inverse_magnitude;
    }

    pub fn conjugate(&self) -> Quaternion {
        Quaternion::new(self.w, -self.x, -self.y, -self.z)
    }

    pub fn inverse(&self) -> Quaternion {
        self.conjugate() * (1.0 / self.magnitude_squared())
    }

    pub fn log(&self) -> Quaternion {
        if (self.w as f64).abs() < 1.0 {
            let angle = (self.w as f64).acos() as f32;
            let sine = (angle as f64).sin() as f32;
            if sine >= LOG_EPSILON {
                let scale = angle / sine;
                return Quaternion::new(0.0, self.x * scale, self.y * scale, self.z * scale);
            }
        }
        Quaternion::new(0.0, self.x, self.y, self.z)
    }

    pub fn exp(&self) -> Quaternion {
        let angle = Vector::new(self.x, self.y, self.z).magnitude();
        let sine = (angle as f64).sin() as f32;
        if sine >= LOG_EPSILON {
            let scale = sine / angle;
            return Quaternion::new(
                (angle as f64).cos() as f32,
                self.x * scale,
                self.y * scale,
                self.z * scale,
            );
        }
        Quaternion::new((angle as f64).cos() as f32, self.x, self.y, self.z)
    }

    pub fn slerp(start: Quaternion, end: Quaternion, fraction: f32) -> Quaternion {
        let sum = Quaternion::new(
            start.w + end.w,
            start.x + end.x,
            start.y + end.y,
            start.z + end.z,
        );
        let difference = Quaternion::new(
            start.w - end.w,
            start.x - end.x,
            start.y - end.y,
            start.z - end.z,
        );

        let mut start_weight = difference.w * difference.w
            + difference.x * difference.x
            + difference.y * difference.y
            + difference.z * difference.z;
        let mut end_weight = sum.w * sum.w + sum.x * sum.x + sum.y * sum.y + sum.z * sum.z;

        let near_end = if start_weight > end_weight {
            Quaternion::new(-end.w, -end.x, -end.y, -end.z)
        } else {
            end
        };

        let cos_omega = start.w * near_end.w
            + start.x * near_end.x
            + start.y * near_end.y
            + start.z * near_end.z;

        let mut result = Quaternion::default();
        let far_from_opposite = 1.0 + cos_omega > SLERP_EPSILON;
        if far_from_opposite {
            let far_from_equal = 1.0 - cos_omega > SLERP_EPSILON;
            if far_from_equal {
                let omega = (cos_omega as f64).acos() as f32;
                let sin_omega = (omega as f64).sin() as f32;

                start_weight =
                    ((((1.0 - fraction) * omega) as f64).sin() / sin_omega as f64) as f32;
                end_weight = (((fraction * omega) as f64).sin() / sin_omega as f64) as f32;
            } else {
                start_weight = 1.0 - fraction;
                end_weight = fraction;
            }

            result.w = start_weight * start.w + end_weight * near_end.w;
            result.x = start_weight * start.x + end_weight * near_end.x;
            result.y = start_weight * start.y + end_weight * near_end.y;
            result.z = start_weight * start.z + end_weight * near_end.z;
        } else {
            result.w = start.z;
            result.x = -start.y;
            result.y = start.x;
            result.z = -start.w;

            start_weight = (((1.0 - fraction) * MathConstants::HALF_PI) as f64).sin() as f32;
            end_weight = ((fraction * MathConstants::HALF_PI) as f64).sin() as f32;

            result.x = start_weight * start.x + end_weight * result.x;
            result.y = start_weight * start.y + end_weight * result.y;
            result.z = start_weight * start.z + end_weight * result.z;
        }
        result
    }

    pub fn squad(
        start: Quaternion,
        start_control: Quaternion,
        end_control: Quaternion,
        end: Quaternion,
        fraction: f32,
    ) -> Quaternion {
        Quaternion::slerp(
            Quaternion::slerp(start, end, fraction),
            Quaternion::slerp(start_control, end_control, fraction),
            2.0 * fraction * (1.0 - fraction),
        )
    }

    pub fn spline_squad(
        previous: Quaternion,
        start: Quaternion,
        end: Quaternion,
        next: Quaternion,
        fraction: f32,
    ) -> Quaternion {
        let start_inverse = start.inverse();
        let end_inverse = end.inverse();

        let start_control = start
            * (((start_inverse * end).log() + (start_inverse * previous).log()) * -0.25).exp();
        let end_control =
            end * (((end_inverse * next).log() + (end_inverse * start).log()) * -0.25).exp();

        Quaternion::squad(start, start_control, end_control, end, fraction)
    }
}

impl Add for Quaternion {
    type Output = Quaternion;

    fn add(self, right: Quaternion) -> Quaternion {
        Quaternion::new(
            self.w + right.w,
            self.x + right.x,
            self.y + right.y,
            self.z + right.z,
        )
    }
}

impl Sub for Quaternion {
    type Output = Quaternion;

    fn sub(self, right: Quaternion) -> Quaternion {
        Quaternion::new(
            self.w - right.w,
            self.x - right.x,
            self.y - right.y,
            self.z - right.z,
        )
    }
}

impl Mul for Quaternion {
    type Output = Quaternion;

    fn mul(self, right: Quaternion) -> Quaternion {
        let left_vector = Vector::new(self.x, self.y, self.z);
        let right_vector = Vector::new(right.x, right.y, right.z);
        let vector_part = left_vector * right.w
            + right_vector * self.w
            + Vector::cross(left_vector, right_vector);
        Quaternion::new(
            self.w * right.w - Vector::dot(left_vector, right_vector),
            vector_part.x,
            vector_part.y,
            vector_part.z,
        )
    }
}

impl Mul<f32> for Quaternion {
    type Output = Quaternion;

    fn mul(self, scale: f32) -> Quaternion {
        Quaternion::new(
            self.w * scale,
            self.x * scale,
            self.y * scale,
            self.z * scale,
        )
    }
}
