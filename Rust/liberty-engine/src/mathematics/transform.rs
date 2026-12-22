use std::ops::Mul;

use bytemuck::{Pod, Zeroable};

use super::{Matrix3, Vector};

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub struct Transform {
    pub orientation: Matrix3,
    pub translation: Vector,
}

impl Transform {
    pub const FLOAT_COUNT: i32 = 12;

    pub const fn new(orientation: Matrix3, translation: Vector) -> Transform {
        Transform {
            orientation,
            translation,
        }
    }

    pub const fn from_translation(translation: Vector) -> Transform {
        Transform {
            orientation: Matrix3::identity(),
            translation,
        }
    }

    pub const fn identity() -> Transform {
        Transform::new(Matrix3::identity(), Vector::new(0.0, 0.0, 0.0))
    }

    pub fn from(floats: &[f32]) -> Transform {
        Transform::new(
            Matrix3::from(floats),
            Vector::from(&floats[Matrix3::FLOAT_COUNT as usize..]),
        )
    }

    pub fn copy_to(&self, floats: &mut [f32]) {
        self.orientation.copy_to(floats);
        self.translation
            .copy_to(&mut floats[Matrix3::FLOAT_COUNT as usize..]);
    }

    pub fn general_inverse(&self) -> Transform {
        const MINIMUM_DETERMINANT: f32 = 1e-8;
        let orientation = &self.orientation;
        let translation = &self.translation;
        let determinant = orientation.m00
            * (orientation.m11 * orientation.m22 - orientation.m21 * orientation.m12)
            - orientation.m01
                * (orientation.m10 * orientation.m22 - orientation.m20 * orientation.m12)
            + orientation.m02
                * (orientation.m10 * orientation.m21 - orientation.m20 * orientation.m11);
        let inverse_determinant = if determinant.abs() > MINIMUM_DETERMINANT {
            1.0 / determinant
        } else {
            1.0
        };

        let result_orientation = Matrix3::new(
            [
                (orientation.m11 * orientation.m22 - orientation.m21 * orientation.m12)
                    * inverse_determinant,
                -(orientation.m01 * orientation.m22 - orientation.m21 * orientation.m02)
                    * inverse_determinant,
                (orientation.m01 * orientation.m12 - orientation.m11 * orientation.m02)
                    * inverse_determinant,
            ],
            [
                -(orientation.m10 * orientation.m22 - orientation.m20 * orientation.m12)
                    * inverse_determinant,
                (orientation.m00 * orientation.m22 - orientation.m20 * orientation.m02)
                    * inverse_determinant,
                -(orientation.m00 * orientation.m12 - orientation.m10 * orientation.m02)
                    * inverse_determinant,
            ],
            [
                (orientation.m10 * orientation.m21 - orientation.m20 * orientation.m11)
                    * inverse_determinant,
                -(orientation.m00 * orientation.m21 - orientation.m20 * orientation.m01)
                    * inverse_determinant,
                (orientation.m00 * orientation.m11 - orientation.m10 * orientation.m01)
                    * inverse_determinant,
            ],
        );
        let result_translation = Vector::new(
            -(orientation.m01 * orientation.m12 * translation.z
                + orientation.m11 * orientation.m22 * translation.x
                + orientation.m21 * orientation.m02 * translation.y
                - orientation.m01 * orientation.m22 * translation.y
                - orientation.m11 * orientation.m02 * translation.z
                - orientation.m21 * orientation.m12 * translation.x)
                * inverse_determinant,
            (orientation.m00 * orientation.m12 * translation.z
                + orientation.m10 * orientation.m22 * translation.x
                + orientation.m20 * orientation.m02 * translation.y
                - orientation.m00 * orientation.m22 * translation.y
                - orientation.m10 * orientation.m02 * translation.z
                - orientation.m20 * orientation.m12 * translation.x)
                * inverse_determinant,
            -(orientation.m00 * orientation.m11 * translation.z
                + orientation.m10 * orientation.m21 * translation.x
                + orientation.m20 * orientation.m01 * translation.y
                - orientation.m00 * orientation.m21 * translation.y
                - orientation.m10 * orientation.m01 * translation.z
                - orientation.m20 * orientation.m11 * translation.x)
                * inverse_determinant,
        );
        Transform::new(result_orientation, result_translation)
    }

    pub fn inverse_rotate_translate(&self, point: Vector) -> Vector {
        let x = point.x - self.translation.x;
        let y = point.y - self.translation.y;
        let z = point.z - self.translation.z;
        Vector::new(
            self.orientation.m00 * x + self.orientation.m10 * y + self.orientation.m20 * z,
            self.orientation.m01 * x + self.orientation.m11 * y + self.orientation.m21 * z,
            self.orientation.m02 * x + self.orientation.m12 * y + self.orientation.m22 * z,
        )
    }

    pub fn inverse(&self) -> Transform {
        Transform::new(
            self.orientation.transpose(),
            -Matrix3::transpose_multiply(self.orientation, self.translation),
        )
    }

    pub fn rotate(&self, direction: Vector) -> Vector {
        self.orientation * direction
    }

    pub fn rotate_translate(&self, point: Vector) -> Vector {
        let orientation = &self.orientation;
        Vector::new(
            orientation.m00 * point.x
                + orientation.m01 * point.y
                + orientation.m02 * point.z
                + self.translation.x,
            orientation.m10 * point.x
                + orientation.m11 * point.y
                + orientation.m12 * point.z
                + self.translation.y,
            orientation.m20 * point.x
                + orientation.m21 * point.y
                + orientation.m22 * point.z
                + self.translation.z,
        )
    }
}

impl Mul<Vector> for Transform {
    type Output = Vector;

    fn mul(self, point: Vector) -> Vector {
        self.rotate_translate(point)
    }
}

impl Mul for Transform {
    type Output = Transform;

    fn mul(self, right: Transform) -> Transform {
        let left_orientation = &self.orientation;
        let translation = &right.translation;
        Transform::new(
            *left_orientation * right.orientation,
            Vector::new(
                left_orientation.m00 * translation.x
                    + left_orientation.m01 * translation.y
                    + left_orientation.m02 * translation.z
                    + self.translation.x,
                left_orientation.m10 * translation.x
                    + left_orientation.m11 * translation.y
                    + left_orientation.m12 * translation.z
                    + self.translation.y,
                left_orientation.m20 * translation.x
                    + left_orientation.m21 * translation.y
                    + left_orientation.m22 * translation.z
                    + self.translation.z,
            ),
        )
    }
}
