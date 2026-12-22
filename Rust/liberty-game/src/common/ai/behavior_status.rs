#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BehaviorStatus {
    #[default]
    Committed = 0,
    Running = 1,
    Finished = 2,
    Failed = 3,
}
