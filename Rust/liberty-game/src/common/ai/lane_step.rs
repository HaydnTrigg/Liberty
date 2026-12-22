#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum LaneStep {
    #[default]
    Start = 0,
    Enter = 1,
    InLane = 2,
    Left = 3,
    Failed = 4,
}
