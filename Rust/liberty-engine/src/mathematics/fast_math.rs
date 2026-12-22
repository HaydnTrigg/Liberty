use super::Vector;

pub struct FastMath;

impl FastMath {
    pub fn inverse_square_root(value: f32) -> f32 {
        let bits = 0x5F3759DFi32.wrapping_sub((value.to_bits() as i32) >> 1);
        let estimate = f32::from_bits(bits as u32);
        (1.5 - estimate * estimate * value * 0.5) * estimate
    }

    pub fn length(vector: Vector) -> f32 {
        let squared = vector.magnitude_squared();
        squared * Self::inverse_square_root(squared)
    }
}
