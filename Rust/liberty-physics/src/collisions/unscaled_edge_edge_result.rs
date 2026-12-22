use crate::utility::FixedArray2;

#[derive(Clone, Copy, Debug, Default)]
pub struct UnscaledEdgeEdgeResult {
    pub first_edge_checks: FixedArray2<f32>,
    pub second_edge_checks: FixedArray2<f32>,
}

impl UnscaledEdgeEdgeResult {
    pub fn is_outside_first_edge(&self) -> bool {
        let first_check_bits = self.first_edge_checks[0].to_bits();
        let second_check_bits = self.first_edge_checks[1].to_bits();
        let sign_bit = first_check_bits | second_check_bits;
        (sign_bit >> 31) != 0
    }

    pub fn is_outside_second_edge(&self) -> bool {
        let first_check_bits = self.second_edge_checks[0].to_bits();
        let second_check_bits = self.second_edge_checks[1].to_bits();
        let sign_bit = first_check_bits | second_check_bits;
        (sign_bit >> 31) != 0
    }
}
