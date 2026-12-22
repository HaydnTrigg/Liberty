#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum FormationRequestState {
    #[default]
    None = 0,
    Waiting = 1,
    Answered = 2,
    Refused = 3,
}
