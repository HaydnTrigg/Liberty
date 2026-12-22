#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum StrafeState {
    #[default]
    Approach = 0,
    RunAway = 1,
    NotStarted = 2,
}
