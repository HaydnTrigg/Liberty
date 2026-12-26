pub struct FloatMath;

impl FloatMath {
    pub const EXPONENT_OF_ONE: i32 = 0x7f;

    pub fn get_exponent(value: f32) -> i32 {
        ((value.to_bits() >> 23) & 0xff) as i32 - Self::EXPONENT_OF_ONE
    }

    pub fn approximate_cos(angle: f32) -> f32 {
        let squared_angle = angle * angle;
        1.0 - (1.0 / 2.0) * squared_angle + (1.0 / 24.0) * squared_angle * squared_angle
    }

    pub fn asin_upper_bound(angle: f32) -> f32 {
        let squared_angle = angle * angle;
        let cubed_angle = angle * squared_angle;
        let angle_to_the_fifth = cubed_angle * squared_angle;
        angle + (1.0 / 6.0) * cubed_angle + 0.40414 * angle_to_the_fifth
    }
}
