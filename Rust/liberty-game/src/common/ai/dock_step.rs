#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum DockStep {
    #[default]
    Inactive = 0,
    Goto = 1,
    EntryPoint = 2,
    Request = 3,
    AwaitingAnswer = 4,
    EntryHardpoint = 5,
    Approach = 6,
    Spline = 7,
    Docking = 8,
    InLane = 9,
    Retry = 10,
    Done = 11,
    Failed = 12,
}
