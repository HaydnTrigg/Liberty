use std::ops::{Add, AddAssign, Div, DivAssign, Mul, MulAssign, Neg, Sub, SubAssign};

use bytemuck::{Pod, Zeroable};

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub struct Vector {
    pub x: f32,
    pub y: f32,
    pub z: f32,
}

impl Vector {
    pub const FLOAT_COUNT: i32 = 3;

    pub const fn new(x: f32, y: f32, z: f32) -> Vector {
        Vector { x, y, z }
    }

    pub fn from(floats: &[f32]) -> Vector {
        Vector::new(floats[0], floats[1], floats[2])
    }

    pub fn copy_to(&self, floats: &mut [f32]) {
        floats[0] = self.x;
        floats[1] = self.y;
        floats[2] = self.z;
    }

    pub fn magnitude_squared(&self) -> f32 {
        self.x * self.x + self.y * self.y + self.z * self.z
    }

    pub fn magnitude(&self) -> f32 {
        ((self.x * self.x + self.y * self.y + self.z * self.z) as f64).sqrt() as f32
    }

    pub fn normalize(&mut self) {
        let inverse = 1.0 / self.magnitude();
        self.x *= inverse;
        self.y *= inverse;
        self.z *= inverse;
    }

    pub fn resize(&mut self, size: f32) {
        let inverse = size / self.magnitude();
        self.x *= inverse;
        self.y *= inverse;
        self.z *= inverse;
    }

    pub fn dot(left: Vector, right: Vector) -> f32 {
        left.x * right.x + left.y * right.y + left.z * right.z
    }

    pub fn cross(left: Vector, right: Vector) -> Vector {
        Vector::new(
            left.y * right.z - left.z * right.y,
            left.z * right.x - left.x * right.z,
            left.x * right.y - left.y * right.x,
        )
    }

    pub fn equals(&self, other: Vector) -> bool {
        float_equals(self.x, other.x)
            && float_equals(self.y, other.y)
            && float_equals(self.z, other.z)
    }

    pub fn get_hash_code(&self) -> i32 {
        (float_hash_code(self.x).wrapping_mul(397) ^ float_hash_code(self.y)).wrapping_mul(397)
            ^ float_hash_code(self.z)
    }

    pub fn equal(&self, other: Vector, tolerance: f32) -> bool {
        let squared = tolerance * tolerance;
        let x = self.x - other.x;
        let y = self.y - other.y;
        let z = self.z - other.z;
        x * x <= squared && y * y <= squared && z * z <= squared
    }

    pub fn lerp(start: Vector, end: Vector, fraction: f32) -> Vector {
        Vector::new(
            start.x + (end.x - start.x) * fraction,
            start.y + (end.y - start.y) * fraction,
            start.z + (end.z - start.z) * fraction,
        )
    }

    pub fn reflection(normal: Vector, direction: Vector) -> Vector {
        normal * (Vector::dot(normal, direction) * 2.0) - direction
    }
}

fn float_equals(left: f32, right: f32) -> bool {
    left == right || (left.is_nan() && right.is_nan())
}

fn float_hash_code(value: f32) -> i32 {
    let mut bits = value.to_bits() as i32;
    if (bits.wrapping_sub(1) & 0x7FFFFFFF) >= 0x7F800000 {
        bits &= 0x7F800000;
    }
    bits
}

impl Neg for Vector {
    type Output = Vector;

    fn neg(self) -> Vector {
        Vector::new(-self.x, -self.y, -self.z)
    }
}

impl Add for Vector {
    type Output = Vector;

    fn add(self, right: Vector) -> Vector {
        Vector::new(self.x + right.x, self.y + right.y, self.z + right.z)
    }
}

impl Sub for Vector {
    type Output = Vector;

    fn sub(self, right: Vector) -> Vector {
        Vector::new(self.x - right.x, self.y - right.y, self.z - right.z)
    }
}

impl Mul<f32> for Vector {
    type Output = Vector;

    fn mul(self, scale: f32) -> Vector {
        Vector::new(self.x * scale, self.y * scale, self.z * scale)
    }
}

impl Mul<Vector> for f32 {
    type Output = Vector;

    fn mul(self, vector: Vector) -> Vector {
        Vector::new(vector.x * self, vector.y * self, vector.z * self)
    }
}

impl Div<f32> for Vector {
    type Output = Vector;

    fn div(self, divisor: f32) -> Vector {
        let inverse = 1.0 / divisor;
        Vector::new(self.x * inverse, self.y * inverse, self.z * inverse)
    }
}

impl AddAssign for Vector {
    fn add_assign(&mut self, right: Vector) {
        *self = *self + right;
    }
}

impl SubAssign for Vector {
    fn sub_assign(&mut self, right: Vector) {
        *self = *self - right;
    }
}

impl MulAssign<f32> for Vector {
    fn mul_assign(&mut self, scale: f32) {
        *self = *self * scale;
    }
}

impl DivAssign<f32> for Vector {
    fn div_assign(&mut self, divisor: f32) {
        *self = *self / divisor;
    }
}
