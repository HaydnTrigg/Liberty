#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum LaneState {
    #[default]
    Finished = 0,
    Accelerating = 1,
    Cruising = 2,
    Arriving = 3,
    Leaving = 4,
    Left = 5,
}
