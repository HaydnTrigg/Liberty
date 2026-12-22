use super::{NumericLimits, ResultCode};

pub struct FloatMath;

impl FloatMath {
    pub const EXPONENT_OF_ONE: i32 = 0x7f;

    pub fn get_exponent(value: f32) -> i32 {
        ((value.to_bits() >> 23) & 0xff) as i32 - Self::EXPONENT_OF_ONE
    }

    pub fn inverse_sqrt(square: f32) -> f32 {
        1.0 / square.sqrt()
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

    #[allow(clippy::too_many_arguments)]
    pub fn invert_2x2_matrix(
        a1: f32,
        b1: f32,
        a2: f32,
        b2: f32,
        inverse_a1: &mut f32,
        inverse_b1: &mut f32,
        inverse_a2: &mut f32,
        inverse_b2: &mut f32,
    ) -> ResultCode {
        let determinant = (a1 * b2) - (b1 * a2);
        if determinant * determinant < NumericLimits::DOUBLE_EPSILON * NumericLimits::DOUBLE_EPSILON
        {
            return ResultCode::Fault;
        }

        let inverse_determinant = 1.0 / determinant;
        *inverse_a1 = b2 * inverse_determinant;
        *inverse_b1 = -a2 * inverse_determinant;
        *inverse_a2 = -b1 * inverse_determinant;
        *inverse_b2 = a1 * inverse_determinant;
        ResultCode::Success
    }
}
