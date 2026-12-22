#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum MinDistanceRecalculationType {
    #[default]
    Uninitialized = 0,
    Success = 1,
    EndlessLoop = 2,
    Backside = 3,
    AlreadyCalculated = 4,
}
