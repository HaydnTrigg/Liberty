#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum IdeaStatus {
    #[default]
    Running = 0,
    Done = 1,
    Blocked = 2,
    Failed = 3,
}
