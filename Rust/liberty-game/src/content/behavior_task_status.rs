#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BehaviorTaskStatus {
    #[default]
    Idle = 0,
    Running = 1,
    Unavailable = 2,
    Done = 3,
}
