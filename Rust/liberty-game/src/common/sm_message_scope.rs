#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SmMessageScope {
    #[default]
    AnyState = 0,
    CurrentState = 1,
    GivenState = 2,
}
