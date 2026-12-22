use crate::utility::FixedArray2;

#[derive(Clone, Copy, Debug, Default)]
pub struct UnscaledSValueResult {
    pub checks: FixedArray2<f32>,
}

impl UnscaledSValueResult {
    pub fn is_outside(&self) -> bool {
        let first_check_bits = self.checks[0].to_bits();
        let second_check_bits = self.checks[1].to_bits();
        let sign_bit = first_check_bits | second_check_bits;
        (sign_bit >> 31) != 0
    }
}
