#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PathTaskState {
    #[default]
    Start = 0,
    Flying = 1,
    Diverted = 2,
    Done = 3,
}
