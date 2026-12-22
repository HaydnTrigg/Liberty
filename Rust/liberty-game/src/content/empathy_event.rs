#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EmpathyEvent {
    #[default]
    ObjectDestruction = 0,
    Success = 1,
    Failure = 2,
    Abortion = 3,
}
