use crate::utility::FixedArray3;

#[derive(Clone, Copy, Debug, Default)]
pub struct UnscaledQrResult {
    pub checks: FixedArray3<f32>,
}

impl UnscaledQrResult {
    pub fn is_outside(&self) -> bool {
        let first_check_bits = self.checks[0].to_bits();
        let second_check_bits = self.checks[1].to_bits();
        let third_check_bits = self.checks[2].to_bits();
        let sign_bit = first_check_bits | second_check_bits | third_check_bits;
        (sign_bit >> 31) != 0
    }
}
