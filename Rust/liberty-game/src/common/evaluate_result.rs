#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EvaluateResult {
    #[default]
    Required = 0,
    Allowed = 1,
    Refused = 2,
    Unavailable = 3,
    Done = 4,
}
