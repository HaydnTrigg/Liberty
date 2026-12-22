use std::cmp::Ordering;

use liberty_engine::mathematics::Quaternion;

use super::{FixedArray4, FloatPoint, NumericLimits, TransformMatrix};

#[derive(Clone, Copy, Debug, Default)]
pub struct FloatQuaternion {
    pub x: f32,
    pub y: f32,
    pub z: f32,
    pub w: f32,
}

impl FloatQuaternion {
    const LINEAR_INTERPOLATION_COSINE_MARGIN: f32 = 0.001;

    pub fn set_identity(&mut self) {
        self.z = 0.0;
        self.y = 0.0;
        self.x = 0.0;
        self.w = 1.0;
    }

    pub fn dot_product(&self, other: &FloatQuaternion) -> f32 {
        self.x * other.x + self.y * other.y + self.z * other.z + self.w * other.w
    }

    pub fn set_product(&mut self, first: &FloatQuaternion, second: &FloatQuaternion) {
        let x = first.w * second.x + first.x * second.w + first.y * second.z - first.z * second.y;
        let y = first.w * second.y + first.y * second.w + first.z * second.x - first.x * second.z;
        let z = first.w * second.z + first.z * second.w + first.x * second.y - first.y * second.x;
        let w = first.w * second.w - first.x * second.x - first.y * second.y - first.z * second.z;
        self.x = x;
        self.y = y;
        self.z = z;
        self.w = w;
    }

    pub fn normalize_in_steps(&mut self, steps: i32) {
        let mut square = self.x * self.x + self.y * self.y + self.z * self.z + self.w * self.w;
        square *= 0.5;
        let mut factor = 1.5 - square;
        if steps > 1 {
            factor += 0.5 - (factor * factor * square);
        }
        if steps > 2 {
            factor += 0.5 - (factor * factor * square);
        }
        if steps > 3 {
            factor += 0.5 - (factor * factor * square);
        }
        if steps > 4 {
            factor += 0.5 - (factor * factor * square);
        }
        if steps > 5 {
            factor += 0.5 - (factor * factor * square);
        }
        self.x *= factor;
        self.y *= factor;
        self.z *= factor;
        self.w *= factor;
    }

    pub fn set(&mut self, source: &FloatQuaternion) {
        self.x = source.x;
        self.y = source.y;
        self.z = source.z;
        self.w = source.w;
    }

    pub fn estimate_squared_angle_to(&self, other: &FloatQuaternion) -> f32 {
        let cos_half_angle =
            self.x * other.x + self.y * other.y + self.z * other.z + self.w * other.w;
        let squared_cos_half_angle = cos_half_angle * cos_half_angle;
        let squared_sin_half_angle = 1.0 - squared_cos_half_angle;
        squared_sin_half_angle * 2.0
    }

    pub fn get_angles(&self, angles: &mut FloatPoint) {
        let factor = 2.0f32;
        angles.coordinates[0] = factor * self.x.asin();
        angles.coordinates[1] = factor * self.y.asin();
        angles.coordinates[2] = factor * self.z.asin();
    }

    fn very_fast_sin(angle: f32) -> f32 {
        angle - angle * angle * angle * (1.0 / 6.0)
    }

    pub fn set_from_scaled_angles_very_fast(&mut self, angles: &FloatPoint, factor: f32) {
        let half_factor = factor * 0.5;
        self.x = Self::very_fast_sin(angles.coordinates[0] * half_factor);
        self.y = Self::very_fast_sin(angles.coordinates[1] * half_factor);
        self.z = Self::very_fast_sin(angles.coordinates[2] * half_factor);
        self.w = (1.0 - (self.x * self.x + self.y * self.y + self.z * self.z)).sqrt();
    }

    pub fn set_from_scaled_angles_with_clip(&mut self, angles: &FloatPoint, factor: f32) {
        let half_factor = factor * 0.5;
        self.x = (angles.coordinates[0] * half_factor).sin();
        self.y = (angles.coordinates[1] * half_factor).sin();
        self.z = (angles.coordinates[2] * half_factor).sin();

        let mut squared_length = self.x * self.x + self.y * self.y + self.z * self.z;
        if squared_length > 1.0 {
            let scale = (1.0 - NumericLimits::WORLD_RESOLUTION) / squared_length.sqrt();
            self.x *= scale;
            self.y *= scale;
            self.z *= scale;
            squared_length = self.x * self.x + self.y * self.y + self.z * self.z;
        }
        self.w = (1.0 - squared_length).sqrt();
    }

    pub fn get_rotation_matrix(&self, matrix: &mut TransformMatrix) {
        let double_x = self.x + self.x;
        let double_y = self.y + self.y;
        let double_z = self.z + self.z;
        let xx = self.x * double_x;
        let xy = self.x * double_y;
        let xz = self.x * double_z;
        let yy = self.y * double_y;
        let yz = self.y * double_z;
        let zz = self.z * double_z;
        let wx = self.w * double_x;
        let wy = self.w * double_y;
        let wz = self.w * double_z;

        matrix.set_element(0, 0, 1.0 - (yy + zz));
        matrix.set_element(0, 1, xy - wz);
        matrix.set_element(0, 2, xz + wy);

        matrix.set_element(1, 0, xy + wz);
        matrix.set_element(1, 1, 1.0 - (xx + zz));
        matrix.set_element(1, 2, yz - wx);

        matrix.set_element(2, 0, xz - wy);
        matrix.set_element(2, 1, yz + wx);
        matrix.set_element(2, 2, 1.0 - (xx + yy));
    }

    pub fn set_from_matrix(&mut self, matrix: &TransformMatrix) {
        let trace = matrix.get_element(0, 0) + matrix.get_element(1, 1) + matrix.get_element(2, 2);

        if trace > 0.0 {
            let mut scale = (trace + 1.0).sqrt();

            self.w = 0.5 * scale;

            scale = 0.5 / scale;

            self.x = (matrix.get_element(2, 1) - matrix.get_element(1, 2)) * scale;
            self.y = (matrix.get_element(0, 2) - matrix.get_element(2, 0)) * scale;
            self.z = (matrix.get_element(1, 0) - matrix.get_element(0, 1)) * scale;
        } else {
            let mut components: FixedArray4<f32> = [0.0; 4];
            let next_axis_of: [i32; 3] = [1, 2, 0];

            let mut largest_axis = 0i32;

            if matrix.get_element(1, 1) > matrix.get_element(0, 0) {
                largest_axis = 1;
            }
            if matrix.get_element(2, 2) > matrix.get_element(largest_axis, largest_axis) {
                largest_axis = 2;
            }

            let next_axis = next_axis_of[largest_axis as usize];
            let last_axis = next_axis_of[next_axis as usize];

            let mut scale = (matrix.get_element(largest_axis, largest_axis)
                - (matrix.get_element(next_axis, next_axis)
                    + matrix.get_element(last_axis, last_axis))
                + 1.0)
                .sqrt();

            components[largest_axis as usize] = scale * 0.5;

            if scale != 0.0 {
                scale = 0.5 / scale;
            }

            components[3] = (matrix.get_element(last_axis, next_axis)
                - matrix.get_element(next_axis, last_axis))
                * scale;
            components[next_axis as usize] = (matrix.get_element(next_axis, largest_axis)
                + matrix.get_element(largest_axis, next_axis))
                * scale;
            components[last_axis as usize] = (matrix.get_element(last_axis, largest_axis)
                + matrix.get_element(largest_axis, last_axis))
                * scale;

            self.x = components[0];
            self.y = components[1];
            self.z = components[2];
            self.w = components[3];
        }
        self.normalize();
    }

    pub fn set_interpolate_smoothly(
        &mut self,
        start: &FloatQuaternion,
        end: &FloatQuaternion,
        fraction: f32,
    ) {
        let mut cos_omega = start.x * end.x + start.y * end.y + start.z * end.z + start.w * end.w;

        let sign;
        if cos_omega > 0.0 {
            sign = 1.0f32;
        } else {
            cos_omega = -cos_omega;
            sign = -1.0f32;
        }

        if cos_omega < 1.0 - Self::LINEAR_INTERPOLATION_COSINE_MARGIN {
            let omega = cos_omega.acos();
            let inverse_sin_omega = 1.0 / (1.0 - cos_omega * cos_omega).sqrt();
            let from_scale = ((1.0 - fraction) * omega).sin() * inverse_sin_omega;
            let to_scale = (fraction * omega).sin() * inverse_sin_omega * sign;
            self.x = from_scale * start.x + to_scale * end.x;
            self.y = from_scale * start.y + to_scale * end.y;
            self.z = from_scale * start.z + to_scale * end.z;
            self.w = from_scale * start.w + to_scale * end.w;
        } else {
            self.x = start.x + fraction * (sign * end.x - start.x);
            self.y = start.y + fraction * (sign * end.y - start.y);
            self.z = start.z + fraction * (sign * end.z - start.z);
            self.w = start.w + fraction * (sign * end.w - start.w);
            self.normalize_in_steps(3);
        }
    }

    pub fn normalize(&mut self) {
        let square = self.x * self.x + self.y * self.y + self.z * self.z + self.w * self.w;

        if square > NumericLimits::DOUBLE_EPSILON {
            let inverse_length = 1.0 / square.sqrt();
            self.x *= inverse_length;
            self.y *= inverse_length;
            self.z *= inverse_length;
            self.w *= inverse_length;
        }
    }

    pub fn fast_normalize(&mut self) {
        let square = self.x * self.x + self.y * self.y + self.z * self.z + self.w * self.w;
        if (1.0 - square).abs() > NumericLimits::DOUBLE_RESOLUTION {
            let mut factor = 1.5 - 0.5 * square;
            loop {
                factor += 0.5 * (1.0 - (factor * factor * square));
                if (1.0 - (factor * factor * square))
                    .abs()
                    .partial_cmp(&NumericLimits::DOUBLE_RESOLUTION)
                    != Some(Ordering::Greater)
                {
                    break;
                }
            }
            self.x *= factor;
            self.y *= factor;
            self.z *= factor;
            self.w *= factor;
        }
    }

    pub fn set_unit_inverse(&mut self, source: &FloatQuaternion) {
        self.x = -source.x;
        self.y = -source.y;
        self.z = -source.z;
        self.w = source.w;
    }

    pub fn set_unit_quotient(&mut self, dividend: &FloatQuaternion, divisor: &FloatQuaternion) {
        let mut inverse_divisor = FloatQuaternion::default();
        inverse_divisor.set_unit_inverse(divisor);
        self.set_product(dividend, &inverse_divisor);
    }

    pub fn set_inverse_product(&mut self, first: &FloatQuaternion, second: &FloatQuaternion) {
        let mut inverse_first = FloatQuaternion::default();
        inverse_first.set_unit_inverse(first);
        self.set_product(&inverse_first, second);
    }
}

impl From<Quaternion> for FloatQuaternion {
    fn from(quaternion: Quaternion) -> FloatQuaternion {
        FloatQuaternion {
            x: quaternion.x,
            y: quaternion.y,
            z: quaternion.z,
            w: quaternion.w,
        }
    }
}

impl From<&Quaternion> for FloatQuaternion {
    fn from(quaternion: &Quaternion) -> FloatQuaternion {
        FloatQuaternion {
            x: quaternion.x,
            y: quaternion.y,
            z: quaternion.z,
            w: quaternion.w,
        }
    }
}

impl From<FloatQuaternion> for Quaternion {
    fn from(rotation: FloatQuaternion) -> Quaternion {
        Quaternion::new(rotation.w, rotation.x, rotation.y, rotation.z)
    }
}

impl From<&FloatQuaternion> for Quaternion {
    fn from(rotation: &FloatQuaternion) -> Quaternion {
        Quaternion::new(rotation.w, rotation.x, rotation.y, rotation.z)
    }
}
