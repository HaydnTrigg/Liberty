#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum MinDistanceRecalculationResult {
    #[default]
    Success = 0,
    Intrusion = 1,
}
