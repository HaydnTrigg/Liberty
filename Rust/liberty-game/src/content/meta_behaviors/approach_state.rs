#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ApproachState {
    #[default]
    Start = 0,
    Flying = 1,
    Docking = 2,
    Regrouping = 3,
    Done = 4,
}
