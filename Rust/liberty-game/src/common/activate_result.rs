#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ActivateResult {
    #[default]
    NoDockingPoint = 0,
    Changed = 1,
    Unchanged = 2,
}
