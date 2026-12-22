pub struct MotionEstimate;

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MotionEstimateThrustEquipType {
    #[default]
    None = 0,
    Normal = 1,
    Thruster = 2,
    Nudge = 3,
    Cruise = 4,
}
